-- init.sql
-- Master initialization script executed by PostgreSQL on first container start.
-- Runs migrations in order, then seeds the database.

\i /docker-entrypoint-initdb.d/migrations/001_create_events.sql
\i /docker-entrypoint-initdb.d/migrations/002_create_ticket_categories.sql
\i /docker-entrypoint-initdb.d/migrations/003_create_bookings.sql
\i /docker-entrypoint-initdb.d/migrations/004_create_booking_function.sql
\i /docker-entrypoint-initdb.d/seed/seed_data.sql
