# Tile scheduling and shutdown

ICW-369 closes admission before disposal signals cancellation.
ICW-370 makes admitted workers enter cleanup even when cancellation precedes factory execution.
ICW-371 replaces claimant registrations without waiting under the claimant lock.
ICW-372 makes publication and retirement of coalesced workers atomic with respect to new requests.
ICW-376 reports callback errors with their role and tile cache key.

Tests hold worker entry, exercise cancellation during disposal, and force synchronous coalescer reentry.
The callback test verifies that logging and later notifications survive earlier callback failures.
The Release build reports zero warnings and errors. All 266 Core and 72 Windows tests pass. Tracker validation covers 280 task files.
