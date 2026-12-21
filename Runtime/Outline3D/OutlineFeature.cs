using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

using IdentityKey = UnityEngine.EntityId;

namespace RiseOn.Outline {
    // Installed at supported Editor/player startup, before a renderer can construct any feature.
    // A late lazy admission is deliberately uncertain: an unseen enclosing context cannot be guessed.
    internal static class OutlineRenderingLifetime {
        internal sealed class Lease {
            private readonly Action release;
            internal bool InFlight { get; private set; }
            private bool retired, released;
            internal Lease(Action release) { this.release = release; EnsureInstalled(); }
            internal void Use() {
                if (retired || released) throw new InvalidOperationException("An Outline rendering lease cannot be used after retirement.");
                EnsureInstalled(); InFlight = true; used.Add(this);
            }
            internal void Retire() {
                if (retired) return;
                retired = true;
                if (!InFlight) Release(); else pending.Add(this);
            }
            internal void Complete() { InFlight = false; }
            internal void Release() {
                if (released) return;
                released = true; release();
            }
        }
        private static readonly HashSet<Lease> used = new();
        private static readonly List<Lease> pending = new();
        private static bool installed, trusted;
        private static int depth;
        internal static bool IsTrusted => trusted;
        private static void EnsureInstalled(bool early = false) {
            if (installed) return;
            installed = true; trusted = early;
            RenderPipelineManager.beginContextRendering += Begin;
            RenderPipelineManager.endContextRendering += End;
        }
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void InitializeEditor() { InitializeBeforeRendering(); }
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitializePlayer() { InitializeBeforeRendering(); }
        private static void InitializeBeforeRendering() {
            // Only the first supported early entry establishes trust. A later initializer never
            // promotes a lazy zero-depth admission: it might already be inside an unseen context.
            EnsureInstalled(true);
        }
        private static void Begin(ScriptableRenderContext context, List<Camera> cameras) {
            ++depth;
        }
        private static void End(ScriptableRenderContext context, List<Camera> cameras) {
            if (depth == 0) { trusted = false; return; }
            --depth;
            if (!trusted || depth != 0) return;
            foreach (var lease in used) lease.Complete();
            used.Clear();
            foreach (var lease in pending) lease.Release();
            pending.Clear();
        }
    }

