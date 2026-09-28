-- 002_create_ticket_categories.sql
-- Categories represent ticket tiers (VIP, General, etc.) with a fixed seat inventory.

CREATE TABLE IF NOT EXISTS ticket_categories (
    id              SERIAL PRIMARY KEY,
    event_id        INT NOT NULL REFERENCES events(id) ON DELETE CASCADE,
    name            VARCHAR(100) NOT NULL,
    total_seats     INT NOT NULL CHECK (total_seats > 0),
    price_cents     INT NOT NULL CHECK (price_cents >= 0),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),

    CONSTRAINT uq_category_per_event UNIQUE (event_id, name)
);

CREATE INDEX idx_categories_event ON ticket_categories (event_id);
