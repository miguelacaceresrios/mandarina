using System.Security.Cryptography;
using Dapper;
using Mandarina.Core;
using Npgsql;

namespace Mandarina.Web.Data;

public sealed record SiteSummary(int Id, string Slug, string Name, string OwnerEmail, bool OwnerActive, bool Published, string? Hosts);

public sealed record Draft(int SiteId, SiteContent Content, int Version, int? PublishedNumber);

public sealed record Release(int Number, DateTime PublishedAt);

public sealed record StoredPhoto(string ContentType, byte[] Bytes);

public enum SaveOutcome { Saved, Conflict, ForeignPhoto }

public sealed class SiteStore(NpgsqlDataSource db)
{
    public const int MaxPhotosPerSite = 80;

    private sealed record DraftRow(int Id, string Draft, int Version, int? Number);

    /// <param name="ownerId">Null para el administrador, que ve todos.</param>
    public async Task<List<SiteSummary>> ListAsync(int? ownerId)
    {
        await using var connection = await db.OpenConnectionAsync();
        return (await connection.QueryAsync<SiteSummary>("""
            select s.id, s.slug, s.draft->>'name' as name, u.email as owneremail, u.password_hash is not null as owneractive,
                   s.published_number is not null as published,
                   (select string_agg(d.host, ', ' order by d.host) from domains d where d.site_id = s.id) as hosts
            from sites s join users u on u.id = s.owner_id
            where @ownerId = 0 or s.owner_id = @ownerId
            order by lower(s.draft->>'name'), s.id
            """, new { ownerId = ownerId ?? 0 })).AsList();
    }

    /// <summary>Crea el sitio y, si hace falta, la cuenta del dueño. Null si la dirección ya está ocupada.</summary>
    public async Task<(int SiteId, int OwnerId)?> CreateAsync(string slug, SiteContent content, string ownerEmail)
    {
        await using var connection = await db.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var email = UserStore.Normalize(ownerEmail);
        await connection.ExecuteAsync("insert into users (email) values (@email) on conflict do nothing", new { email }, transaction);
        var ownerId = await connection.ExecuteScalarAsync<int>("select id from users where email = @email", new { email }, transaction);
        var siteId = await connection.ExecuteScalarAsync<int>("""
            insert into sites (slug, owner_id, draft) values (@slug, @ownerId, @draft::jsonb) on conflict (slug) do nothing returning id
            """, new { slug, ownerId, draft = SiteJson.Write(content) }, transaction);

        if (siteId == 0) return null; // Sin confirmar: tampoco queda la cuenta.
        await transaction.CommitAsync();
        return (siteId, ownerId);
    }

    public async Task<Draft?> FindDraftAsync(string slug, int? ownerId)
    {
        await using var connection = await db.OpenConnectionAsync();
        var row = await connection.QuerySingleOrDefaultAsync<DraftRow>("""
            select id, draft::text as draft, draft_version as version, published_number as number
            from sites where slug = @slug and (@ownerId = 0 or owner_id = @ownerId)
            """, new { slug, ownerId = ownerId ?? 0 });
        return row is null ? null : new Draft(row.Id, SiteJson.Read(row.Draft), row.Version, row.Number);
    }

    /// <summary>Guarda solo si nadie guardó después de <paramref name="version"/>.</summary>
    public async Task<SaveOutcome> SaveAsync(int siteId, SiteContent content, int version)
    {
        await using var connection = await db.OpenConnectionAsync();
        foreach (var id in SiteRules.Photos(content).Select(photo => photo.Id).Distinct())
        {
            if (await connection.ExecuteScalarAsync<int>(
                "select count(*)::int from photos where id = @id and site_id = @siteId", new { id, siteId }) == 0) return SaveOutcome.ForeignPhoto;
        }

        var saved = await connection.ExecuteAsync("""
            update sites set draft = @draft::jsonb, draft_version = draft_version + 1 where id = @siteId and draft_version = @version
            """, new { draft = SiteJson.Write(content), siteId, version });
        return saved == 1 ? SaveOutcome.Saved : SaveOutcome.Conflict;
    }

