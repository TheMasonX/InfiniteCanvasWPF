# InfiniteCanvasWPF — Audit Delta #11

**Scope of this pass:** No new commits since Delta #10 (`63e8c43` still `origin/main` HEAD). First confirmed the retained-mode annotation overlay work (`e53c2ad`/`e0b0669`) genuinely closes `ICW-BUG-019` from the requirements audit — traced `CreateAnnotationOverlayState`/`UpdateAnnotationLabel` and confirmed the `Border`/`TextBlock` construction is properly guarded (`if (state.LabelPanel is null || ...)`, only built once per pooled `AnnotationOverlayState`, reused across frames thereafter) with a real capped free-list (`_detachedAnnotationOverlayStates`, `MaxDetachedAnnotationOverlayStates`) backing it. No issue found there — closing the loop on a Definition-of-Done item from the requirements audit. Then moved to previously-unexamined `InfiniteCanvas.Core` utility types, where this pass's finding is.

---

## New Finding — `BoundedNumeric.TryParse`'s integer branch can throw `ArgumentException` for any narrow (sub-1.0) min/max range, in a type explicitly documented as the shared parse path for every bounded control in the app

`BoundedNumeric` (`InfiniteCanvas.Core`) is documented as *"the single parse, clamp, and format path shared by the slider and the text box of a `SliderTextBox`"* — i.e., every numeric input control in the app is meant to route through it. Its integer branch:

```csharp
case NumericKind.Integer:
    if (!int.TryParse(trimmed, ...)) return false;
    value = Math.Clamp(intValue, (int)Math.Ceiling(minimum), (int)Math.Floor(maximum));
    return true;
```

`Math.Clamp(int, int, int)` throws `ArgumentException` when its `min` argument exceeds its `max` argument. Rounding `minimum` up and `maximum` down before clamping means any caller-supplied range narrower than 1.0 unit wide, positioned such that no whole integer falls inside it, inverts the two bounds after rounding — e.g. `minimum = 5.1, maximum = 5.9` → `Ceiling(5.1) = 6`, `Floor(5.9) = 5` → `Math.Clamp(intValue, 6, 5)` → throws the moment a user types any valid integer into that box. The double branch has no equivalent issue (it clamps against the original, un-rounded `minimum`/`maximum` directly, so `minimum <= maximum` is preserved by construction).

**Reachability, checked against every current call site:** grepped every `SliderTextBox` declaration in `MainWindow.xaml` — six controls, all `Integer`-kind ranges are at least 1 unit wide (`1–32`, `1–65536`, `0–256`, `0–2147483647`, etc.), so this specific crash is **not reachable with today's configuration.** Same shape as several findings earlier in this audit series: a real, verified defect in a shared utility, currently dormant only because every existing caller happens to avoid the triggering condition — which is exactly the kind of thing that survives review indefinitely until a future feature (a narrow-range integer control — a percentage broken into single-digit bands, a small enum-like count with a tight ceiling) adds a caller that hits it, with a crash that will look unrelated to whoever's touching `SliderTextBox` at the time, since the actual defect is two files away in a Core utility they may not think to suspect.

**Recommendation:** Guard the integer branch explicitly rather than relying on `Math.Clamp` to reject the inverted-bounds case for you — e.g. `var lower = (int)Math.Ceiling(minimum); var upper = (int)Math.Floor(maximum); value = lower > upper ? Math.Clamp(minimum, ...)`-style fallback, or simply document + assert the precondition (`Debug.Assert(Math.Ceiling(minimum) <= Math.Floor(maximum))`) so a future narrow-range caller fails fast in development rather than crashing a user's session. Cheap, local, one-method fix; worth a small ticket rather than a full audit item on its own, but flagged here since it's exactly the class of "shared-utility landmine" this audit series keeps surfacing in the tile/cache/canvas code — this is the first one found in the plain-utility layer rather than the rendering/coordinator core.

---

*This delta report should be read alongside `icw-wave-e-audit.md`, `icw-wave-e-audit-delta-2.md` through `-10.md`, and `icw-viewport-requirements-audit.md`. It does not repeat their content.*
