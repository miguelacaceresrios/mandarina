using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Mandarina.Web.Data;

public sealed record User(int Id, string Email, bool IsAdmin);

public sealed class UserStore(NpgsqlDataSource db, TimeProvider time)
{
    public const int MinPasswordLength = 10;

    private static readonly PasswordHasher<string> Hasher = new();

    // Se compara contra esto cuando el correo no existe, para que la respuesta tarde lo mismo.
    private static readonly string DecoyHash = Hasher.HashPassword("", Guid.NewGuid().ToString());

    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    public async Task<User?> VerifyAsync(string email, string password)
    {
        email = Normalize(email);
        await using var connection = await db.OpenConnectionAsync();
        var hash = await connection.QuerySingleOrDefaultAsync<string>(
            "select password_hash from users where email = @email", new { email });

        var matches = Hasher.VerifyHashedPassword(email, hash ?? DecoyHash, password) != PasswordVerificationResult.Failed;
        return hash is not null && matches
            ? await connection.QuerySingleAsync<User>("select id, email, is_admin as isadmin from users where email = @email", new { email })
            : null;
    }

    /// <summary>Crea el primer administrador. Si ya hay uno no hace nada.</summary>
    public async Task EnsureAdminAsync(string email, string password)
    {
        email = Normalize(email);
        await using var connection = await db.OpenConnectionAsync();
        await connection.ExecuteAsync("""
            insert into users (email, password_hash, is_admin) select @email, @hash, true
            where not exists (select 1 from users where is_admin) on conflict do nothing
            """, new { email, hash = Hasher.HashPassword(email, password) });
    }

    public async Task<int?> FindIdAsync(string email)
    {
        await using var connection = await db.OpenConnectionAsync();
        return await connection.ExecuteScalarAsync<int?>("select id from users where email = @email", new { email = Normalize(email) });
    }

    public async Task<bool> HasPasswordAsync(int userId)
    {
        await using var connection = await db.OpenConnectionAsync();
        return await connection.ExecuteScalarAsync<bool>("select password_hash is not null from users where id = @userId", new { userId });
    }

    /// <summary>Un enlace de un solo uso, válido siete días, para que alguien ponga su contraseña.</summary>
    public async Task<string> InviteAsync(int userId)
    {
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        await using var connection = await db.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync("delete from invitations where user_id = @userId", new { userId }, transaction);
        await connection.ExecuteAsync(
            "insert into invitations (token_hash, user_id, expires_at) values (@hash, @userId, @expires)",
            new { hash = Hash(token), userId, expires = time.GetUtcNow().UtcDateTime.AddDays(7) }, transaction);
        await transaction.CommitAsync();
        return token;
    }

    public async Task<string?> InvitedEmailAsync(string token)
    {
        await using var connection = await db.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<string>("""
            select u.email from invitations i join users u on u.id = i.user_id
            where i.token_hash = @hash and i.expires_at > @now
            """, new { hash = Hash(token), now = time.GetUtcNow().UtcDateTime });
    }

    /// <summary>Usa la invitación. Null si ya se usó o venció.</summary>
    public async Task<User?> AcceptAsync(string token, string password)
    {
        if (await InvitedEmailAsync(token) is not { } email) return null;

        await using var connection = await db.OpenConnectionAsync();
        // Borrar la invitación y poner la contraseña es una sola orden: el enlace no sirve dos veces.
        return await connection.QuerySingleOrDefaultAsync<User>("""
            with used as (delete from invitations where token_hash = @hash returning user_id)
            update users set password_hash = @password from used where users.id = used.user_id
            returning id, email, is_admin as isadmin
            """, new { hash = Hash(token), password = Hasher.HashPassword(email, password) });
    }

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
