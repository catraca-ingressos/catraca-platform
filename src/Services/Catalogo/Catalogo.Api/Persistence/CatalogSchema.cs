namespace Catalogo.Api.Persistence;

public static class CatalogSchema
{
    public const string CreateTablesSql = """
        create table if not exists events (
            id uuid primary key,
            name text not null,
            venue text not null,
            starts_at timestamptz not null
        );
        create index if not exists ix_events_starts_at on events (starts_at, id);
        create table if not exists sectors (
            id uuid primary key,
            event_id uuid not null references events (id),
            name text not null,
            price_in_cents integer not null
        );
        create table if not exists seats (
            id uuid primary key,
            sector_id uuid not null references sectors (id),
            row text not null,
            number integer not null,
            status text not null default 'available' check (status in ('available', 'held', 'sold')),
            reservation_id uuid null,
            unique (sector_id, row, number)
        );
        alter table seats add column if not exists status text not null default 'available';
        alter table seats add column if not exists reservation_id uuid null;
        create index if not exists ix_sectors_event_id on sectors (event_id);
        """;
}