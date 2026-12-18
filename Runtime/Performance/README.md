# Performance

`OutlinePerformanceProfile` is a struct for the capture families. Resolution sets the texel budget; Frequency selects OnDemand, FrameInterval or TimeInterval; Quality selects Exact or Fast; Latency selects Async or Immediate. Defaults are 256/OnDemand/Exact/Async. Exact Immediate performs synchronous readback. Without the required capability, Fast falls back to Exact as in Outline2D. Async does not guarantee a new field every frame.

Outline3D uses its own render-target, ROI and cache settings. See its [cache contract](../../README.md#roi-and-cache-contract). Smaller work regions do not imply smaller persistent allocations or eliminate clear/composite costs. Measure actual API, formats, pass counts, memory and workload; neither source review nor a small fixture establishes a fixed FPS target.
