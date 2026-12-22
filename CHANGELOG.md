# Changelog

## [1.1.0] - 2026-12-22

- Add opt-in Async latency to cached Visible 3D groups on the packed wide path. Split five jumps over three rendered frames and publish depth and offsets together.
- Recompute local field regions for rigid motion, retain live occlusion and report pending work and displayed capture age.
- Test continuous motion, repeated renders, lost checkpoints, changing cameras, resize and disposal.

## [1.0.15] - 2026-12-22

- Check the jump neighbourhood once for interior pixels during wide outline rebuilds. Preserve per-sample clipping at work and texture boundaries, the original seed order and both live depth tests.
- Compare cached and full-frame outlines at all four clipped screen corners.

## [1.0.14] - 2026-12-22

- Add an opt-in Use Depth Attachment setting on OutlineFeature to avoid requesting a camera depth copy for single-sample Visible outlines after transparents.
- Expose the actual depth source through RenderDiagnostics.UsesDepthAttachment. Test moving occluders, camera depth requests and visibility changes.

## [1.0.13] - 2026-12-22

- Reuse the nearest-depth texture for coverage on supported cached Visible outlines above 4 and up to 6.5 render pixels. This removes one coverage texture and the extra geometry pass on OpenGL ES 3.
- Keep alpha clipping, live scene depth, seed selection and fallback paths intact. Cover clip-plane boundaries and recovery after depth texture loss in rendering tests.

## [1.0.12] - 2026-12-22

- Store the final nearest-seed offset at one byte per pixel for supported cached Visible radii above 4 and up to 6.5 pixels. Keep jump comparisons in full precision and evaluate live depth on each render.
- Limit temporary jump textures to a padded region for these cached outlines. Retain the original pixel grid, width and occlusion.
- Reuse snapshot and recording buffers. Skip duplicate-renderer scans for groups with only explicit sources, and skip depth requests from zero-width or transparent groups.

## [1.0.11] - 2026-12-21

- Bind live scene depth per draw, reuse Render Graph property blocks and discard previous attachment contents only on fully cleared passes.
- Expose the latest completed 3D render as numeric diagnostics, including mask generation, revisions and pass counts. Format the status message only when requested.

## [1.0.10] - 2026-12-21

- Combine seed creation with the first jump for wide Visible outlines. Preserve seed ordering and work bounds while removing one full intermediate field.
- Skip live depth sampling for empty, covered and out-of-radius pixels. Keep both scene depth checks for visible rim pixels.

## [1.0.9] - 2026-12-21

- Skip empty pixels when a narrow Visible outline reuses its mask. Preserve the original resolution, fractional edges and live depth tests.
- Rebuild cached outline textures after a native allocation is lost.

## [1.0.8] - 2026-12-20

- Expose URP shader registration and per-renderer feature setup through typed Core CLI actions.

## [1.0.7] - 2026-12-19

- Release the Unity 6000.7 outline package with Odin Inspector 4.1 under `ODIN_INSPECTOR_4_1`.


## [1.0.3] - 2026-12-13

### Changed
- Skip distance samples that cannot affect AlwaysVisible outline coverage for radii above 4 and up to 6.5 render pixels. The output width, tint and depth rules are unchanged.

## [1.0.2] - 2026-12-13

### Fixed
- Rebuild AlwaysVisible coverage in two full-resolution distance passes for radii above 4 and up to 6.5 render pixels on supported devices. This keeps the same width and tint controls. Visible groups continue to use live scene depth.

## [1.0.1] - 2026-12-13

### Fixed
- Read exact texels when propagating wide outlines and separate the OpenGL ES 3 coverage and depth draws to keep their outputs distinct. The jump-flood shader now targets shader model 3.5. On unsupported devices, the disk fallback remains limited to 32 render pixels.
- Cache full-precision, tint-independent Outline3D coverage for AlwaysVisible groups and wide nearest-seed fields for Visible groups, while retaining current scene-depth tests for Visible output. Include the complete jump dependency halo in conservative field work and avoid requesting scene depth for coverage-only cameras.
- Retire replaced cached textures and captured materials through their shared enclosing rendering context. Install lifetime tracking before renderer/pass creation; retire resources only at a trusted enclosing context boundary. Expose internal executed mask, field, seed, jump and work-region diagnostics for package verification.
- Keep viewport-pixel scissors independent of texture sampling origins when composing to a backbuffer; retain the required sampling UV transform.

### Changed

- Migration for `com.riseon.outline@2.0.0`: the package ID remains `com.riseon.outline`. Use namespace `RiseOn.Outline`. Update assembly references and singular RiseOn settings/resource paths together. No compatibility aliases are provided.

## [1.0.3] - 2026-12-13

### Changed
- Skip distance samples that cannot affect AlwaysVisible outline coverage for radii above 4 and up to 6.5 render pixels. The output width, tint and depth rules are unchanged.

## [1.0.2] - 2026-12-13

### Fixed
- Rebuild AlwaysVisible coverage in two full-resolution distance passes for radii above 4 and up to 6.5 render pixels on supported devices. This keeps the same width and tint controls. Visible groups continue to use live scene depth.

## [1.0.1] - 2026-12-13

### Fixed
- Read exact texels when propagating wide outlines and separate the OpenGL ES 3 coverage and depth draws to keep their outputs distinct. The jump-flood shader now targets shader model 3.5. On unsupported devices, the disk fallback remains limited to 32 render pixels.
- Cache full-precision, tint-independent Outline3D coverage for AlwaysVisible groups and wide nearest-seed fields for Visible groups, while retaining current scene-depth tests for Visible output. Include the complete jump dependency halo in conservative field work and avoid requesting scene depth for coverage-only cameras.
- Retire replaced cached textures and captured materials through their shared enclosing rendering context. Install lifetime tracking before renderer/pass creation; retire resources only at a trusted enclosing context boundary. Expose internal executed mask, field, seed, jump and work-region diagnostics for package verification.
- Keep viewport-pixel scissors independent of texture sampling origins when composing to a backbuffer; retain the required sampling UV transform.

## [1.0.0] - 2026-12-10

### Added
- Introduced the separate Outline package, with per-object and group components for Sticker and UI output.
- Separated color, capture and membership interfaces. Runtime overrides do not change authored defaults, and an old capture cannot reappear after replacing group membership.
- Retained Sticker profiles, fields, shadows and sorting, and added orthographic camera projection and support for untextured geometry.
- Added depth-aware 3D groups with dedicated mask/depth targets, dilation/JFA, output-relative width, mesh-instance sources and capability diagnostics.
- Added a setup page that checks Graphics/Quality configuration by rendering family. Fix actions run only when explicitly selected.
- Added opt-in conservative ROI and mask caching while retaining current scene-depth evaluation in the compositor.
- Allowed Auto to select C1 for a padded FullRect Sticker or an unmasked Simple Image on D3D11 Linear, with coverage checked against Separate in the image fixture.

### Fixed
- Sticker Auto retains Separate output when slot 0 has a MaterialPropertyBlock, and rechecks C1 after that block is removed.
- Sticker Auto rechecks changes to geometry on the same Sprite and uses Separate when coverage is insufficient. Restoring FullRect can reuse the alpha check while the texture is unchanged.
- Sticker scaling, Image resizing and width changes reuse alpha/padding checks until artwork changes or is invalidated.
- Both group components hide Backend controls and explain that they always use Separate.
- Outline3D resolves proxy sources and participation before diagnosing renderer types. Disabling an unsupported renderer does not remove the outline of a participating mesh.
