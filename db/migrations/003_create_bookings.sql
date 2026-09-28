-- 003_create_bookings.sql
-- Each booking claims one seat in a category. The UNIQUE constraint on
-- (category_id, seat_number) is the absolute last line of defense against
-- double-bookings, even if every upstream lock fails.

CREATE TYPE booking_status AS ENUM ('confirmed', 'rejected', 'pending');

CREATE TABLE IF NOT EXISTS bookings (
    id              SERIAL PRIMARY KEY,
    tracking_id     UUID NOT NULL UNIQUE,
    category_id     INT NOT NULL REFERENCES ticket_categories(id) ON DELETE CASCADE,
    seat_number     INT NOT NULL CHECK (seat_number > 0),
    user_id         VARCHAR(255) NOT NULL,
    status          booking_status NOT NULL DEFAULT 'pending',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),

    -- THE SAFETY NET: No two confirmed bookings for the same seat.
    CONSTRAINT uq_seat_booking UNIQUE (category_id, seat_number)
);

CREATE INDEX idx_bookings_tracking ON bookings (tracking_id);
CREATE INDEX idx_bookings_category ON bookings (category_id);
CREATE INDEX idx_bookings_user ON bookings (user_id);
