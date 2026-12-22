# RiseOn Outline

Use `com.riseon.outline` for merged Sticker, uGUI and depth-aware 3D silhouettes. Outline owns its current package identity and GUIDs. Project references are updated by the integrating project during the breaking migration.

## Contents

- [Overview](#overview)
- [Installation](#installation)
- [Components](#components)
- [Quick start](#quick-start)
- [3D setup and behavior](#3d-setup-and-behavior)
- [Requirements](#requirements)
- [Change log](#change-log)
- [License](#license)

## Overview

Choose Sticker for sprites and meshes treated as flat artwork, Graphic for Canvas output, or Outline3D for depth-aware outlines. Each owner carries its own style; there is no global style preset.

## Installation

Install a licensed copy of Odin Inspector first. Add the RiseOn scoped registry:

```json
{
  "scopedRegistries": [{"name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"]}],
  "dependencies": {"com.riseon.outline": "file:../LocalPackages/Outline"}
}
```

For a registry installation, use:

<!-- riseon:self-install -->
```json
{"com.riseon.outline": "1.1.0"}
```
<!-- /riseon:self-install -->

For Git installation, use `https://github.com/riseongamestudio/Outline.git`. Internal development clones use `git@github-riseon:riseongamestudio/Outline.git`. For local source, put the checkout at `LocalPackages/Outline` in the Unity project root. The `file:` path above is relative to `Packages`.

## Components

| Output | Per-object component | Group component |
| --- | --- | --- |
| Sticker from SpriteRenderer/MeshRenderer | `RendererOutline` | `RendererOutlineGroup` |
| uGUI | `GraphicOutline` | `GraphicOutlineGroup` |
| Depth-aware 3D | `Outline3D` | `Outline3DGroup` |

Attach a per-object component to its target. `IncludeChildren` also permits a root containing only Transform/SortingGroup. Collection runs on enable, `Invalidate()` and direct child changes; deeper changes require `Invalidate()`. Hidden output, Particle, Line and Skinned renderers are outside this collector.

Use a group for a shared silhouette and dynamic membership. Inspector defaults are the authored set; Effective displays the current set in Play Mode. `SetTargets` immediately copies and deduplicates the enumerable, replacing the entire set. Null or empty input keeps the set empty. The first `Add`, `Remove` or `SetEnabled` copies defaults into runtime state. `SetEnabled` does not change `Renderer.enabled` and does not add a target that is absent. `UseDefaultTargets` resets participation overrides. Runtime mutation does not write the scene or prefab.

## Quick start

```csharp
outline.Performance = OutlinePerformanceProfile.Default;
outline.SetTargets(renderers);
outline.SetEnabled(renderer, false);
outline.UseDefaultTargets();
```

Choose `LocalPlane` when group output should follow its owner. Output is a hidden child of the group owner and uses its nearest SortingGroup. Per-object output uses the target's context. One output has one sorting slot; a single order cannot interleave it across multiple SortingGroups. The package does not add SortingGroups, change SortAtRoot or reparent the group owner.

Choose `ViewCamera` with an explicitly assigned orthographic camera. Output faces the camera at the bounds center, while the group component retains ownership and sorting context. One component has one camera binding; exclude its output layer from secondary cameras when needed. The shader positions vertices and world bounds using the camera basis. Capture is checked again before camera rendering. Orthographic pan/zoom retains the current field. When camera direction or geometry changes, Async finishes the pending capture with its recorded basis, then captures the newest input.

Choose Exact/Fast, Async/Immediate and OnDemand/FrameInterval/TimeInterval through the [performance profile](Runtime/Performance/README.md). Each LateUpdate performs an O(n) membership check. Replacing targets, disabling or destroying them cancels the old generation and hides an invalid field. Immediate produces a field in the capture frame; Async may temporarily have no output. Async prevents stale membership output but does not promise an immediately available new outline. Disable/enable preserves overrides without restoring an old field.

With OnDemand, call `Invalidate()` after editing vertices on the same Mesh, calling `Sprite.OverrideGeometry()`, or changing material/texture data. FrameInterval recaptures geometry at the selected interval. Sprite assignment and flip changes invalidate automatically. `Invalidate()` retains the current field while recapturing the same targets; `SetTargets` always hides and recaptures, even for the same set. Moving the entire LocalPlane group does not itself require recapture.

For `RendererOutline` and `GraphicOutline`, Advanced exposes `Backend = Separate` or `Auto`. Groups always use Separate. On D3D11 with Linear color space, Auto can use InObject for one FullRect SpriteRenderer or one unmasked Simple Image, with Exact or Fast. Assign `RiseOn/Outline/SpriteInObject` or `RiseOn/Outline/GraphicInObject`, disable Independent Order, and use an unpacked readable sprite with binary alpha and sufficient transparent padding. Sticker output needs the slot immediately behind the artwork in the same sorting layer. If SpriteRenderer has a MaterialPropertyBlock in slot 0, Auto uses Separate and leaves that block intact. Image's in-object outline follows Canvas composition order. Other combinations use Separate and explain why in Reason. After changing sprite pixels at runtime, call `Invalidate()` to recapture and recheck alpha and padding.

Sticker capture preserves texture alpha for sprite/Spine artwork; meshes without textures contribute opaque coverage. Capture does not reproduce dissolve, GPU vertex deformation, input SpriteMask or arbitrary custom shader behavior. MaskInteraction applies only to output. UI output needs the same Canvas/mask context. C2 is a hidden child following Canvas hierarchy and draws outside the silhouette. Output does not receive raycasts or reserve layout space.

## 3D setup and behavior

The Core AI CLI accepts `outline.resources.apply` with `{}` to install Outline shaders in URP Global Settings. For cameras using 3D groups, use `outline.renderer.addFeature` with `{"rendererPath":"Assets/Settings/UniversalRenderer.asset"}`. Use the exact path of a configured renderer. The action refuses Renderer2D, unsaved edits and unconfigured assets. Preview lists the affected asset. Applying an already configured setup leaves it unchanged.

Add `OutlineFeature` to a Universal Renderer through Project Settings > RiseOn > Outline. The page checks shaders for families found in build scenes or prefabs. It checks OutlineFeature only when 3D usage exists and changes Renderer Data only through an explicit Fix action. It displays build-target MSAA/Graphics API settings and format support measured on the Editor GPU. Scanning covers Graphics/Quality settings and scene/prefab dependencies, not unknown future runtime cameras. Renderer2D supports Sticker/UI; the 3D path reports Unsupported there.

Use `Outline3D` for its target or children, or `Outline3DGroup` for renderers and `IOutline3DSource` providers. Each group owns its membership. A renderer/provider may participate in multiple groups; removing or disposing one owner does not remove another's registration. A group does not dispose a caller-owned provider. Providers must supply an empty snapshot after disposal and update their revision when mesh, submesh, matrix or pose changes. An empty snapshot clears old coverage at the next render. A participating source's `Represents` replaces the matching renderer in that group and warns once; it still replaces the renderer when the source snapshot is empty. Per-object `Outline3D` reports Unsupported when it finds only SkinnedMeshRenderer, and NoTargets for an empty set. Scene unload removes registrations.

Width uses OutputPixels or ReferenceHeight and is converted using the actual render-target height. DepthBias is measured in world/eye units. Visible is the default; AlwaysVisible is an explicit x-ray mode. Visible renders nearest target depth into a private single-sample texture, compares against resolved URP scene depth and does not write camera depth. Visibility is checked at both the seed and destination pixel. A group does not draw internal outlines between its members.

At up to 4 render pixels, disk dilation takes the union of depth-valid seeds, including on sloped surfaces. The search can stop once coverage reaches one. For a radius greater than 4 and at most 6.5 render pixels, AlwaysVisible can compute exact Euclidean coverage in two passes. This requires the wide shader with both distance passes, RG32 float support and a supported full-float coverage target. The row pass stores squared horizontal distances up to 36 and uses 49 when no seed can contribute. Both passes skip samples that cannot change the final coverage. The number of texture reads depends on the radius and mask. Actual GPU time also depends on the device and scene. The column pass takes the minimum squared distance and evaluates the fractional edge. The original mask interior stays clear. Other wide outlines use JFA when the seed shader is supported and RG32 float seeds support rendering and point sampling. Each jump reads integer texel coordinates on the mask grid. JFA keeps one nearest seed; if that seed fails the depth test, the pixel can remain empty even when another seed would pass. When seed support is unavailable, disk fallback is limited to 32 render pixels; larger widths report Unsupported. This is an algorithm limitation, not an assertion that the paths have identical image quality.

Mask format falls back from R8 to RGBA8. For cached Visible outlines with packed offsets and the depth-seed pass, one nearest-depth draw also supplies coverage. The red channel is cleared to one. Written fragments always have red below one, including when depth is packed into RGBA8. The first jump reads that channel directly. In this mode `MaskFormat` is `None`, `DepthFormat` identifies the source texture, and `MaskPasses` is one on a rebuild and zero on a hit. Other Visible paths write a separate mask. They use two draws on OpenGL ES 3 or two simultaneous color targets on other backends. Its nearest target depth uses R32 float when supported, otherwise packed RGBA8; its private depth attachment selects D32, D32/S8 or D24/S8. AlwaysVisible uses coverage-only mask/composite passes without target or scene-depth sampling. The feature requests scene depth only if an admitted Visible group needs it. Native GLES3/Metal format and shader support require separate build/device evidence.

The default injection point is AfterRenderingTransparents, before post-processing. Transparent surfaces that do not write depth can appear below the outline at that stage. For transparent composition after the outline, choose AfterRenderingOpaques with an AfterOpaques depth copy. By default, Visible requires a resolved cameraDepthTexture at the selected stage. It never directly samples a multisampled attachment. Overlay stack cameras do not composite again, leaving overlay HUD above the outline. Base game cameras participate; SceneView requires debugging, and Preview/Reflection cameras do not participate. XR, TAA, dynamic resolution and partial camera viewports are not supported.

### Reading live camera depth

Enable **Use Depth Attachment** on the renderer's OutlineFeature (or set `OutlineFeature.UseDepthAttachment`) when the intended occluders match the camera depth buffer after transparent rendering. The option is off by default. A transparent material that writes depth can occlude the rim here even if an earlier URP depth copy would have missed it. Compare the result with your opaque and transparent occluders before enabling the option in a game.

With AfterRenderingTransparents, a single base game camera resolving the final target, depth texture support, MSAA off and no camera depth texture request, the pass requests intermediate attachments and reads live depth directly at the seed and destination. The other supported configurations keep the resolved depth path. AlwaysVisible never needs scene depth. Check `RenderDiagnostics.UsesDepthAttachment` on the rendered group to see which path ran. Other renderer features can still request their own depth copies. The option does not remove intermediate attachments or the final color blit.

Opaque and alpha-clipped MeshRenderers support BaseMap/MainTex, texture transform, cutoff, BaseColor alpha and property blocks. Transparent targets, custom GPU vertex deformation, Skinned, LODGroup and static-batched targets are not declared supported by the renderer collector. Use an explicit mesh source for a proxy. Ordinary callers do not need to manage Render Graph textures.

Groups render by ascending Priority, then instance ID within the session; later groups alpha-composite over earlier groups. Styles do not merge across groups. Work and storage scale with groups and cameras.

### ROI and cache contract

Enable `ConservativeRoi` or select Static/ExplicitRevision caching when appropriate. EveryRender and a full viewport remain the defaults. ROI expands projected bounds by `ceil(radius) + 1`; unknown/nonfinite bounds or a near-plane crossing use the full viewport. Field work also includes its propagation dependency halo: bounded coverage expands the work area by six pixels, wide JFA uses twice the initial power-of-two jump, while disk work includes its sampling reach. Scissoring work does not mean textures are allocated at ROI size; persistent textures still use the target descriptor, and clears remain part of the cost.

Static requires callers to keep geometry stable or invalidate it. ExplicitRevision requires a revision change when editing vertices on the same Mesh. Cache identity includes camera projection, owner/source/explicit revisions, membership, mesh/submesh, transforms and alpha-clip inputs. Field identity also includes mask generation, descriptor/formats, radius, algorithm mode and output/work regions. Tint is applied during composition rather than baked into cached fields.

With caching enabled, AlwaysVisible can retain tint-independent coverage in R32 float, with RGBA32 float fallback. It does not quantize cached coverage to R8 or half precision. When neither full-float format is supported, it retains the direct coverage path rather than promising a cached field. Visible retains nearest target depth and a separate mask when required. Wide outlines compute the nearest seed using RG32 float coordinates. For cached Visible radii above 4 and up to 6.5 render pixels, the final pass can store the winning pixel offset in R8 UNorm. Each axis uses four bits. Zero marks pixels with no contributing rim. The compositor reconstructs the original seed center at full resolution. This path requires both packed shader passes, R8 rendering and sampling, and dimensions up to 16384 pixels per axis. Other wide Visible caches retain RG32 float seeds. Conservative bounds can also reduce the transient jump textures on the packed path while preserving the propagation halo. The compositor reads current scene depth at both seed and destination each render. For Visible radii up to 4 render pixels, the first reuse of a mask can build an R8 occupancy texture at the original resolution. It costs one byte per pixel per cached camera and group. Empty pixels skip the disk search. Positive pixels retain full-precision fractional coverage and live depth tests. New or continuously changing masks, unsupported R8 targets and EveryRender groups use the direct disk path. Losing the underlying render textures invalidates their cached results. Render Graph TextureHandles never persist across frames; persistent RTHandles are imported into each graph.

Replaced textures and captured materials share an enclosing rendering-context lifetime. A generation still used by an admitted or recorded graph is retired instead of destroyed immediately; the shared tracker keeps the admitted context history when a pass is created after that context begins. Recursive public SRP render requests are unsupported and are not a validated rendering path. Early supported Editor/player hooks install the shared tracker. If initialization first occurs too late, or context ordering becomes untrusted, new work reports Unsupported. Already used resources can remain quarantined until a genuine reload/teardown rather than being released at a guessed boundary. This conservative abnormal-path limitation is not a zero-leak guarantee. Resource formats, pass/work counters, output and memory/performance must be measured on the actual workload; this contract promises no fixed frame rate.

### Spreading a 3D rebuild across frames

For a moving group whose outline can trail the geometry, choose **Explicit Revision** and **Latency → Async**. The 3D default is **Immediate**. The capture-based sprite and UI profiles have their own defaults.

```csharp
group.Visibility = OutlineVisibility.Visible;
group.CacheMode = OutlineCacheMode.ExplicitRevision;
group.ConservativeRoi = true;
group.Latency = OutlineLatency.Async;
```

This schedules cached Visible outlines with a radius above 4 and at most 6.5 render pixels on the packed R8 path. It requires sampleable RG32 float jump buffers, the depth-mask shader passes and dimensions up to 16384 per axis. Other paths run immediately. The setting does not change resolution, radius or depth policy.

Each camera captures the mask and target depth once and runs five jumps over three rendered frames (2, 2, 1). The first two frames of a cold capture have no outline. While refreshing, the last complete outline and its matching target depth remain visible. The compositor tests current scene depth at the source and destination. An older outline can trail a fast object or briefly remain at its former location. Choose Immediate for precise drag feedback. Disable the group to clear the outline and cancel outstanding work immediately.

A completed capture is two frames old when first shown. With continuous motion and a fixed camera it can be four frames old before the next update. Changes during capture coalesce into the next snapshot. A camera or descriptor change invalidates screen-space history and can require an immediate rebuild. Multiple renders in the same frame do not advance the same pending capture twice.

The async path keeps two complete target-depth and offset buffers and one reusable RG32 jump checkpoint per active camera and group. At 1080 × 2400, R32 depth plus R8 offsets for both generations take about 24.7 MiB. The checkpoint can use up to 19.8 MiB more, depending on the largest work window. These figures exclude transient render targets. For rigid opaque meshes, a local update uses the old and new projected bounds with both jump halos. Keep mesh bounds conservative and call `Invalidate()` or increment `ExplicitRevision` after modifying vertices or coverage in place. The transform hash alone cannot identify edits to mesh data.

### Recording 3D outline work

Read `Outline3DBase.TryGetRenderDiagnostics` from `RenderPipelineManager.endCameraRendering`. The group holds the latest recorded sample, including a pending first capture. It keeps no history. In a multi-camera capture, check both identifiers before storing a sample in a fixed-size buffer.

```csharp
if (group.TryGetRenderDiagnostics(out var sample) &&
    sample.Frame == Time.frameCount && sample.CameraId.Equals(camera.GetEntityId())) {
    samples[next] = sample; // Preallocated OutlineFeature.RenderDiagnostics[] with at least one slot.
    next = (next + 1) % samples.Length;
}
```

`CaptureFrame` and `MaskGeneration` identify the capture being processed. `PendingJumpPasses` counts the remaining steps. `DisplayedGeneration` and `DisplayedCaptureFrame` identify the completed image being drawn. During a cold async capture they are zero and −1 until publication. `UpdatedRegion` is the final local patch when applicable.

`GroupRevision`, `SourceRevision` and `ExplicitRevision` describe inputs at mask capture time. The source value is a combined fingerprint. A camera or transform change can also invalidate the mask. `MaskGeneration` stays constant on reuse and is zero in EveryRender mode. Compare generations within one renderer feature and camera lifetime. `MaskPasses` counts executed mask passes, including the separate GLES depth pass. A direct field has both `FieldHit` and `FieldRebuilt` false. `SeedPixels` sums the scissored area of the executed seed and jump passes, accounting for the smaller final patch. These counters describe submitted render work and do not measure GPU time. Read `Reason` only when a formatted status is needed.

## Requirements

### Dependencies

| Package | Version | Source and purpose |
| --- | --- | --- |
| Odin Inspector 4 | — | Install a licensed copy from Unity Asset Store; provides the Inspector and `ODIN_INSPECTOR_4_1` assembly gate. |
| `com.riseon.core` | 8.0.0 | RiseOn registry; DirectionExt, Inspector and SettingsIssue. |
| `com.unity.burst` | 1.8.29 | Unity registry; EDT/blur jobs. |
| `com.unity.mathematics` | 1.3.3 | Unity registry; field mathematics. |
| `com.unity.render-pipelines.universal` | 17.3.0 | Unity registry; URP shaders and Render Graph. |
| `com.unity.ugui` | 2.0.0 | Unity registry; Graphic/Canvas. |
| `com.unity.modules.ui` | 1.0.0 | Unity registry; CanvasRenderer. |

Use Unity 6000.7. LitMotion 2.0+ and DOTween are optional `IOutline.Color` adapters shared across rendering families. Without Odin, Requirements emits an explicit diagnostic and the other package assemblies do not compile.

See [Tests](Tests/README.md), [CONTRIBUTING](https://github.com/riseongamestudio/Outline/blob/v1.1.0/CONTRIBUTING.md) and [CHANGELOG](CHANGELOG.md). Managed compilation does not establish rendered image correctness, native shader/linker inclusion, device behavior or GPU performance. The mobile cache/lifetime revision requires measured render and native acceptance; source review alone supplies neither. Viewport-pixel scissors use the projected output rectangle independently of texture sampling origins. The compositor applies sampling UV correction separately, including on an actual top-origin backbuffer.

## Change log

See [CHANGELOG](CHANGELOG.md). Outline expects project references to be updated to the current Outline package during the breaking migration.

## License

See the [MIT license](LICENSE.md).
