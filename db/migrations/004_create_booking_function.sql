-- 004_create_booking_function.sql
-- PL/pgSQL function that implements the atomic booking logic using
-- pessimistic row-level locking (SELECT ... FOR UPDATE SKIP LOCKED).
--
-- This function:
-- 1. Locks the ticket_categories row to get a consistent seat count
-- 2. Counts existing bookings for the category
-- 3. If seats remain, inserts a new booking and returns 'confirmed'
-- 4. If no seats remain, returns 'rejected'
--
-- SKIP LOCKED ensures that if another transaction holds the lock,
-- this transaction skips it rather than blocking (non-blocking behavior).

CREATE OR REPLACE FUNCTION attempt_booking(
    p_tracking_id UUID,
    p_category_id INT,
    p_user_id VARCHAR(255)
) RETURNS TABLE(result_status TEXT, result_seat_number INT) AS $$
DECLARE
    v_total_seats INT;
    v_booked_count INT;
    v_next_seat INT;
    v_locked BOOLEAN := FALSE;
BEGIN
    -- Step 1: Try to acquire a row-level lock on the category.
    -- SKIP LOCKED means if another transaction has this row locked,
    -- we get zero rows back instead of blocking.
    SELECT tc.total_seats INTO v_total_seats
    FROM ticket_categories tc
    WHERE tc.id = p_category_id
    FOR UPDATE SKIP LOCKED;

    IF NOT FOUND THEN
        -- Either the category does not exist or another transaction holds the lock.
        -- Return rejected -- the caller can retry via the Redis consumer.
        result_status := 'rejected';
        result_seat_number := 0;
        RETURN NEXT;
        RETURN;
    END IF;

    v_locked := TRUE;

    -- Step 2: Count how many seats are already booked.
    SELECT COUNT(*) INTO v_booked_count
    FROM bookings
    WHERE category_id = p_category_id;

    -- Step 3: Check availability.
    IF v_booked_count >= v_total_seats THEN
        result_status := 'rejected';
        result_seat_number := 0;
        RETURN NEXT;
        RETURN;
    END IF;

    -- Step 4: Assign the next seat number and insert.
    v_next_seat := v_booked_count + 1;

    INSERT INTO bookings (tracking_id, category_id, seat_number, user_id, status)
    VALUES (p_tracking_id, p_category_id, v_next_seat, p_user_id, 'confirmed');

    result_status := 'confirmed';
    result_seat_number := v_next_seat;
    RETURN NEXT;
    RETURN;

EXCEPTION
    WHEN unique_violation THEN
        -- The UNIQUE constraint on (category_id, seat_number) caught a race.
        -- This is the absolute last safety net.
        result_status := 'rejected';
        result_seat_number := 0;
        RETURN NEXT;
        RETURN;
END;
$$ LANGUAGE plpgsql;