    public class OutlineFeature : ScriptableRendererFeature {
        private static IdentityKey IdentityTieBreak(Outline3DBase value) {
            return value.GetEntityId();
        }
        internal static readonly ProfilingSampler maskTiming = new("RiseOn Outline3D Mask");
        internal static readonly ProfilingSampler compositeTiming = new("RiseOn Outline3D Composite");
        internal static readonly ProfilingSampler seedTiming = new("RiseOn Outline3D Seed");
        internal static readonly ProfilingSampler jumpTiming = new("RiseOn Outline3D Jump");
        internal static readonly ProfilingSampler resolveTiming = new("RiseOn Outline3D Coverage Resolve");
        internal static event Action<Outline3DBase, RenderDiagnostics> Rendered;
        /// <summary>Completed render work for one group and camera, without allocating a status string.</summary>
        public readonly struct RenderDiagnostics {
            /// <summary>True when the composite samples the current camera depth attachment directly.</summary>
            public readonly bool UsesDepthAttachment;
            public readonly bool MaskRebuilt, FieldRebuilt, Wide, UsesSceneDepth, TargetBackbuffer, OutputFlipped, CoverageBound, Separable;
            public readonly int Width, Height, MaskPasses, SeedPasses, JumpPasses, Frame, Msaa;
            public readonly EntityId CameraId;
            public readonly uint GroupRevision;
            public readonly ulong ExplicitRevision, SourceRevision, MaskGeneration;
            public readonly float Radius;
            public readonly Rect Output, Work;
            /// <summary>None when the first jump extracts coverage from the nearest-depth texture.</summary>
            public readonly GraphicsFormat MaskFormat;
            public readonly GraphicsFormat DepthFormat, FieldFormat;
            private readonly bool tracked;
            public long SeedPixels => (long)Work.width * (long)Work.height * (SeedPasses + JumpPasses);
            public bool FieldHit => !FieldRebuilt && FieldFormat != GraphicsFormat.None && (!UsesSceneDepth || Wide || CoverageBound);
            internal RenderDiagnostics(EntityId cameraId, uint groupRevision, ulong explicitRevision, ulong sourceRevision, ulong maskGeneration,
                int maskPasses, bool fieldRebuilt, bool wide, bool usesSceneDepth, int width, int height,
                int seedPasses, int jumpPasses, float radius, Rect output, Rect work, bool targetBackbuffer, bool outputFlipped,
                bool coverageBound, bool separable, bool usesDepthAttachment, int msaa, GraphicsFormat maskFormat, GraphicsFormat depthFormat, GraphicsFormat fieldFormat) {
                UsesDepthAttachment = usesDepthAttachment; CoverageBound = coverageBound; Separable = separable; Frame = Time.frameCount; Msaa = msaa;
                MaskFormat = maskFormat; DepthFormat = depthFormat; FieldFormat = fieldFormat;
                tracked = OutlineRenderingLifetime.IsTrusted;
                TargetBackbuffer = targetBackbuffer; OutputFlipped = outputFlipped;
                CameraId = cameraId; GroupRevision = groupRevision; ExplicitRevision = explicitRevision; SourceRevision = sourceRevision;
                MaskGeneration = maskGeneration; MaskPasses = maskPasses; MaskRebuilt = maskPasses != 0;
                FieldRebuilt = fieldRebuilt; Wide = wide; UsesSceneDepth = usesSceneDepth; Width = width; Height = height;
                SeedPasses = seedPasses; JumpPasses = jumpPasses; Radius = radius; Output = output; Work = work;
            }
            public override string ToString() =>
                (MaskFormat == GraphicsFormat.None ? "Coverage from depth" : "Single-sample " + MaskFormat) + "; " + (!UsesSceneDepth ? "depth-free" : "sampled target depth " + DepthFormat + "; live scene depth") +
                (UsesDepthAttachment ? "; direct attachment" : "") + "; MSAA " + Msaa + "; render " + Width + "x" + Height + "; radius " + Radius + (Separable ? "; exact rows" : Wide ? "; JFA" : "; disk") +
                "; mask " + (MaskRebuilt ? "rebuilt" : "hit") + "; field " + (FieldRebuilt ? "rebuilt" : FieldHit ? "hit" : "direct") +
                "; seed passes " + SeedPasses + "; jump passes " + JumpPasses + "; work pixels " + (long)(Work.width * Work.height) +
                "; processed seed pixels " + SeedPixels + "; output pixels " + (long)(Output.width * Output.height) + "; field format " + FieldFormat +
                "; backbuffer " + TargetBackbuffer + "; output UV flipped " + OutputFlipped + "; lifetime " + (tracked ? "tracked" : "quarantined");
        }
        [SerializeField] protected RenderPassEvent injectionPoint = RenderPassEvent.AfterRenderingTransparents;
        [SerializeField] protected bool debugSceneView;
        [SerializeField, Tooltip("Read the live depth attachment after transparents instead of requesting a separate URP depth copy. Enable only when the current depth matches the intended occluders.")]
        private bool useDepthAttachment;
        /// <summary>Opt in to current post-transparent depth on eligible single-sample game cameras.</summary>
        public bool UseDepthAttachment { get => useDepthAttachment; set => useDepthAttachment = value; }
        [SerializeField] protected Shader maskShader;
        [SerializeField] protected Shader compositeShader;
        private Material mask;
        private Material maskFront;
        private Material maskOff;
        private Material composite;
        private Material jfa;
        private OutlinePass pass;
        private void RetirePass() {
            pass?.Dispose(); pass = null;
            // The pass owns these materials, including references captured by its old graph callbacks.
            mask = maskFront = maskOff = composite = jfa = null;
        }
        public override void Create() {
            RetirePass();
            if (maskShader == null) maskShader = Shader.Find("Hidden/RiseOn/Outline/DepthMask");
            if (compositeShader == null) compositeShader = Shader.Find("Hidden/RiseOn/Outline/DepthComposite");
            if (maskShader == null || compositeShader == null) return;
            mask = CoreUtils.CreateEngineMaterial(maskShader); mask.SetInt("_OutlineCull",(int)CullMode.Back);
            maskFront = CoreUtils.CreateEngineMaterial(maskShader); maskFront.SetInt("_OutlineCull",(int)CullMode.Front);
            maskOff = CoreUtils.CreateEngineMaterial(maskShader); maskOff.SetInt("_OutlineCull",(int)CullMode.Off);
            composite = CoreUtils.CreateEngineMaterial(compositeShader);
            var jumpShader = Shader.Find("Hidden/RiseOn/Outline/DepthJfa");
            if (jumpShader != null) jfa = CoreUtils.CreateEngineMaterial(jumpShader);
            pass = new OutlinePass(new[] {maskOff,maskFront,mask}, composite, jfa);
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData) {
            pass?.Prune();
            var camera = renderingData.cameraData.camera;
            if (camera.cameraType is not CameraType.Game && !(debugSceneView && camera.cameraType is CameraType.SceneView)) return;
            if (renderingData.cameraData.renderType is CameraRenderType.Overlay) {
                foreach (var group in Outline3DRegistry.Groups) if (group != null && group.Camera == camera) group.Report(OutlineStatus.Unsupported,"Outline3D binds to base cameras; overlay cameras do not composite again.");
                return;
            }
            if (renderer is not UniversalRenderer) { Report(camera, "Outline3D requires Universal Renderer; Renderer2D supports Sticker/UI only."); return; }
            if (camera.stereoEnabled || camera.allowDynamicResolution || renderingData.cameraData.antialiasing is AntialiasingMode.TemporalAntiAliasing) {
                Report(camera, "XR, dynamic resolution and TAA have no validated 3D path."); return;
            }
            if (pass == null || mask == null || composite == null) { Report(camera, "Missing Outline3D shaders."); return; }
            if (!mask.shader.isSupported || !composite.shader.isSupported) { Report(camera,"Outline3D shaders are unsupported on this graphics API."); return; }
            if (mask.passCount < 2 || composite.passCount < 4) { Report(camera, "Outline3D shaders are missing the depth-free coverage passes."); return; }
            if (!OutlineRenderingLifetime.IsTrusted) { Report(camera, "Outline3D could not observe its enclosing rendering lifetime. Reload the application/domain to establish early tracking."); return; }
            var any = false; var needsDepth = false;
            foreach (var group in Outline3DRegistry.Groups) if (group != null && group.Accepts(camera) && group.HasInput) {
                if (group.Width <= 0 || group.Alpha <= 0) {
                    group.Report(OutlineStatus.NotVisible, "Width or alpha is zero.");
                    continue;
                }
                any = true; needsDepth |= group.Visibility is OutlineVisibility.Visible;
            }
            if (!any) return;
            if (camera.rect != new Rect(0,0,1,1)) { Report(camera,"Partial camera viewports have no validated depth/target mapping in v1."); return; }
            // At this injection point the live attachment includes transparent depth writers.
            // A single-sample intermediate is readable without resolving or copying the full frame.
            var direct = needsDepth && useDepthAttachment && injectionPoint == RenderPassEvent.AfterRenderingTransparents &&
                renderingData.cameraData.cameraType == CameraType.Game && renderingData.cameraData.resolveFinalTarget &&
                !renderingData.cameraData.requiresDepthTexture && renderingData.cameraData.cameraTargetDescriptor.msaaSamples == 1 &&
                SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.Depth);
            pass.requiresIntermediateTexture = direct;
            pass.ConfigureInput(needsDepth && !direct ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
            pass.renderPassEvent = injectionPoint;
            pass.Admit();
            renderer.EnqueuePass(pass);
        }
        private static void Report(Camera camera, string reason) {
            foreach (var group in Outline3DRegistry.Groups) if (group != null && group.Accepts(camera)) group.Report(OutlineStatus.Unsupported, reason);
        }
        protected override void Dispose(bool disposing) { RetirePass(); }

