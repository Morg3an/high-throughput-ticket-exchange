#!/usr/bin/env bash
set -euo pipefail

# Automated test script for git bisect run
# Exit 0 = GOOD (No race condition, lock properly protects awaited DB transaction)
# Exit 1 = BAD  (Race condition detected: non-awaited DB transaction inside lock)

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
TARGET_FILE="$REPO_ROOT/src/TicketExchange.Worker/Services/StreamConsumer.cs"

echo "[TEST] Inspecting $TARGET_FILE for un-awaited asynchronous DB operations..."

if [ ! -f "$TARGET_FILE" ]; then
    echo "[TEST:SKIP] Target file does not exist at this commit"
    exit 125
fi

# Verify proper await on ProcessBookingAsync
if grep -q "await _bookingProcessor.ProcessBookingAsync" "$TARGET_FILE"; then
    echo "[TEST:PASS] DB transaction is properly awaited inside distributed lock scope."
    exit 0
else
    echo "[TEST:FAIL] Race condition detected! DB transaction is NOT properly awaited before lock release."
    exit 1
fi
