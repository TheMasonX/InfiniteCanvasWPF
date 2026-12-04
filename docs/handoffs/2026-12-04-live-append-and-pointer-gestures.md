# Live append and pointer gestures

The demo stages all catch-up rows before it publishes the batch.
A WPF probe stops generation during row two and verifies that a retry publishes one scene change.
The viewport cancels pointer gestures when it loses capture. Slow drags preserve the selected defect.
The Release build passes with zero warnings. Windows tests cover anchor capture loss and slow drag.
Existing owners are ICW-368 and ICW-390. See their tickets for the remaining evidence.
