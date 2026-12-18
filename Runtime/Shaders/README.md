# Shaders

Outline shaders retain their own `RiseOn/Outline` identities. An archived Outline installation retains separate identities during manual migration. Capture-family masks form a silhouette union, and JumpFlood builds their distance fields. Sticker shaders are not a substitute for depth-aware 3D rendering.

Outline3D uses dedicated depth/coverage passes. AlwaysVisible coverage entry points do not sample target or scene depth. Visible evaluates resolved scene depth at the seed and destination, including when wide seed fields are cached. Keep full-float coverage and seed requirements consistent with the C# capability checks. Sampling UV origins do not define viewport-pixel scissor coordinates. Keep these transforms separate. A successful Editor shader path does not establish native shader inclusion or support for another graphics API.
