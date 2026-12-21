using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Format = UnityEngine.Experimental.Rendering.GraphicsFormat;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RiseOn.Outline.RenderTests {
    public class NarrowVisibleImageTests {
        private readonly List<Object> owned = new();
        private Camera camera;
        private RenderTexture output;
        private string Folder => Environment.GetEnvironmentVariable("RISEON_OUTLINE_ARTIFACTS") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/images"));
        private T Keep<T>(T value) where T : Object { owned.Add(value); return value; }
        private GameObject Go(string name) { return Keep(new GameObject(name)); }
        [UnitySetUp] public IEnumerator Setup() {
            camera = Go("Fixture camera").AddComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 3; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.07f, .08f, .1f, 1); camera.allowHDR = false;
            output = Keep(new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32)); output.Create(); camera.targetTexture = output;
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") != "2D") camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            Directory.CreateDirectory(Folder);
            yield return null; yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup() {
            if (camera != null) camera.targetTexture = null;
            for (var i = owned.Count - 1; i >= 0; --i) if (owned[i] != null) Object.Destroy(owned[i]);
            owned.Clear(); yield return null;
        }
        private Color32[] Read(string name) {
            var previous = RenderTexture.active; RenderTexture.active = output;
            var texture = new Texture2D(output.width, output.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0); texture.Apply(); RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), texture.EncodeToPNG()); var pixels = texture.GetPixels32(); Object.Destroy(texture); return pixels;
        }
        private static int Compare(Color32[] expected, Color32[] actual, string name) {
            var changed = 0; var max = 0;
            for (var i = 0; i < actual.Length; ++i) {
                var a = actual[i]; var b = expected[i]; var delta = Mathf.Max(Mathf.Abs(a.r-b.r), Mathf.Abs(a.g-b.g), Mathf.Abs(a.b-b.b), Mathf.Abs(a.a-b.a));
                if (delta != 0) ++changed; max = Mathf.Max(max, delta);
            }
            File.AppendAllText(Path.Combine(Environment.GetEnvironmentVariable("RISEON_OUTLINE_ARTIFACTS") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/images")), "pixels.txt"), name + ": changed=" + changed + ", max=" + max + "\n");
            return changed;
        }
        private static void Equal(Color32[] expected,Color32[] actual,string name) { Assert.AreEqual(0,Compare(expected,actual,name),name+" must match exactly."); }
        [UnityTest] public IEnumerator NarrowVisibleBoundMatchesDiskWithLiveDepthAndInvalidation() {
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D") Assert.Ignore("3D requires Universal Renderer.");
            var targets = new List<Renderer>();
            foreach (var x in new[] {-1.6f, 1.6f}) {
                var target = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
                target.transform.position = new Vector3(x, .15f, 0); target.transform.localScale = new Vector3(1.2f, 1.6f, .6f);
                target.transform.rotation = Quaternion.Euler(18, 35, 13);
                targets.Add(target.GetComponent<Renderer>());
            }
            var blocker = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube)); blocker.transform.position = new Vector3(-1.1f, 0, -1);
            blocker.transform.localScale = new Vector3(.8f, 2.4f, .2f);
            foreach (var renderer in targets) renderer.sharedMaterial = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.15f, .3f, .45f, 1) });
            blocker.GetComponent<Renderer>().sharedMaterial = targets[0].sharedMaterial;
            var group = Go("Narrow depth bound").AddComponent<Outline3DGroup>(); group.Camera = camera;
            group.Width = 3.36f; group.Color = Color.white; group.CacheMode = OutlineCacheMode.Static; group.SetTargets(targets);
            var frames = new List<OutlineFeature.RenderDiagnostics>();
            Action<Outline3DBase, OutlineFeature.RenderDiagnostics> receive = (owner, stats) => { if (owner == group) frames.Add(stats); };
            OutlineFeature.Rendered += receive;
            try {
                yield return null; yield return null; yield return null;
                Assert.Greater(frames.Count, 0, group.Reason);
                if (!frames[frames.Count - 1].CoverageBound) Assert.Ignore("The exact coverage-bound cache requires R8 occupancy support.");
                Assert.IsTrue(frames.Exists(frame => frame.FieldRebuilt));
                Assert.IsFalse(frames[frames.Count - 1].FieldRebuilt);
                Assert.IsTrue(group.TryGetRenderDiagnostics(out var sample));
                Assert.AreEqual(frames[frames.Count - 1].Frame, sample.Frame);
                Assert.IsTrue(sample.FieldHit && sample.UsesSceneDepth && !sample.MaskRebuilt);
                Assert.AreEqual(3.36f, sample.Radius, .0001f);
                Assert.AreEqual(sample.ToString(), group.Reason);
                StringAssert.Contains("mask hit; field hit", group.Reason);
                Assert.AreSame(group.Reason, group.Reason);
                var initial = Read("narrow-bound-initial");
                frames.Clear(); blocker.transform.position = new Vector3(1.1f, 0, -1);
                yield return null; yield return null;
                var moved = Read("narrow-bound-moving-occluder");
                Assert.Greater(Compare(initial, moved, "narrow-moving-depth-must-change"), 0);
                Assert.IsFalse(frames.Exists(frame => frame.MaskRebuilt || frame.FieldRebuilt), "Unrelated scene depth stays live without rebuilding the bound.");
                foreach (var width in new[] {.25f, .51f, 1.1f, 2.88f, 3.36f, 4f}) {
                    group.Width = width;
                    foreach (var bias in new[] {.001f, 1.5f}) {
                        group.DepthBias = bias; group.CacheMode = OutlineCacheMode.EveryRender; group.ConservativeRoi = false;
                        yield return null; yield return null; var expected = Read("narrow-reference-" + width + "-" + bias);
                        group.CacheMode = OutlineCacheMode.Static; group.ConservativeRoi = true;
                        yield return null; yield return null; yield return null;
                        Equal(expected, Read("narrow-bound-" + width + "-" + bias), "narrow-bound-disk-" + width + "-" + bias);
                        Assert.IsTrue(frames[frames.Count - 1].CoverageBound); Assert.IsFalse(frames[frames.Count - 1].FieldRebuilt);
                    }
                }
                frames.Clear(); group.Color = new Color(1, .2f, .1f, .35f); group.DepthBias = .002f;
                yield return null; yield return null;
                Assert.IsFalse(frames.Exists(frame => frame.MaskRebuilt || frame.FieldRebuilt), "Tint/alpha/bias are live composition inputs.");
                frames.Clear(); group.Width = 3.36f;
                yield return null; yield return null;
                Assert.IsTrue(frames.Exists(frame => frame.FieldRebuilt)); Assert.IsFalse(frames.Exists(frame => frame.MaskRebuilt));
                frames.Clear(); camera.transform.position += new Vector3(.13f, .07f, 0);
                yield return null; yield return null;
                Assert.IsTrue(frames.Exists(frame => frame.MaskRebuilt)); Assert.IsTrue(frames.Exists(frame => frame.FieldRebuilt), "Camera projection/view invalidates both geometry and derived coverage.");
                frames.Clear(); targets[0].transform.position += new Vector3(.2f, 0, 0);
                yield return null; yield return null;
                Assert.IsTrue(frames.Exists(frame => frame.MaskRebuilt)); Assert.IsTrue(frames.Exists(frame => frame.FieldRebuilt), "Moved target invalidates the derived field.");
                frames.Clear();
                for (var step = 0; step < 3; ++step) { targets[0].transform.position += new Vector3(.03f, 0, 0); yield return null; }
                Assert.IsTrue(group.TryGetRenderDiagnostics(out var moving));
                Assert.IsTrue(moving.MaskRebuilt && !moving.FieldHit && !moving.FieldRebuilt);
                StringAssert.Contains("mask rebuilt; field direct", group.Reason);
                Assert.IsFalse(frames.Exists(frame => frame.FieldRebuilt || frame.CoverageBound), "Continuously moving silhouettes must use direct disk without an additional resolve.");
                yield return null; yield return null;
                var other = Go("Independent bound camera").AddComponent<Camera>(); other.CopyFrom(camera);
                other.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                var otherOutput = Keep(new RenderTexture(384, 256, 24, RenderTextureFormat.ARGB32)); otherOutput.Create(); other.targetTexture = otherOutput;
                other.GetUniversalAdditionalCameraData().requiresDepthTexture = true; group.Camera = null;
                frames.Clear(); yield return null; yield return null; yield return null;
                Assert.IsTrue(frames.Exists(frame => frame.Width == 384 && frame.CoverageBound && !frame.MaskRebuilt && !frame.FieldRebuilt));
                Assert.IsTrue(frames.Exists(frame => frame.Width == 512 && frame.CoverageBound && !frame.MaskRebuilt && !frame.FieldRebuilt));
                frames.Clear(); other.transform.position += new Vector3(.2f, 0, 0);
                yield return null; yield return null;
                Assert.IsTrue(frames.Exists(frame => frame.Width == 384 && frame.MaskRebuilt));
                Assert.IsTrue(frames.Exists(frame => frame.Width == 384 && frame.FieldRebuilt));
                Assert.IsFalse(frames.Exists(frame => frame.Width == 512 && (frame.MaskRebuilt || frame.FieldRebuilt)), "A second camera must not invalidate this camera's cache.");
                other.enabled = false; other.targetTexture = null; group.Camera = camera; yield return null; yield return null;
                // A native allocation may be lost while its RTHandle and key survive.
                var fields = CapturedHandles(ActiveOutlineFeature(), "field");
                Assert.Greater(fields.Length, 0, "A reused occupancy field must exist before simulating native resource loss.");
                foreach (var handle in fields) handle.rt.Release();
                frames.Clear(); yield return null; yield return null;
                Assert.IsTrue(frames.Exists(frame => frame.MaskRebuilt)); Assert.IsTrue(frames.Exists(frame => frame.FieldRebuilt), "Lost native field contents must never be reused.");
                camera.targetTexture = null; output.Release(); output.width = 1080; output.height = 2400; output.Create(); camera.targetTexture = output;
                frames.Clear(); yield return null; yield return null;
                Assert.IsTrue(frames.Exists(frame => frame.MaskRebuilt)); Assert.IsTrue(frames.Exists(frame => frame.FieldRebuilt));
                Assert.AreEqual(1080, frames[frames.Count - 1].Width); Assert.AreEqual(2400, frames[frames.Count - 1].Height);
                var portrait = Read("narrow-bound-1080x2400");
                group.CacheMode = OutlineCacheMode.EveryRender; group.ConservativeRoi = false; yield return null; yield return null;
                Equal(portrait, Read("narrow-reference-1080x2400"), "narrow-bound-portrait-reference");
            } finally { OutlineFeature.Rendered -= receive; }
        }
        [UnityTest] public IEnumerator PortraitWideDiagnosticsFollowRecordedRevisionsAndMaskReuse() {
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D") Assert.Ignore("3D requires Universal Renderer.");
            camera.targetTexture = null; output.Release(); output.width = 1080; output.height = 2400; output.Create(); camera.targetTexture = output;
            var target = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var renderer = target.GetComponent<Renderer>();
            renderer.sharedMaterial = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.blue });
            var group = Go("Portrait revision probe").AddComponent<Outline3DGroup>();
            group.Camera = camera; group.WidthUnit = OutlineWidthUnit.ReferenceHeight;
            group.ReferenceHeight = 1080; group.Width = .0018f * group.ReferenceHeight;
            group.ConservativeRoi = true; group.CacheMode = OutlineCacheMode.ExplicitRevision;
            group.ExplicitRevision = 1UL << 45; group.SetTargets(new[] { renderer });
            Assert.IsFalse(group.TryGetRenderDiagnostics(out _));
            yield return null; yield return null; yield return null;
            Assert.IsTrue(group.TryGetRenderDiagnostics(out var hit), group.Reason);
            Assert.AreEqual(camera.GetEntityId(), hit.CameraId);
            Assert.AreEqual(4.32f, hit.Radius, .0001f);
            Assert.AreEqual(group.ExplicitRevision, hit.ExplicitRevision);
            Assert.AreNotEqual(0UL, hit.MaskGeneration);
            Assert.AreEqual(0, hit.MaskPasses);
            Assert.IsTrue(hit.Wide && hit.FieldHit && hit.UsesSceneDepth);
            Assert.AreEqual(0L, hit.SeedPixels);
            ++group.ExplicitRevision;
            Assert.IsTrue(group.TryGetRenderDiagnostics(out var before));
            Assert.AreEqual(hit.ExplicitRevision, before.ExplicitRevision, "A new request must not rewrite the last completed render.");
            yield return null;
            Assert.IsTrue(group.TryGetRenderDiagnostics(out var rebuilt));
            Assert.Greater(rebuilt.Frame, hit.Frame);
            Assert.AreEqual(group.ExplicitRevision, rebuilt.ExplicitRevision);
            Assert.AreEqual(hit.GroupRevision, rebuilt.GroupRevision);
            Assert.AreEqual(hit.SourceRevision, rebuilt.SourceRevision);
            Assert.AreNotEqual(hit.MaskGeneration, rebuilt.MaskGeneration);
            Assert.IsTrue(rebuilt.MaskRebuilt && rebuilt.FieldRebuilt && !rebuilt.FieldHit);
            var separateMask = rebuilt.MaskFormat != Format.None;
            Assert.AreEqual(separateMask && SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 ? 2 : 1, rebuilt.MaskPasses);
            Assert.AreEqual(5, rebuilt.SeedPasses + rebuilt.JumpPasses);
            Assert.Greater(rebuilt.SeedPixels, 0L);
            yield return null;
            Assert.IsTrue(group.TryGetRenderDiagnostics(out var reused));
            Assert.AreEqual(rebuilt.MaskGeneration, reused.MaskGeneration);
            Assert.IsTrue(reused.FieldHit && !reused.MaskRebuilt);
            target.transform.position += new Vector3(.18f, 0, 0);
            yield return null;
            Assert.IsTrue(group.TryGetRenderDiagnostics(out var moved));
            Assert.AreEqual(reused.ExplicitRevision, moved.ExplicitRevision);
            Assert.AreNotEqual(reused.MaskGeneration, moved.MaskGeneration);
            var changed = Read("portrait-wide-moved");
            group.CacheMode = OutlineCacheMode.EveryRender; group.ConservativeRoi = false;
            yield return null; yield return null;
            Assert.IsTrue(group.TryGetRenderDiagnostics(out var direct));
            Assert.AreEqual(0UL, direct.MaskGeneration);
            Assert.IsTrue(direct.MaskRebuilt && !direct.FieldHit);
            Equal(changed, Read("portrait-wide-reference"), "portrait-wide-moved");
        }
        [UnityTest] public IEnumerator CachedOffsetsMatchFullSeedsAcrossWidthChangesAndOffCenterOcclusion() {
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D") Assert.Ignore("3D requires Universal Renderer.");
            var target = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var blocker = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var renderer = target.GetComponent<Renderer>();
            renderer.sharedMaterial = blocker.GetComponent<Renderer>().sharedMaterial =
                Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.blue });
            var group = Go("Cached offsets").AddComponent<Outline3DGroup>();
            group.Camera = camera; group.SetTargets(new[] { renderer });
            group.Color = new Color(.8f, .3f, .9f, .47f);
            group.ConservativeRoi = true; group.CacheMode = OutlineCacheMode.Static;
            target.transform.localScale = new Vector3(.55f, .75f, .4f);
            target.transform.rotation = Quaternion.Euler(17, 11, 23);
            blocker.transform.localScale = new Vector3(.15f, 1.5f, .3f);
            var pose = 0;
            // Exercise both the interior and partially clipped corner neighbourhoods.
            foreach (var radius in new[] { 4.01f, 4.32f, 6.5f, 6.51f, 8f, 4.32f, 6.5f, 4.32f, 8f }) {
                target.transform.position = pose < 5
                    ? new Vector3(pose % 2 == 0 ? .75f : -.75f, .25f * (pose - 2), 0)
                    : new Vector3(pose % 2 == 0 ? 2.85f : -2.85f, pose < 7 ? 2.8f : -2.8f, 0);
                blocker.transform.position = target.transform.position + new Vector3(.2f, 0, -2);
                group.Width = 3;
                yield return null; // A first-frame narrow mask may have no allocated field.
                group.Width = radius;
                yield return null; yield return null;
                Assert.IsTrue(group.TryGetRenderDiagnostics(out var stats), group.Reason);
                Assert.IsTrue(stats.FieldHit && stats.Wide && stats.UsesSceneDepth);
                if (stats.MaskFormat == Format.None || stats.MaskFormat == Format.R8_UNorm)
                    Assert.AreEqual(radius <= 6.5f ? UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm :
                        UnityEngine.Experimental.Rendering.GraphicsFormat.R32G32_SFloat, stats.FieldFormat);
                blocker.transform.position += new Vector3(.14f, .06f, 0);
                yield return null; yield return null;
                var cached = Read("offsets-hit-" + pose);
                if (pose >= 5) Assert.IsTrue(Array.Exists(cached, pixel => pixel.r > 70 && pixel.b > 150), "Clipped rim must remain visible.");
                group.CacheMode = OutlineCacheMode.EveryRender; group.ConservativeRoi = false;
                yield return null; yield return null;
                Equal(cached, Read("offsets-full-" + pose), "offsets-full-" + pose);
                group.CacheMode = OutlineCacheMode.Static; group.ConservativeRoi = true;
                ++pose;
            }
        }
        private sealed class ClippedSource : IOutline3DSource {
            internal Mesh Mesh;
            internal Texture Texture;
            internal float Z;
            public IEnumerable<Renderer> Represents => Array.Empty<Renderer>();
            public void GetSnapshot(List<Outline3DElement> elements, out ulong revision, out Bounds? bounds) {
                revision = 0; bounds = null;
                var matrix = Matrix4x4.TRS(new Vector3(.25f, .3f, Z), Quaternion.identity, new Vector3(2, 2, 1));
                elements.Add(new Outline3DElement(Mesh, 0, matrix, Texture, cull: CullMode.Off));
            }
            public void Dispose() { }
        }
        [UnityTest] public IEnumerator DepthMaskPreservesClippingAtBothPlanesAndRecoversLostDepth() {
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D") Assert.Ignore("3D requires Universal Renderer.");
            var quad = Keep(GameObject.CreatePrimitive(PrimitiveType.Quad)); quad.SetActive(false);
            var texture = Keep(new Texture2D(4, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point });
            texture.SetPixels(new[] { Color.white, Color.clear, Color.clear, Color.white }); texture.Apply();
            var source = new ClippedSource { Mesh = quad.GetComponent<MeshFilter>().sharedMesh, Texture = texture };
            var group = Go("Clipped depth mask").AddComponent<Outline3DGroup>();
            group.Camera = camera; group.Width = 4.32f; group.Color = Color.white;
            group.Add(source);
            camera.nearClipPlane = 1; camera.farClipPlane = 17;
            var pose = 0;
            foreach (var z in new[] { -8.999999f, 0f, 6.999999f }) {
                source.Z = z;
                group.CacheMode = OutlineCacheMode.Static;
                yield return null; yield return null;
                Assert.IsTrue(group.TryGetRenderDiagnostics(out var hit), group.Reason);
                Assert.IsTrue(hit.FieldHit && hit.UsesSceneDepth);
                if (hit.FieldFormat == Format.R8_UNorm) {
                    Assert.AreEqual(Format.None, hit.MaskFormat);
                    Assert.IsEmpty(CapturedHandles(ActiveOutlineFeature(), "mask"));
                }
                var cached = Read("depth-mask-" + pose);
                Assert.IsTrue(Array.Exists(cached, pixel => pixel.r > 220), "A seed close to the clip plane must remain visible.");
                var depth = CapturedHandles(ActiveOutlineFeature(), "depth");
                Assert.AreEqual(1, depth.Length);
                depth[0].rt.Release();
                yield return null;
                Assert.IsTrue(group.TryGetRenderDiagnostics(out var rebuilt), group.Reason);
                Assert.IsTrue(rebuilt.MaskRebuilt && rebuilt.FieldRebuilt);
                Assert.AreNotEqual(hit.MaskGeneration, rebuilt.MaskGeneration);
                Equal(cached, Read("depth-mask-recreated-" + pose), "lost-depth-" + pose);
                group.CacheMode = OutlineCacheMode.EveryRender;
                yield return null; yield return null;
                Equal(cached, Read("depth-mask-reference-" + pose), "depth-mask-reference-" + pose);
                ++pose;
            }
        }
        [UnityTest] public IEnumerator LiveDepthAttachmentMatchesCopyAndFallsBackForCameraRequests() {
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D") Assert.Ignore("3D requires Universal Renderer.");
            var feature = ActiveOutlineFeature();
            var additional = camera.GetUniversalAdditionalCameraData();
            var initial = feature.UseDepthAttachment;
            var initialRequest = additional.requiresDepthTexture;
            var target = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var blocker = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            blocker.transform.localScale = new Vector3(.65f, 1.8f, .2f);
            var renderer = target.GetComponent<Renderer>();
            renderer.sharedMaterial = blocker.GetComponent<Renderer>().sharedMaterial =
                Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.gray });
            var group = Go("Attachment comparison").AddComponent<Outline3DGroup>();
            group.Camera = camera; group.Width = 4.32f; group.Color = Color.white;
            group.CacheMode = OutlineCacheMode.ExplicitRevision; group.ConservativeRoi = true;
            group.SetTargets(new[] { renderer });
            try {
                additional.requiresDepthTexture = false;
                var pose = 0;
                foreach (var x in new[] { -.5f, .5f, 1.5f }) {
                    blocker.transform.position = new Vector3(x, .1f, -2);
                    feature.UseDepthAttachment = false;
                    yield return null; yield return null; yield return null;
                    Assert.IsTrue(group.TryGetRenderDiagnostics(out var copy), group.Reason);
                    Assert.IsFalse(copy.UsesDepthAttachment);
                    var expected = Read("copied-scene-" + pose);
                    feature.UseDepthAttachment = true;
                    yield return null; yield return null;
                    Assert.IsTrue(group.TryGetRenderDiagnostics(out var direct), group.Reason);
                    Assert.IsTrue(direct.UsesDepthAttachment && direct.UsesSceneDepth && direct.FieldHit);
                    Assert.AreEqual(copy.MaskGeneration, direct.MaskGeneration);
                    Equal(expected, Read("direct-scene-" + pose), "direct-scene-" + pose);
                    var white = Array.FindAll(expected, p => p.r > 245 && p.g > 245 && p.b > 245);
                    Assert.IsNotEmpty(white);
                    ++pose;
                }
                additional.requiresDepthTexture = true;
                yield return null; yield return null;
                Assert.IsTrue(group.TryGetRenderDiagnostics(out var requested), group.Reason);
                Assert.IsTrue(requested.UsesSceneDepth && !requested.UsesDepthAttachment);
                additional.requiresDepthTexture = false;
                group.Visibility = OutlineVisibility.AlwaysVisible;
                yield return null; yield return null;
                Assert.IsTrue(group.TryGetRenderDiagnostics(out var free), group.Reason);
                Assert.IsFalse(free.UsesSceneDepth || free.UsesDepthAttachment);
            } finally {
                feature.UseDepthAttachment = initial;
                additional.requiresDepthTexture = initialRequest;
            }
        }
        [UnityTest] public IEnumerator VisibleDepthBindingStaysLocalAcrossCacheHitsAndModeChanges() {
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D") Assert.Ignore("3D requires Universal Renderer.");
            var target = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var blocker = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            target.transform.localScale = new Vector3(1.4f, 1.6f, .5f);
            blocker.transform.localScale = new Vector3(1f, 2.5f, .2f);
            blocker.transform.position = new Vector3(.7f, .1f, -2);
            var renderer = target.GetComponent<Renderer>();
            renderer.sharedMaterial = blocker.GetComponent<Renderer>().sharedMaterial =
                Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.15f, .3f, .45f, 1) });
            var group = Go("Depth binding").AddComponent<Outline3DGroup>();
            group.Camera = camera; group.Width = 4.32f; group.Color = Color.white;
            group.ConservativeRoi = true; group.CacheMode = OutlineCacheMode.ExplicitRevision;
            group.SetTargets(new[] { renderer });
            camera.GetUniversalAdditionalCameraData().requiresDepthTexture = false;
            var property = Shader.PropertyToID("_OutlineSceneDepth");
            var previous = Shader.GetGlobalTexture(property);
            try {
                Shader.SetGlobalTexture(property, Texture2D.blackTexture);
                foreach (var visible in new[] { true, false, true }) {
                    group.Visibility = visible ? OutlineVisibility.Visible : OutlineVisibility.AlwaysVisible;
                    yield return null; yield return null; yield return null;
                    Assert.IsTrue(group.TryGetRenderDiagnostics(out var stats), group.Reason);
                    Assert.AreEqual(visible, stats.UsesSceneDepth);
                    Assert.IsFalse(stats.MaskRebuilt);
                    if (stats.Wide && visible) Assert.IsTrue(stats.FieldHit);
                    Assert.AreSame(Texture2D.blackTexture, Shader.GetGlobalTexture(property));
                    var mode = visible ? "visible" : "always";
                    var cached = Read("local-depth-" + mode);
                    group.CacheMode = OutlineCacheMode.EveryRender; group.ConservativeRoi = false;
                    yield return null; yield return null;
                    Equal(cached, Read("reference-depth-" + mode), "local-depth-" + mode);
                    group.CacheMode = OutlineCacheMode.ExplicitRevision; group.ConservativeRoi = true;
                }
                group.enabled = false;
                Assert.IsFalse(group.TryGetRenderDiagnostics(out _));
            } finally { Shader.SetGlobalTexture(property, previous); }
        }
        private OutlineFeature ActiveOutlineFeature() {
            var renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            var property = typeof(ScriptableRenderer).GetProperty("rendererFeatures", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(property);
            foreach (var feature in (IEnumerable<ScriptableRendererFeature>)property.GetValue(renderer)) if (feature is OutlineFeature outline && outline.isActive) return outline;
            Assert.Fail("The active fixture renderer must own OutlineFeature."); return null;
        }
        private static RTHandle[] CapturedHandles(OutlineFeature feature, string kind = null) {
            var pass = typeof(OutlineFeature).GetField("pass", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(feature);
            var caches = (IDictionary)pass.GetType().GetField("caches", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(pass);
            var result = new List<RTHandle>();
            foreach (DictionaryEntry pair in caches) {
                var storage = pair.Value.GetType().GetField("storage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(pair.Value);
                foreach (var name in new[] {"mask", "depth", "field"}) {
                    if (kind != null && name != kind) continue;
                    var handle = (RTHandle)storage.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(storage);
                    if (handle != null) result.Add(handle);
                }
            }
            return result.ToArray();
        }
    }
}