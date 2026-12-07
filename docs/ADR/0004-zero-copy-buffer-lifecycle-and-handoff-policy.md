# ADR-0004: Zero-Copy Buffer Lifecycle and Handoff Policy

- Status: Accepted
- Date: 2026-07-24
- Updated: 2026-12-06

## Active inspection frame handoff

The inspection app draws each frame directly into a new WPF bitmap on a raster worker. The worker unlocks and freezes the bitmap before publishing it through `CanvasFrame`. The published frame owns its pixels. Later draws and factory disposal leave those pixels valid while WPF displays the frame.

`CanvasFrame` requires a frozen raster. A host that supplies a memory-mapped raster also owns the backing storage lifetime and must preserve its pixels while WPF can display it. Freezing an `InteropBitmap` does not prevent a write to its mapping.

The inspection app uses owned frames for stable presentation without a composition fence. The raster worker draws into the owned frame instead of copying a completed frame out of its scratch section. The [December 6 measurements](../handoffs/2026-12-06-multi-viewport-render-latency.md) document the cost of the previous copy.

## Historical context for mapped buffers

The original rendering path used memory-mapped sections and `InteropBitmap`. `ZeroCopyBitmapFactory` owned a mapped buffer. `MainWindow` rotated two factories to reduce allocations.

## Policy for callers that reuse mapped buffers

Adopt the following lifecycle and ownership policy for zero-copy buffers:

- one `ZeroCopyBitmapFactory` owns exactly one memory mapping and mapped view for its lifetime,
- pixel writes occur only through the owning factory, under its internal lifetime gate,
- every presented frame is created as a frozen `InteropBitmap`,
- ownership of active/pending factories is managed by `FrameBufferPool` at the presenter level,
- a buffer that leaves the screen is rewritten only after WPF has composed at least two more frames (composition fence, ICW-318),
- recycling of previously presented mappings is allowed only under this composition-fenced policy,
- disposal order must preserve mapping validity while any presented bitmap may still be consumed by WPF composition.

Stress validation for the minimum safe buffering depth remains tracked under ICW-318.

## Previous app synchronization mechanism (2026-08-04)

`MainWindow` previously reused a just-presented buffer as the next back buffer. The next draw could clear the buffer while WPF still read it. Users saw black flashes during fast scrolling (ICW-021 / ICW-P0-BUFFER-REUSE-SYNC).

`FrameBufferPool` (src/InfiniteCanvas.Rendering/FrameBufferPool.Windows.cs) owns the buffer lifecycle with a composition fence:

- front: the buffer currently presented to WPF,
- back: the buffer the next frame renders into (reused from a stale frame, or newly allocated),
- retiring and confirmed: two handoff stages a buffer must pass through after it leaves the screen.

The previous app subscribed to `CompositionTarget.Rendering` and called `FrameBufferPool.OnCompositionFrame()` once per pass. A retired buffer moves from retiring to confirmed on the first pass and from confirmed to reusable on the second. `AcquireBackBuffer` reuses confirmed buffers and disposes those whose size no longer matches the viewport.

The fixed one-frame delay used earlier (triple buffering, ICW-P0-BUFFER-REUSE-SYNC) was probabilistic. WPF composition can lag more than one frame when the render loop is saturated, and the user still saw black horizontal bands during fast scroll. The two-pass fence makes reuse conditional on real composition progress. Steady-state memory stays at two or three native sections; worst-case transient memory stays bounded by the existing 4096x4096 viewport clamp (about 64 MiB per BGRA32 section).

## Consequences

Benefits:

- codifies invariants already relied on by rendering code,
- reduces risk of accidental ownership or disposal regressions,
- makes safety assumptions explicit for future optimizations.

Trade-offs:

- stricter lifecycle rules may limit aggressive reuse optimizations,
- additional validation effort is required before acceptance,
- potential increase in temporary memory use if policy requires deeper buffering.

Follow-ups:

- keep the two-pass fence unless profiling shows composition lag exceeds two frames under load,
- consider ICW-007 (retained overlay pooling) to reduce per-frame UI-thread visual rebuild cost, which worsens composition lag during fast scroll.
