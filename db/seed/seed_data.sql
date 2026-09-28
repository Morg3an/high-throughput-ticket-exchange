-- seed_data.sql
-- Seed data: 1 event with 1 VIP category containing exactly 5 seats.
-- This is the target for the load test: 10,000 users fighting for 5 seats.

INSERT INTO events (name, venue, event_date)
VALUES ('Distributed Systems Summit 2026', 'Kenyatta International Convention Centre', '2026-12-15 18:00:00+03')
ON CONFLICT DO NOTHING;

INSERT INTO ticket_categories (event_id, name, total_seats, price_cents)
VALUES (1, 'VIP', 5, 50000)
ON CONFLICT DO NOTHING;