        private static void NotifyRendered(Outline3DBase owner, RenderDiagnostics stats) => Rendered?.Invoke(owner, stats);

        private sealed class OutlinePass : ScriptableRenderPass {
            private readonly struct Layout : IEquatable<Layout> {
                internal readonly int width, height, msaa;
                internal readonly GraphicsFormat mask, depth, attachment, field, target;
                internal Layout(int width, int height, int msaa, GraphicsFormat mask, GraphicsFormat depth, GraphicsFormat attachment, GraphicsFormat field, GraphicsFormat target) {
                    this.width = width; this.height = height; this.msaa = msaa; this.mask = mask; this.depth = depth; this.attachment = attachment; this.field = field; this.target = target;
                }
                public bool Equals(Layout other) => width == other.width && height == other.height && msaa == other.msaa && mask == other.mask && depth == other.depth && attachment == other.attachment && field == other.field && target == other.target;
            }
            private sealed class MaskKey {
                private readonly Matrix4x4 viewProjection;
                internal readonly uint groupRevision;
                internal readonly ulong sourceRevision, explicitRevision;
                private readonly OutlineCacheMode mode;
                private readonly List<Outline3DElement> elements;
                internal MaskKey(Matrix4x4 viewProjection, Outline3DBase owner, ulong sourceRevision, List<Outline3DElement> elements) {
                    this.viewProjection = viewProjection; groupRevision = owner.Revision; this.sourceRevision = sourceRevision; explicitRevision = owner.ExplicitRevision; mode = owner.CacheMode; this.elements = elements;
                }
                internal bool Matches(Matrix4x4 projection, Outline3DBase owner, ulong revision, List<Outline3DElement> current) {
                    if (!viewProjection.Equals(projection) || groupRevision != owner.Revision || sourceRevision != revision || explicitRevision != owner.ExplicitRevision || mode != owner.CacheMode || elements.Count != current.Count) return false;
                    for (var i = 0; i < elements.Count; ++i) {
                        var a = elements[i]; var b = current[i];
                        if (a.Mesh != b.Mesh || a.SubmeshIndex != b.SubmeshIndex || !a.Matrix.Equals(b.Matrix) || a.AlphaTexture != b.AlphaTexture || !a.Cutoff.Equals(b.Cutoff) || !a.Alpha.Equals(b.Alpha) || a.Cull != b.Cull || a.Layer != b.Layer || !a.TextureTransform.Equals(b.TextureTransform)) return false;
                    }
                    return true;
                }
            }
            private readonly struct FieldKey : IEquatable<FieldKey> {
                private readonly ulong generation;
                private readonly Layout layout;
                private readonly float radius;
                private readonly bool wide, always;
                private readonly Rect output, work;
                internal FieldKey(ulong generation, Layout layout, float radius, bool wide, bool always, Rect output, Rect work) {
                    this.generation = generation; this.layout = layout; this.radius = radius; this.wide = wide; this.always = always; this.output = output; this.work = work;
                }
                public bool Equals(FieldKey other) => generation == other.generation && layout.Equals(other.layout) && radius.Equals(other.radius) && wide == other.wide && always == other.always && output.Equals(other.output) && work.Equals(other.work);
            }
            private sealed class Storage {
                internal readonly Layout layout;
                internal RTHandle mask, depth, field;
                internal MaskKey maskKey;
                internal FieldKey fieldKey;
                internal ulong generation;
                internal bool maskValid, fieldValid;
                // A lost/recreated native texture has no cached contents even if its C# handle survived.
                internal bool IsCreated => (layout.mask == GraphicsFormat.None || Created(mask)) && (layout.depth == GraphicsFormat.None || Created(depth)) && (layout.field == GraphicsFormat.None || field == null && !fieldValid || Created(field));
                private static bool Created(RTHandle handle) => handle != null && handle.rt != null && handle.rt.IsCreated();
                internal readonly OutlineRenderingLifetime.Lease lifetime;
                internal Storage(Layout layout, bool coverage, bool deferField = false) {
                    this.layout = layout; lifetime = new OutlineRenderingLifetime.Lease(Release);
                    if (layout.mask != GraphicsFormat.None) mask = Allocate(layout, layout.mask, "Outline3D cached mask");
                    if (layout.depth != GraphicsFormat.None) depth = Allocate(layout, layout.depth, "Outline3D cached depth");
                    if (layout.field != GraphicsFormat.None && !deferField) AllocateField(coverage);
                }
                internal void AllocateField(bool coverage) {
                    if (field == null) field = Allocate(layout, layout.field, coverage ? "Outline3D cached coverage" : "Outline3D cached seeds");
                }
                private static RTHandle Allocate(Layout layout, GraphicsFormat format, string name) => RTHandles.Alloc(new RenderTextureDescriptor(layout.width, layout.height) { graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1 }, filterMode: FilterMode.Point, wrapMode: TextureWrapMode.Clamp, name: name);
                internal void Release() { mask?.Release(); depth?.Release(); field?.Release(); mask = null; depth = null; field = null; maskValid = fieldValid = false; }
            }
            private sealed class Cache {
                internal Outline3DBase owner;
                internal Storage storage;
                internal Action released;
                internal void Detach() { if (!ReferenceEquals(owner, null)) owner.Released -= released; owner = null; released = null; }
            }
            private readonly Dictionary<(Camera, Outline3DBase), Cache> caches = new();
            private ulong generation;
            private bool disposed;
            private readonly OutlineRenderingLifetime.Lease materials;
            private static void Use(Storage storage) { storage.lifetime.Use(); }
            private static void Retire(Storage storage) { storage?.lifetime.Retire(); }
            internal void Dispose() {
                if (disposed) return;
                disposed = true;
                foreach (var cache in caches.Values) { cache.Detach(); Retire(cache.storage); }
                caches.Clear(); materials.Retire();
            }
            private void ReleaseOwner((Camera, Outline3DBase) key, Cache cache) {
                caches.Remove(key); cache.Detach(); Retire(cache.storage);
            }
            internal void Prune() {
                if (caches.Count == 0) return;
                using var lease = UnityEngine.Pool.ListPool<(Camera, Outline3DBase)>.Get(out var expired);
                foreach (var pair in caches) if (pair.Key.Item1 == null || pair.Key.Item2 == null || !pair.Key.Item2.isActiveAndEnabled || pair.Key.Item2.CacheMode is OutlineCacheMode.EveryRender || pair.Key.Item2.Camera != null && pair.Key.Item2.Camera != pair.Key.Item1) expired.Add(pair.Key);
                foreach (var key in expired) ReleaseOwner(key, caches[key]);
            }
            private readonly Material[] masks;
            private readonly Material composite;
            private readonly Material jfa;
            private static readonly int seedWindowId = Shader.PropertyToID("_OutlineSeedWindow");
            private static readonly int seedSourceId = Shader.PropertyToID("_OutlineSeedSource");
            private static readonly int seedsId = Shader.PropertyToID("_OutlineSeeds");
            private static readonly int seedSizeId = Shader.PropertyToID("_OutlineSeedSize");
            private static readonly int seedWorkId = Shader.PropertyToID("_OutlineSeedWork");
            private static readonly int mvpId = Shader.PropertyToID("_OutlineMVP");
            private static readonly int packedId = Shader.PropertyToID("_OutlineDepthPacked");
            private static readonly int boundId = Shader.PropertyToID("_OutlineCoverageBound");
            private static readonly int flipId = Shader.PropertyToID("_OutlineUvFlip");
            private static readonly int radiusId = Shader.PropertyToID("_OutlineRadius");
            private static readonly int jumpId = Shader.PropertyToID("_OutlineJump");
            private static readonly int maskId = Shader.PropertyToID("_OutlineMask");
            private static readonly int coverageId = Shader.PropertyToID("_OutlineCoverage");
            private static readonly int targetDepthId = Shader.PropertyToID("_OutlineTargetDepth");
            private static readonly int sceneDepthId = Shader.PropertyToID("_OutlineSceneDepth");
            private static readonly int sizeId = Shader.PropertyToID("_OutlineSize");
            private static readonly int styleId = Shader.PropertyToID("_OutlineStyle");
            private static readonly int colorId = Shader.PropertyToID("_OutlineColor");
            private static readonly int textureId = Shader.PropertyToID("_OutlineAlphaTex");
            private static readonly int clipId = Shader.PropertyToID("_OutlineClip");
            private static readonly int stId = Shader.PropertyToID("_OutlineAlphaST");
            private sealed class Record {
                internal Outline3DBase owner;
                internal Storage storage;
                internal MaskKey maskKey;
                internal FieldKey fieldKey;
                internal ulong generation;
                internal EntityId cameraId;
                internal int maskPasses;
                internal bool directDepth, fieldExecuted, wide, separable, always, backbuffer, outputFlipped, coverageBound;
                internal int width, height, msaa, seedPasses, jumpPasses;
                internal float radius;
                internal Rect output, work, seedWindow;
                internal GraphicsFormat maskFormat, depthFormat, fieldFormat;
                internal void MaskComplete() {
                    if (storage == null) return;
                    storage.maskKey = maskKey; storage.generation = generation; storage.maskValid = true;
                }
                internal void FieldComplete() {
                    fieldExecuted = true;
                    if (storage == null) return;
                    storage.fieldKey = fieldKey; storage.fieldValid = true;
                }
                internal void Complete() {
                    if (owner == null || !owner.isActiveAndEnabled) return;
                    var stats = new RenderDiagnostics(cameraId, maskKey.groupRevision, maskKey.explicitRevision, maskKey.sourceRevision, generation,
                        maskPasses, fieldExecuted, wide, !always, width, height, seedPasses, jumpPasses,
                        radius, output, work, backbuffer, outputFlipped, coverageBound, separable, directDepth, msaa, maskFormat, depthFormat, fieldFormat);
                    owner.ReportReady(stats);
                    NotifyRendered(owner, stats);
                }
            }
            private sealed class MaskData { internal List<Outline3DElement> elements; internal Material[] materials; internal bool packedDepth, always, depthOnly, complete; internal Matrix4x4 viewProjection; internal Record record; }
            private sealed class SeedData { internal TextureHandle source; internal Material material; internal Vector4 size; internal int step, pass; internal Rect work; internal Record record; internal bool final; }
            private sealed class CompositeData {
                internal TextureHandle mask, targetDepth, sceneDepth, seeds, coverage, destination;
                internal Material material; internal Vector4 size, style; internal Color color; internal Rect roi; internal bool packedDepth; internal int shaderPass; internal Record record;
            }
            internal OutlinePass(Material[] masks, Material composite, Material jfa) {
                this.masks = masks; this.composite = composite; this.jfa = jfa;
                materials = new OutlineRenderingLifetime.Lease(() => {
                    foreach (var material in masks) CoreUtils.Destroy(material);
                    CoreUtils.Destroy(composite); CoreUtils.Destroy(jfa);
                });
            }
            internal void Admit() { materials.Use(); }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData) {
                if (disposed || !OutlineRenderingLifetime.IsTrusted) return;
                // The lease is used before any callback captures the material set, and survives pass replacement.
                materials.Use();
                Prune();
                var resources = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                var camera = cameraData.camera;
                var format = Supports(GraphicsFormat.R8_UNorm) ? GraphicsFormat.R8_UNorm : Supports(GraphicsFormat.R8G8B8A8_UNorm) ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.None;
                if (format is GraphicsFormat.None) { Report(camera, "No renderable, point-sampleable mask format."); return; }
                var descriptor = cameraData.cameraTargetDescriptor;
                var width = descriptor.width; var height = descriptor.height;
                if (width <= 0 || height <= 0) return;
                var viewProjection = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), true) * cameraData.GetViewMatrix();
                using var groupLease = UnityEngine.Pool.ListPool<Outline3DBase>.Get(out var groups);
                groups.AddRange(Outline3DRegistry.Groups);
                groups.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : IdentityTieBreak(a).CompareTo(IdentityTieBreak(b)));
                foreach (var group in groups) {
                    if (group == null || !group.Accepts(camera)) continue;
                    using var elementLease = UnityEngine.Pool.ListPool<Outline3DElement>.Get(out var snapshot);
                    var elements = group.Snapshot(camera, out var bounds, out var revision, snapshot);
                    if (group.Status is OutlineStatus.Unsupported or OutlineStatus.NoTargets) continue;
                    if (elements.Count == 0) { group.Report(OutlineStatus.NotVisible, "No active mesh/submesh instances."); continue; }
                    if (group.Width <= 0 || group.Alpha <= 0) { group.Report(OutlineStatus.NotVisible, "Width or alpha is zero."); continue; }
                    var outputHeight = Mathf.Max(1, camera.pixelHeight);
                    var radius = group.Width * height / outputHeight;
                    if (group.WidthUnit is OutlineWidthUnit.ReferenceHeight) radius *= outputHeight / group.ReferenceHeight;
                    if (!float.IsFinite(radius)) { group.Report(OutlineStatus.Unsupported, "Width must be finite."); continue; }
                    var always = group.Visibility is OutlineVisibility.AlwaysVisible;
                    var direct = !always && requiresIntermediateTexture;
                    var sceneDepth = always ? default : direct ? resources.activeDepthTexture : resources.cameraDepthTexture;
                    var depthFormat = GraphicsFormat.None; var sampledDepthFormat = GraphicsFormat.None;
                    if (!always) {
                        if (direct && resources.isActiveTargetBackBuffer) { group.Report(OutlineStatus.Unsupported, "Camera depth attachment is not sampleable."); continue; }
                        if (!sceneDepth.IsValid()) { group.Report(OutlineStatus.Unsupported, "No resolved cameraDepthTexture at this injection point. Use AfterRenderingTransparents, or AfterOpaques depth copy."); continue; }
                        depthFormat = DepthSupported(GraphicsFormat.D32_SFloat) ? GraphicsFormat.D32_SFloat : DepthSupported(GraphicsFormat.D32_SFloat_S8_UInt) ? GraphicsFormat.D32_SFloat_S8_UInt : DepthSupported(GraphicsFormat.D24_UNorm_S8_UInt) ? GraphicsFormat.D24_UNorm_S8_UInt : GraphicsFormat.None;
                        sampledDepthFormat = Supports(GraphicsFormat.R32_SFloat) ? GraphicsFormat.R32_SFloat : Supports(GraphicsFormat.R8G8B8A8_UNorm) ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.None;
                        if (depthFormat is GraphicsFormat.None || sampledDepthFormat is GraphicsFormat.None) { group.Report(OutlineStatus.Unsupported, "No renderable, sampleable target-depth format."); continue; }
                    }
                    var packedDepth = sampledDepthFormat is not GraphicsFormat.R32_SFloat;
                    var seedFormat = Supports(GraphicsFormat.R32G32_SFloat) ? GraphicsFormat.R32G32_SFloat : GraphicsFormat.None;
                    var wide = radius > 4 && jfa != null && jfa.shader.isSupported && seedFormat is not GraphicsFormat.None;
                    if (!wide && radius > 32) { group.Report(OutlineStatus.Unsupported, "Wide outlines require renderable/sampleable RG32 float seeds; disk fallback is limited to 32 render pixels."); continue; }
                    // Retain full float precision. Unsupported devices keep the direct depth-free reference path.
                    var coverageFormat = Supports(GraphicsFormat.R32_SFloat) ? GraphicsFormat.R32_SFloat : Supports(GraphicsFormat.R32G32B32A32_SFloat) ? GraphicsFormat.R32G32B32A32_SFloat : GraphicsFormat.None;
                    var cached = group.CacheMode is not OutlineCacheMode.EveryRender;
                    // A narrow Visible field is only an exact depth-free upper bound. Scene
                    // depth is never cached: it is still tested live for every accepted seed.
                    // An occupancy-only bound needs one byte, not a full float (or
                    // a 16-byte RGBA fallback) for every camera pixel and group.
                    var coverageBound = cached && !always && !wide && radius <= 4 && composite.passCount >= 5 && Supports(GraphicsFormat.R8_UNorm);
                    // Keep the final seed displacement only. Beyond +/-7 the rim is empty
                    // even at radius 6.5. Intermediates retain full precision for tie breaks.
                    var packedOffsets = cached && !always && wide && radius <= 6.5f && format == GraphicsFormat.R8_UNorm &&
                        width <= 16384 && height <= 16384 && jfa.passCount >= 6 && composite.passCount >= 7;
                    var fieldFormat = coverageBound || packedOffsets ? GraphicsFormat.R8_UNorm :
                        !cached ? GraphicsFormat.None : always ? coverageFormat : wide ? seedFormat : GraphicsFormat.None;
                    // Beyond six texels every candidate has zero coverage for radius <= 6.5.
                    // Live-depth groups still need seed coordinates for occlusion tests.
                    var separable = always && wide && radius <= 6.5f && jfa.passCount >= 4 && coverageFormat != GraphicsFormat.None;
                    var output = group.ConservativeRoi ? OutlineRoi.Conservative(camera, bounds, width, height, radius) : new Rect(0, 0, width, height);
                    if (output.width <= 0 || output.height <= 0) { group.Report(OutlineStatus.NotVisible, "The conservative output region is empty."); continue; }
                    var work = OutlineRoi.Expand(output, separable ? 6 : wide ? OutlineRoi.JumpHalo(radius, width, height) : Mathf.CeilToInt(radius + .5f), width, height);
                    // The nearest-depth pass reserves red = 1 for empty texels, in both
                    // R32 and packed RGBA8. Its first jump needs no separate mask draw.
                    var depthMask = packedOffsets && jfa.passCount >= 7;
                    if (!always && !depthMask && SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES3 && SystemInfo.supportedRenderTargetCount < 2) {
                        group.Report(OutlineStatus.Unsupported, "This Visible path requires two simultaneous color targets for coverage and nearest depth.");
                        continue;
                    }
                    var maskFormat = depthMask ? GraphicsFormat.None : format;
                    var layout = new Layout(width, height, descriptor.msaaSamples, maskFormat, sampledDepthFormat, depthFormat, fieldFormat, descriptor.graphicsFormat);
                    var record = new Record { directDepth = direct, owner = group, cameraId = camera.GetEntityId(), wide = wide, separable = separable, always = always, coverageBound = coverageBound, backbuffer = resources.isActiveTargetBackBuffer, width = width, height = height, msaa = descriptor.msaaSamples, radius = radius, output = output, work = work, maskFormat = maskFormat, depthFormat = sampledDepthFormat, fieldFormat = fieldFormat };
                    var redraw = true; var rebuild = fieldFormat != GraphicsFormat.None;
                    if (cached) {
                        var key = (camera, group);
                        if (!caches.TryGetValue(key, out var cache)) {
                            cache = new Cache { owner = group }; var owned = cache;
                            cache.released = () => ReleaseOwner(key, owned); group.Released += cache.released; caches.Add(key, cache);
                        }
                        var storage = cache.storage;
                        if (storage == null || !storage.layout.Equals(layout) || !storage.IsCreated) { Retire(storage); storage = cache.storage = new Storage(layout, always || coverageBound, coverageBound); }
                        redraw = !storage.maskValid || !storage.maskKey.Matches(viewProjection, group, revision, elements);
                        record.generation = redraw ? ++generation : storage.generation;
                        record.fieldKey = new FieldKey(record.generation, layout, radius, wide, always, output, work);
                        rebuild = fieldFormat != GraphicsFormat.None && (!coverageBound || !redraw) && (!storage.fieldValid || !storage.fieldKey.Equals(record.fieldKey));
                        // A graph may still read this generation in another render of the same context.
                        if (storage.lifetime.InFlight && (redraw || rebuild)) {
                            Retire(storage); storage = cache.storage = new Storage(layout, always || coverageBound, coverageBound);
                            redraw = true; rebuild = fieldFormat != GraphicsFormat.None && !coverageBound; record.generation = ++generation;
                            record.fieldKey = new FieldKey(record.generation, layout, radius, wide, always, output, work);
                        }
                        if (redraw) { storage.maskValid = false; storage.fieldValid = false; }
                        if (rebuild) storage.fieldValid = false;
                        record.storage = storage; Use(storage);
                    }
                    // Graph execution may outlive this recording and its pooled input.
                    // Only a submitted mask needs its own immutable element list.
                    if (redraw) {
                        elements = new List<Outline3DElement>(snapshot);
                        record.maskKey = new MaskKey(viewProjection, group, revision, elements);
                    } else record.maskKey = record.storage.maskKey;
                    // Avoid an additional disk resolve for continuously moving groups.
                    // Only a silhouette actually reused from a prior render earns the bound.
                    record.coverageBound = coverageBound && !redraw;
                    if (record.coverageBound || packedOffsets) record.storage.AllocateField(record.coverageBound);
                    var targetMask = depthMask ? default : cached ? graph.ImportTexture(record.storage.mask) : graph.CreateTexture(Description(width, height, format, "Outline3D mask"));
                    var targetDepth = always ? default : cached ? graph.ImportTexture(record.storage.depth) : graph.CreateTexture(Description(width, height, sampledDepthFormat, "Outline3D sampleable target depth"));
                    var field = fieldFormat == GraphicsFormat.None || record.storage.field == null ? default : graph.ImportTexture(record.storage.field);
                    // GLES uses separate draws when both coverage and depth targets are needed.
                    var split = !always && !depthMask && SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3;
                    for (var index = 0; redraw && index < (split ? 2 : 1); ++index) {
                        var coverageOnly = always || (split && index == 0);
                        var depthOnly = depthMask || split && index == 1;
                        using var builder = graph.AddRasterRenderPass<MaskData>(coverageOnly ? "Outline3D Coverage Mask" : "Outline3D Depth Mask", out var data, maskTiming);
                        data.elements = elements; data.materials = masks; data.packedDepth = packedDepth; data.always = coverageOnly; data.depthOnly = depthOnly; data.complete = !split || depthOnly; data.viewProjection = viewProjection; data.record = record;
                        // Every mask attachment is cleared before drawing any geometry.
                        // Previous contents need not be loaded, including on a cache miss.
                        builder.SetRenderAttachment(depthOnly ? targetDepth : targetMask, 0, AccessFlags.WriteAll);
                        if (!coverageOnly) {
                            if (!depthOnly) builder.SetRenderAttachment(targetDepth, 1, AccessFlags.WriteAll);
                            builder.SetRenderAttachmentDepth(graph.CreateTexture(new TextureDesc(width, height) { format = depthFormat, msaaSamples = MSAASamples.None, clearBuffer = true, filterMode = FilterMode.Point, name = "Outline3D target depth" }), AccessFlags.WriteAll);
                        }
                        builder.AllowPassCulling(false);
                        builder.SetRenderFunc(static (MaskData draw, RasterGraphContext context) => {
                            var clear = draw.record.maskFormat == GraphicsFormat.None ? Color.white : Color.clear;
                            context.cmd.ClearRenderTarget(draw.always ? RTClearFlags.Color : RTClearFlags.All, clear, 1, 0);
                            var properties = context.renderGraphPool.GetTempMaterialPropertyBlock();
                            foreach (var element in draw.elements) {
                                if (element.Mesh == null) continue;
                                properties.Clear(); properties.SetMatrix(mvpId, draw.viewProjection * element.Matrix);
                                properties.SetTexture(textureId, element.AlphaTexture != null ? element.AlphaTexture : Texture2D.whiteTexture);
                                properties.SetVector(clipId, new Vector4(element.AlphaTexture != null ? 1 : 0, element.Cutoff, element.Alpha, draw.packedDepth ? 1 : 0)); properties.SetVector(stId, element.TextureTransform);
                                context.cmd.DrawMesh(element.Mesh, element.Matrix, draw.materials[Mathf.Clamp((int)element.Cull, 0, 2)], element.SubmeshIndex, draw.always ? 1 : draw.depthOnly ? 2 : 0, properties);
                            }
                            ++draw.record.maskPasses;
                            if (draw.complete) draw.record.MaskComplete();
                        });
                    }
                    var seeds = default(TextureHandle);
                    if (separable) {
                        if (!field.IsValid()) {
                            field = graph.CreateTexture(Description(width, height, coverageFormat, "Outline3D transient coverage"));
                            rebuild = true;
                        }
                        if (rebuild) {
                            var rows = graph.CreateTexture(Description(width, height, format, "Outline3D row distances"));
                            RecordDistance(graph, targetMask, rows, record, false);
                            RecordDistance(graph, rows, field, record, true);
                        }
                    } else if (wide) {
                        if (!always && cached && !rebuild) seeds = field;
                        else if (!always || !field.IsValid() || rebuild) {
                            record.seedWindow = packedOffsets ? SeedWindow(work, width, height) : new Rect(0, 0, width, height);
                            var seedDesc = Description((int)record.seedWindow.width, (int)record.seedWindow.height, seedFormat, "Outline3D seeds");
                            var firstJump = OutlineRoi.FirstJump(radius, width, height);
                            seeds = graph.CreateTexture(seedDesc);
                            var fusedFirst = !always && jfa.passCount >= 5;
                            RecordSeed(graph, depthMask ? targetDepth : targetMask, seeds, record, fusedFirst ? firstJump : 0,
                                depthMask ? 6 : fusedFirst ? 4 : 0, false);
                            for (var jump = fusedFirst ? firstJump >> 1 : firstJump; jump > 0; jump >>= 1) {
                                var destination = graph.CreateTexture(seedDesc); RecordSeed(graph, seeds, destination, record, jump, 1, false); seeds = destination;
                            }
                            var refined = !always && field.IsValid() ? field : graph.CreateTexture(seedDesc);
                            RecordSeed(graph, seeds, refined, record, 1, packedOffsets ? 5 : 1, !always && field.IsValid()); seeds = refined;
                        }
                    }
                    if ((always && !separable || record.coverageBound) && field.IsValid() && rebuild) RecordComposite(graph, targetMask, default, default, seeds, default, field, record, Color.white, packedDepth, record.coverageBound ? 4 : 1, "Outline3D Coverage Resolve", resolveTiming);
                    if (always) {
                        if (field.IsValid()) RecordComposite(graph, default, default, default, default, field, resources.activeColorTexture, record, group.Color, false, 2, "Outline3D Cached Coverage Composite", compositeTiming);
                        else RecordComposite(graph, targetMask, default, default, seeds, default, resources.activeColorTexture, record, group.Color, false, 3, "Outline3D Direct Coverage Composite", compositeTiming);
                    } else {
                        // The dedicated wide shader reads coverage from the seed itself.
                        // Do not import a redundant mask dependency into the composite.
                        var useSeeds = wide && composite.passCount >= 6;
                        RecordComposite(graph, useSeeds ? default : targetMask, targetDepth, sceneDepth, seeds,
                            record.coverageBound ? field : default, resources.activeColorTexture, record, group.Color, packedDepth,
                            packedOffsets ? 6 : useSeeds ? 5 : 0, wide ? "Outline3D JFA Depth Composite" : "Outline3D Disk Depth Composite", compositeTiming);
                    }
                }
            }
            // Bucket transient sizes so moving bounds do not create a new pool entry
            // per pixel. Symmetric Y trimming preserves both scissor and shader origins.
            private static Rect SeedWindow(Rect work, int width, int height) {
                // At most four sizes per axis per camera resolution.
                var bucket = Mathf.CeilToInt(width / 4f);
                var w = Mathf.Min(width, Mathf.CeilToInt(work.width / bucket) * bucket);
                var x = Mathf.Min(work.xMin, width - w);
                var trim = Mathf.CeilToInt(height / 8f);
                var y = Mathf.FloorToInt(Mathf.Min(work.yMin, height - work.yMax) / trim) * trim;
                return new Rect(x, y, w, height - 2 * y);
            }
            private static TextureDesc Description(int width, int height, GraphicsFormat format, string name) => new(width, height) { colorFormat = format, depthBufferBits = DepthBits.None, msaaSamples = MSAASamples.None, filterMode = FilterMode.Point, name = name };
            private void RecordDistance(RenderGraph graph, TextureHandle source, TextureHandle destination, Record record, bool vertical) {
                using var builder = graph.AddRasterRenderPass<SeedData>(vertical ? "Outline3D Column Coverage" : "Outline3D Row Distances", out var data, resolveTiming);
                data.source = source; data.material = jfa; data.record = record; data.final = vertical;
                data.size = new Vector4(record.width, record.height, 1f / record.width, 1f / record.height);
                data.work = vertical ? record.output : record.work;
                builder.UseTexture(source, AccessFlags.Read); builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll); builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (SeedData draw, RasterGraphContext context) => {
                    // The six-row halo covers every column read. Clear the final field outside
                    // the ROI as well, so changes in projection cannot expose old coverage.
                    context.cmd.ClearRenderTarget(RTClearFlags.Color, draw.final ? Color.clear : Color.white, 1, 0);
                    var properties = context.renderGraphPool.GetTempMaterialPropertyBlock();
                    properties.SetVector(seedSizeId, draw.size); properties.SetFloat(radiusId, draw.record.radius);
                    properties.SetTexture(seedSourceId, (Texture)draw.source);
                    context.cmd.EnableScissorRect(draw.work);
                    context.cmd.DrawProcedural(Matrix4x4.identity, draw.material, draw.final ? 3 : 2, MeshTopology.Triangles, 3, 1, properties);
                    context.cmd.DisableScissorRect();
                    if (draw.final) draw.record.FieldComplete();
                });
            }
            private void RecordSeed(RenderGraph graph, TextureHandle source, TextureHandle destination, Record record, int jump, int shaderPass, bool final) {
                using var builder = graph.AddRasterRenderPass<SeedData>(shaderPass == 0 ? "Outline3D Seed" : "Outline3D Jump", out var data, shaderPass == 0 ? seedTiming : jumpTiming);
                data.source = source; data.material = jfa; data.size = new Vector4(record.width, record.height, 1f / record.width, 1f / record.height); data.step = jump; data.pass = shaderPass; data.work = record.work; data.record = record; data.final = final;
                builder.UseTexture(source, AccessFlags.Read); builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll); builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (SeedData draw, RasterGraphContext context) => {
                    // Every sampled texel outside the written work region is an explicit invalid seed.
                    context.cmd.ClearRenderTarget(RTClearFlags.Color, draw.pass == 5 ? Color.clear : new Color(-1, -1, 0, 0), 1, 0);
                    var properties = context.renderGraphPool.GetTempMaterialPropertyBlock(); properties.SetVector(seedSizeId, draw.size); properties.SetFloat(jumpId, draw.step);
                    var window = draw.record.seedWindow;
                    properties.SetVector(seedWindowId, new Vector4(window.x, window.y, window.width, window.height));
                    properties.SetVector(seedWorkId, new Vector4(draw.work.xMin, draw.work.yMin, draw.work.xMax, draw.work.yMax));
                    // Resolve the private graph texture only while this raster callback owns its read dependency.
                    properties.SetTexture(seedSourceId, (Texture)draw.source);
                    var scissor = draw.work;
                    if (!draw.final) scissor.position -= window.position;
                    context.cmd.EnableScissorRect(scissor); context.cmd.DrawProcedural(Matrix4x4.identity, draw.material, draw.pass, MeshTopology.Triangles, 3, 1, properties); context.cmd.DisableScissorRect();
                    if (draw.pass == 0) ++draw.record.seedPasses; else ++draw.record.jumpPasses;
                    if (draw.final) draw.record.FieldComplete();
                });
            }
            private void RecordComposite(RenderGraph graph, TextureHandle mask, TextureHandle targetDepth, TextureHandle sceneDepth, TextureHandle seeds, TextureHandle coverage, TextureHandle destination, Record record, Color color, bool packedDepth, int shaderPass, string name, ProfilingSampler timing) {
                using var builder = graph.AddRasterRenderPass<CompositeData>(name, out var data, timing);
                data.mask = mask; data.targetDepth = targetDepth; data.sceneDepth = sceneDepth; data.seeds = seeds; data.coverage = coverage; data.destination = destination; data.material = composite; data.color = color; data.packedDepth = packedDepth; data.shaderPass = shaderPass; data.record = record;
                data.size = new Vector4(record.width, record.height, 1f / record.width, 1f / record.height); data.style = new Vector4(record.radius, record.owner.DepthBias, record.always ? 1 : 0, record.wide ? 1 : 0); data.roi = record.output;
                if (mask.IsValid()) builder.UseTexture(mask, AccessFlags.Read);
                if (targetDepth.IsValid()) builder.UseTexture(targetDepth, AccessFlags.Read);
                if (sceneDepth.IsValid()) builder.UseTexture(sceneDepth, AccessFlags.Read);
                if (seeds.IsValid()) builder.UseTexture(seeds, AccessFlags.Read);
                if (coverage.IsValid()) builder.UseTexture(coverage, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, shaderPass == 1 || shaderPass == 4 ? AccessFlags.WriteAll : AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (CompositeData draw, RasterGraphContext context) => {
                    if (draw.shaderPass == 1 || draw.shaderPass == 4) context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1, 0);
                    var properties = context.renderGraphPool.GetTempMaterialPropertyBlock(); properties.SetVector(sizeId, draw.size); properties.SetVector(styleId, draw.style); properties.SetColor(colorId, draw.color); properties.SetFloat(packedId, draw.packedDepth ? 1 : 0);
                    properties.SetFloat(boundId, draw.shaderPass == 0 && draw.coverage.IsValid() ? 1 : 0);
                    // Bind the declared graph read locally to avoid a global-state barrier per group.
                    if (draw.sceneDepth.IsValid()) properties.SetTexture(sceneDepthId, (Texture)draw.sceneDepth);
                    if (draw.mask.IsValid()) properties.SetTexture(maskId, (Texture)draw.mask);
                    if (draw.targetDepth.IsValid()) properties.SetTexture(targetDepthId, (Texture)draw.targetDepth);
                    if (draw.seeds.IsValid()) properties.SetTexture(seedsId, (Texture)draw.seeds);
                    if (draw.coverage.IsValid()) properties.SetTexture(coverageId, (Texture)draw.coverage);
                    // A depth-free camera may render directly to the backbuffer. Compare public graph origins,
                    // rather than assuming all outputs have the offscreen mask's orientation.
                    var source = draw.coverage.IsValid() ? draw.coverage : draw.mask.IsValid() ? draw.mask : draw.seeds;
                    var flip = context.GetTextureUVOrigin(source) != context.GetTextureUVOrigin(draw.destination);
                    properties.SetFloat(flipId, flip ? 1 : 0);
                    if (draw.shaderPass != 1 && draw.shaderPass != 4) draw.record.outputFlipped = flip;
                    // Viewport-pixel scissors do not change with texture sampling origins.
                    context.cmd.EnableScissorRect(draw.roi); context.cmd.DrawProcedural(Matrix4x4.identity, draw.material, draw.shaderPass, MeshTopology.Triangles, 3, 1, properties); context.cmd.DisableScissorRect();
                    if (draw.shaderPass == 1 || draw.shaderPass == 4) draw.record.FieldComplete(); else draw.record.Complete();
                });
            }
            private static bool DepthSupported(GraphicsFormat format) => SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render);
            private static bool Supports(GraphicsFormat format) => SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render) && SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample);
        }
    }
}