    /// <summary>Publica el borrador tal como está guardado. False si cambió desde <paramref name="version"/>.</summary>
    public async Task<bool> PublishAsync(int siteId, int version)
    {
        await using var connection = await db.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var current = await connection.ExecuteScalarAsync<int>(
            "select draft_version from sites where id = @siteId for update", new { siteId }, transaction);
        if (current != version) return false;

        await connection.ExecuteAsync("""
            insert into releases (site_id, number, content)
            select id, coalesce((select max(number) from releases where site_id = @siteId), 0) + 1, draft from sites where id = @siteId
            """, new { siteId }, transaction);
        await connection.ExecuteAsync(
            "update sites set published_number = (select max(number) from releases where site_id = @siteId) where id = @siteId",
            new { siteId }, transaction);
        await transaction.CommitAsync();
        return true;
    }

    public async Task<List<Release>> ReleasesAsync(int siteId)
    {
        await using var connection = await db.OpenConnectionAsync();
        return (await connection.QueryAsync<Release>("""
            select number, published_at as publishedat from releases where site_id = @siteId order by number desc limit 30
            """, new { siteId })).AsList();
    }

    /// <summary>Trae una publicación anterior al borrador. Lo publicado no cambia hasta volver a publicar.</summary>
    public async Task<bool> RestoreAsync(int siteId, int number)
    {
        await using var connection = await db.OpenConnectionAsync();
        return await connection.ExecuteAsync("""
            update sites set draft = r.content, draft_version = draft_version + 1
            from releases r where sites.id = @siteId and r.site_id = @siteId and r.number = @number
            """, new { siteId, number }) == 1;
    }

    public Task<SiteContent?> FindPublishedAsync(string slug) => PublishedAsync("s.slug = @key", slug);

    public Task<SiteContent?> FindPublishedByHostAsync(string host) =>
        PublishedAsync("s.id = (select site_id from domains where host = @key)", host);

    private async Task<SiteContent?> PublishedAsync(string condition, string key)
    {
        await using var connection = await db.OpenConnectionAsync();
        var json = await connection.QuerySingleOrDefaultAsync<string>($"""
            select r.content::text from sites s join releases r on r.site_id = s.id and r.number = s.published_number where {condition}
            """, new { key });
        return json is null ? null : SiteJson.Read(json);
    }

    public async Task<bool> IsClientHostAsync(string host)
    {
        await using var connection = await db.OpenConnectionAsync();
        return await connection.ExecuteScalarAsync<int>("select count(*)::int from domains where host = @host", new { host }) == 1;
    }

    /// <summary>False si ese dominio ya es de otro sitio.</summary>
    public async Task<bool> AddDomainAsync(int siteId, string host)
    {
        await using var connection = await db.OpenConnectionAsync();
        await connection.ExecuteAsync("insert into domains (host, site_id) values (@host, @siteId) on conflict do nothing", new { host, siteId });
        return await connection.ExecuteScalarAsync<int>("select site_id from domains where host = @host", new { host }) == siteId;
    }

    /// <summary>Null si el sitio ya llegó al máximo de fotos.</summary>
    public async Task<string?> AddPhotoAsync(int siteId, ImageFile image, byte[] bytes)
    {
        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        await using var connection = await db.OpenConnectionAsync();
        var added = await connection.ExecuteAsync("""
            insert into photos (id, site_id, content_type, width, height, bytes)
            select @id, @siteId, @type, @width, @height, @bytes where (select count(*) from photos where site_id = @siteId) < @max
            """, new { id, siteId, type = image.ContentType, width = image.Width, height = image.Height, bytes, max = MaxPhotosPerSite });
        return added == 1 ? id : null;
    }

    public async Task<StoredPhoto?> FindPhotoAsync(string id)
    {
        await using var connection = await db.OpenConnectionAsync();
        return await connection.QuerySingleOrDefaultAsync<StoredPhoto>(
            "select content_type as contenttype, bytes from photos where id = @id", new { id });
    }
}
