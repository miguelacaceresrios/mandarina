create table users (
    id            int generated always as identity primary key,
    email         text not null unique check (email = lower(email)),
    password_hash text,                       -- null hasta que acepta la invitación
    is_admin      boolean not null default false,
    created_at    timestamptz not null default now()
);

create table invitations (
    token_hash text primary key,              -- el enlace completo solo lo tiene quien lo recibe
    user_id    int not null references users on delete cascade,
    expires_at timestamptz not null
);

create table sites (
    id            int generated always as identity primary key,
    slug          text not null unique check (slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$' and length(slug) <= 50),
    owner_id      int not null references users,
    draft         jsonb not null,
    draft_version int not null default 1,     -- cambia en cada guardado: evita que dos pestañas se pisen
    published_number int,
    created_at    timestamptz not null default now()
);

create index on sites (owner_id);

-- Cada publicación queda guardada para poder volver a ella.
create table releases (
    site_id      int not null references sites on delete cascade,
    number       int not null,
    content      jsonb not null,
    published_at timestamptz not null default now(),
    primary key (site_id, number)
);

alter table sites add foreign key (id, published_number) references releases (site_id, number);

create table domains (
    host    text primary key check (host = lower(host)),
    site_id int not null references sites on delete cascade
);

-- Las fotos van en la base: una sola copia de seguridad guarda el sitio entero.
create table photos (
    id           text primary key check (id ~ '^[0-9a-f]{32}$'),
    site_id      int not null references sites on delete cascade,
    content_type text not null,
    width        int not null,
    height       int not null,
    bytes        bytea not null,
    created_at   timestamptz not null default now()
);

create index on photos (site_id);
