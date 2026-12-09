using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace RiseOn.Outline {
    public class OutlineFeature : ScriptableRendererFeature {
        internal static readonly ProfilingSampler maskTiming = new("RiseOn Outline3D Mask");
        internal static readonly ProfilingSampler compositeTiming = new("RiseOn Outline3D Composite");
        [SerializeField] protected RenderPassEvent injectionPoint = RenderPassEvent.AfterRenderingTransparents;
        [SerializeField] protected bool debugSceneView;
        [SerializeField] protected Shader maskShader;
        [SerializeField] protected Shader compositeShader;
        private Material mask;
        private Material maskFront;
        private Material maskOff;
        private Material composite;
        private Material jfa;
        private OutlinePass pass;
        public override void Create() {
            pass?.Dispose(); pass = null;
            CoreUtils.Destroy(mask); CoreUtils.Destroy(maskFront); CoreUtils.Destroy(maskOff); CoreUtils.Destroy(composite); CoreUtils.Destroy(jfa);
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
            var any = false;
            foreach (var group in Outline3DRegistry.Groups) if (group != null && group.Accepts(camera) && group.HasInput) { any = true; break; }
            if (!any) return;
            if (camera.rect != new Rect(0,0,1,1)) { Report(camera,"Partial camera viewports have no validated depth/target mapping in v1."); return; }
            pass.renderPassEvent = injectionPoint;
            renderer.EnqueuePass(pass);
        }
        private static void Report(Camera camera, string reason) {
            foreach (var group in Outline3DRegistry.Groups) if (group != null && group.Accepts(camera)) group.Report(OutlineStatus.Unsupported, reason);
        }
        protected override void Dispose(bool disposing) { pass?.Dispose(); pass = null;
            CoreUtils.Destroy(mask); CoreUtils.Destroy(maskFront); CoreUtils.Destroy(maskOff); CoreUtils.Destroy(composite); CoreUtils.Destroy(jfa); }

        private sealed class OutlinePass : ScriptableRenderPass {
            private sealed class Cache {
                internal Outline3DBase owner; internal RTHandle mask, depth;
                internal int hash, width, height, recordedFrame; internal bool valid;
                internal Action released;
                internal void Detach() { if (!ReferenceEquals(owner,null)) owner.Released -= released; owner = null; released = null; }
                internal void Release() { mask?.Release(); depth?.Release(); mask = null; depth = null; }
            }
            private readonly Dictionary<(Camera, Outline3DBase), Cache> caches = new();
            private readonly List<Cache> pendingRelease = new();
            internal void Dispose() {
                foreach (var cache in caches.Values) { cache.Detach(); cache.Release(); } caches.Clear();
                FlushReleased(default,null);
            }
            private void FlushReleased(ScriptableRenderContext context, List<Camera> cameras) {
                RenderPipelineManager.endContextRendering -= FlushReleased;
                foreach (var cache in pendingRelease) cache.Release(); pendingRelease.Clear();
            }
            private void ReleaseOwner((Camera,Outline3DBase) key, Cache cache) {
                caches.Remove(key); cache.Detach();
                if (cache.recordedFrame != Time.frameCount) { cache.Release(); return; }
                if (pendingRelease.Count == 0) RenderPipelineManager.endContextRendering += FlushReleased;
                pendingRelease.Add(cache);
            }
            private void Prune() {
                var expired = new List<(Camera, Outline3DBase)>();
                foreach (var pair in caches) if (pair.Key.Item1 == null || pair.Key.Item2 == null || !pair.Key.Item2.isActiveAndEnabled || pair.Key.Item2.CacheMode is OutlineCacheMode.EveryRender) expired.Add(pair.Key);
                foreach (var key in expired) { var cache = caches[key]; cache.Detach(); cache.Release(); caches.Remove(key); }
            }
            private readonly Material[] masks;
            private readonly Material composite;
            private readonly Material jfa;
            private static readonly int seedSourceId = Shader.PropertyToID("_OutlineSeedSource");
            private static readonly int seedsId = Shader.PropertyToID("_OutlineSeeds");
            private static readonly int seedSizeId = Shader.PropertyToID("_OutlineSeedSize");
            private static readonly int jumpId = Shader.PropertyToID("_OutlineJump");
            private sealed class SeedData { internal TextureHandle source; internal Material material; internal Vector4 size; internal int step, pass; }
            private static readonly int maskId = Shader.PropertyToID("_OutlineMask");
            private static readonly int targetDepthId = Shader.PropertyToID("_OutlineTargetDepth");
            private static readonly int sceneDepthId = Shader.PropertyToID("_OutlineSceneDepth");
            private static readonly int sizeId = Shader.PropertyToID("_OutlineSize");
            private static readonly int styleId = Shader.PropertyToID("_OutlineStyle");
            private static readonly int colorId = Shader.PropertyToID("_OutlineColor");
            private static readonly int textureId = Shader.PropertyToID("_OutlineAlphaTex");
            private static readonly int clipId = Shader.PropertyToID("_OutlineClip");
            private static readonly int stId = Shader.PropertyToID("_OutlineAlphaST");
            private sealed class MaskData { internal List<Outline3DElement> elements; internal Material[] materials; internal bool packedDepth; internal Matrix4x4 viewProjection; }
            private sealed class CompositeData {
                internal TextureHandle mask, targetDepth, sceneDepth, seeds;
                internal Material material; internal Vector4 size, style; internal Color color; internal Rect roi; internal bool packedDepth;
            }
            internal OutlinePass(Material[] masks, Material composite, Material jfa) {
                this.masks = masks; this.composite = composite; this.jfa = jfa; ConfigureInput(ScriptableRenderPassInput.Depth);
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData) {
                Prune();
                var resources = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                var camera = cameraData.camera;
                if (!resources.cameraDepthTexture.IsValid()) { Report(camera, "No resolved cameraDepthTexture at this injection point. Use AfterRenderingTransparents, or AfterOpaques depth copy."); return; }
                if (SystemInfo.supportedRenderTargetCount < 2) { Report(camera,"Outline3D requires two simultaneous color targets for coverage and nearest depth."); return; }
                var format = Supports(GraphicsFormat.R8_UNorm) ? GraphicsFormat.R8_UNorm : Supports(GraphicsFormat.R8G8B8A8_UNorm) ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.None;
                var depthFormat = DepthSupported(GraphicsFormat.D32_SFloat) ? GraphicsFormat.D32_SFloat : DepthSupported(GraphicsFormat.D32_SFloat_S8_UInt) ? GraphicsFormat.D32_SFloat_S8_UInt : DepthSupported(GraphicsFormat.D24_UNorm_S8_UInt) ? GraphicsFormat.D24_UNorm_S8_UInt : GraphicsFormat.None;
                if (format is GraphicsFormat.None || depthFormat is GraphicsFormat.None) { Report(camera, "No renderable, point-sampleable mask/depth format. " + Capabilities()); return; }
                var sampledDepthFormat = Supports(GraphicsFormat.R32_SFloat) ? GraphicsFormat.R32_SFloat : GraphicsFormat.R8G8B8A8_UNorm;
                if (!Supports(sampledDepthFormat)) { Report(camera,"No sampleable target-depth color format."); return; }
                var packedDepth = sampledDepthFormat is not GraphicsFormat.R32_SFloat;
                var descriptor = cameraData.cameraTargetDescriptor;
                var width = descriptor.width; var height = descriptor.height;
                var groups = new List<Outline3DBase>(Outline3DRegistry.Groups);
                groups.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.GetInstanceID().CompareTo(b.GetInstanceID()));
                foreach (var group in groups) {
                    if (group == null || !group.Accepts(camera)) continue;
                    var elements = group.Snapshot(camera, out var bounds, out var revision);
                    if (group.Status is OutlineStatus.Unsupported or OutlineStatus.NoTargets) continue;
                    if (elements.Count == 0) { group.Report(OutlineStatus.NotVisible, "No active mesh/submesh instances."); continue; }
                    if (group.Width <= 0 || group.Alpha <= 0) { group.Report(OutlineStatus.NotVisible, "Width or alpha is zero."); continue; }
                    var outputHeight = Mathf.Max(1, camera.pixelHeight);
                    var radius = group.Width * height / outputHeight;
                    if (group.WidthUnit is OutlineWidthUnit.ReferenceHeight) radius *= outputHeight / group.ReferenceHeight;
                    if (!float.IsFinite(radius)) { group.Report(OutlineStatus.Unsupported, "Width must be finite."); continue; }
                    var wide = radius > 4 && jfa != null && jfa.shader.isSupported;
                    var seedFormat = Supports(GraphicsFormat.R32G32_SFloat) ? GraphicsFormat.R32G32_SFloat : GraphicsFormat.None;
                    if (wide && seedFormat is GraphicsFormat.None) wide = false;
                    if (!wide && radius > 32) { group.Report(OutlineStatus.Unsupported, "Wide outlines require renderable/sampleable RG32 float seeds; disk fallback is limited to 32 render pixels."); continue; }
                    var maskDesc = new TextureDesc(width, height) { colorFormat = format, depthBufferBits = DepthBits.None, msaaSamples = MSAASamples.None, clearBuffer = true, clearColor = Color.clear, filterMode = FilterMode.Point, name = "Outline3D mask" };
                    var depthDesc = new TextureDesc(width, height) { format = depthFormat, msaaSamples = MSAASamples.None, clearBuffer = true, clearColor = Color.clear, filterMode = FilterMode.Point, name = "Outline3D target depth" };
                    var sampledDepthDesc = new TextureDesc(width,height) { colorFormat = sampledDepthFormat, depthBufferBits = DepthBits.None, msaaSamples = MSAASamples.None, clearBuffer = true, clearColor = Color.clear, filterMode = FilterMode.Point, name = "Outline3D sampleable target depth" };
                    var targetMask = default(TextureHandle); var targetDepth = default(TextureHandle);
                    var redraw = true;
                    if (group.CacheMode is not OutlineCacheMode.EveryRender) {
                        var key = (camera, group);
                        if (!caches.TryGetValue(key, out var cache)) {
                            cache = new Cache { owner = group, recordedFrame = -1 };
                            var ownedCache = cache;
                            cache.released = () => ReleaseOwner(key,ownedCache);
                            group.Released += cache.released; caches.Add(key,cache);
                        }
                        if (cache.width != width || cache.height != height || cache.mask == null || cache.mask.rt.graphicsFormat != format || cache.depth.rt.graphicsFormat != sampledDepthFormat) {
                            cache.Release(); cache.width = width; cache.height = height; cache.valid = false;
                            cache.mask = RTHandles.Alloc(new RenderTextureDescriptor(width, height) { graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1 }, filterMode: FilterMode.Point, name: "Outline3D cached mask");
                            cache.depth = RTHandles.Alloc(new RenderTextureDescriptor(width, height) { graphicsFormat = sampledDepthFormat, depthBufferBits = 0, msaaSamples = 1 }, filterMode: FilterMode.Point, name: "Outline3D cached depth");
                        }
                        var hash = HashCode.Combine(camera.worldToCameraMatrix, camera.projectionMatrix, width, height, group.Revision, revision, group.ExplicitRevision, group.CacheMode);
                        foreach (var element in elements) hash = HashCode.Combine(hash, element.Mesh, element.SubmeshIndex, element.Matrix, element.AlphaTexture, HashCode.Combine(element.Cutoff, element.Alpha, element.Cull, element.Layer), element.TextureTransform);
                        redraw = !cache.valid || cache.hash != hash;
                        cache.hash = hash; cache.valid = true;
                        cache.recordedFrame = Time.frameCount;
                        targetMask = graph.ImportTexture(cache.mask); targetDepth = graph.ImportTexture(cache.depth);
                    } else { targetMask = graph.CreateTexture(maskDesc); targetDepth = graph.CreateTexture(sampledDepthDesc); }
                    if (redraw) using (var builder = graph.AddRasterRenderPass<MaskData>("Outline3D Mask", out var data, maskTiming)) {
                        data.elements = elements; data.materials = masks; data.packedDepth = packedDepth; data.viewProjection = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(),true) * cameraData.GetViewMatrix();
                        builder.SetRenderAttachment(targetMask, 0, AccessFlags.Write);
                        builder.SetRenderAttachment(targetDepth, 1, AccessFlags.Write);
                        builder.SetRenderAttachmentDepth(graph.CreateTexture(depthDesc), AccessFlags.Write);
                        builder.SetRenderFunc(static (MaskData draw, RasterGraphContext context) => {
                            context.cmd.ClearRenderTarget(RTClearFlags.All, Color.clear, 1, 0);
                            var properties = new MaterialPropertyBlock();
                            foreach (var element in draw.elements) {
                                if (element.Mesh == null) continue;
                                properties.Clear(); properties.SetMatrix("_OutlineMVP",draw.viewProjection * element.Matrix);
                                properties.SetTexture(textureId, element.AlphaTexture != null ? element.AlphaTexture : Texture2D.whiteTexture);
                                properties.SetVector(clipId, new Vector4(element.AlphaTexture != null ? 1 : 0, element.Cutoff, element.Alpha, draw.packedDepth ? 1 : 0));
                                properties.SetVector(stId, element.TextureTransform);
                                context.cmd.DrawMesh(element.Mesh, element.Matrix, draw.materials[Mathf.Clamp((int)element.Cull,0,2)], element.SubmeshIndex, 0, properties);
                            }
                        });
                    }
                    var seeds = default(TextureHandle);
                    if (wide) {
                        var seedDesc = new TextureDesc(width, height) { colorFormat = seedFormat, depthBufferBits = DepthBits.None, msaaSamples = MSAASamples.None, filterMode = FilterMode.Point, name = "Outline3D seeds" };
                        seeds = graph.CreateTexture(seedDesc);
                        RecordSeed(graph, targetMask, seeds, width, height, 0, 0);
                        for (var jump = Mathf.NextPowerOfTwo(Mathf.CeilToInt(Mathf.Min(radius, Mathf.Max(width, height)))) ; jump > 0; jump >>= 1) {
                            var destination = graph.CreateTexture(seedDesc);
                            RecordSeed(graph, seeds, destination, width, height, jump, 1); seeds = destination;
                        }
                        var refined = graph.CreateTexture(seedDesc);
                        RecordSeed(graph, seeds, refined, width, height, 1, 1); seeds = refined;
                    }
                    using (var builder = graph.AddRasterRenderPass<CompositeData>(wide ? "Outline3D JFA Composite" : "Outline3D Disk Composite", out var data, compositeTiming)) {
                        data.mask = targetMask; data.targetDepth = targetDepth; data.sceneDepth = resources.cameraDepthTexture;
                        data.material = composite; data.color = group.Color; data.seeds = seeds; data.packedDepth = packedDepth;
                        data.size = new Vector4(width, height, 1f / width, 1f / height);
                        data.roi = group.ConservativeRoi ? OutlineRoi.Conservative(camera, bounds, width, height, radius) : new Rect(0, 0, width, height);
                        data.style = new Vector4(radius, group.DepthBias, group.Visibility is OutlineVisibility.AlwaysVisible ? 1 : 0, wide ? 1 : 0);
                        if (seeds.IsValid()) builder.UseTexture(seeds, AccessFlags.Read);
                        builder.UseTexture(data.mask, AccessFlags.Read); builder.UseTexture(data.targetDepth, AccessFlags.Read); builder.UseTexture(data.sceneDepth, AccessFlags.Read);
                        builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc(static (CompositeData draw, RasterGraphContext context) => {
                            if (draw.seeds.IsValid()) context.cmd.SetGlobalTexture(seedsId, draw.seeds);
                            context.cmd.SetGlobalTexture(maskId, draw.mask);
                            context.cmd.SetGlobalTexture(targetDepthId, draw.targetDepth);
                            context.cmd.SetGlobalTexture(sceneDepthId, draw.sceneDepth);
                            var properties = new MaterialPropertyBlock(); properties.SetVector(sizeId, draw.size); properties.SetVector(styleId, draw.style); properties.SetColor(colorId, draw.color); properties.SetFloat("_OutlineDepthPacked",draw.packedDepth ? 1 : 0);
                            context.cmd.EnableScissorRect(draw.roi);
                            context.cmd.DrawProcedural(Matrix4x4.identity, draw.material, 0, MeshTopology.Triangles, 3, 1, properties);
                            context.cmd.DisableScissorRect();
                        });
                    }
                    group.Report(OutlineStatus.Ready, "Single-sample " + format + ", " + depthFormat + "; sampled depth " + sampledDepthFormat + "; resolved scene depth; MSAA " + descriptor.msaaSamples + "; render " + width + "x" + height + "; output " + camera.pixelWidth + "x" + camera.pixelHeight + "; instances " + elements.Count + (wide ? "; JFA." : "; disk."));
                }
            }
            private void RecordSeed(RenderGraph graph, TextureHandle source, TextureHandle destination, int width, int height, int jump, int shaderPass) {
                using var builder = graph.AddRasterRenderPass<SeedData>("Outline3D Seed/Jump", out var data);
                data.source = source; data.material = jfa; data.size = new Vector4(width, height, 1f / width, 1f / height); data.step = jump; data.pass = shaderPass;
                builder.UseTexture(source, AccessFlags.Read); builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll); builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (SeedData draw, RasterGraphContext context) => {
                    context.cmd.SetGlobalTexture(seedSourceId, draw.source);
                    var properties = new MaterialPropertyBlock(); properties.SetVector(seedSizeId, draw.size); properties.SetFloat(jumpId, draw.step);
                    context.cmd.DrawProcedural(Matrix4x4.identity, draw.material, draw.pass, MeshTopology.Triangles, 3, 1, properties);
                });
            }
            private static string Capabilities() {
                var result = SystemInfo.graphicsDeviceType + ": ";
                foreach (var format in new[] {GraphicsFormat.R8_UNorm, GraphicsFormat.R8G8B8A8_UNorm, GraphicsFormat.D32_SFloat, GraphicsFormat.D32_SFloat_S8_UInt, GraphicsFormat.D24_UNorm_S8_UInt})
                    result += format + " render=" + SystemInfo.IsFormatSupported(format,GraphicsFormatUsage.Render) + " sample=" + SystemInfo.IsFormatSupported(format,GraphicsFormatUsage.Sample) + "; ";
                return result;
            }
            private static bool DepthSupported(GraphicsFormat format) { return SystemInfo.IsFormatSupported(format,GraphicsFormatUsage.Render); }
            private static bool Supports(GraphicsFormat format) { return SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render) && SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample); }
        }
    }
}