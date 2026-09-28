-- 001_create_events.sql
-- Events represent concerts, sports games, etc.

CREATE TABLE IF NOT EXISTS events (
    id              SERIAL PRIMARY KEY,
    name            VARCHAR(255) NOT NULL,
    venue           VARCHAR(255) NOT NULL,
    event_date      TIMESTAMPTZ NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX idx_events_date ON events (event_date);
