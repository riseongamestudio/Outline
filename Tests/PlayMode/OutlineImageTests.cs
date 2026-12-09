using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Old = RiseOn.Outline2D;
using Object = UnityEngine.Object;

namespace RiseOn.Outline.RenderTests {
    public class OutlineImageTests {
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
#if UNITY_EDITOR
            OutlineInObjectGate.candidateUnderTest = null;
#endif
            if (camera != null) camera.targetTexture = null;
            for (var i = owned.Count - 1; i >= 0; --i) if (owned[i] != null) Object.Destroy(owned[i]);
            owned.Clear(); yield return null;
        }
        private Sprite MakeSprite(bool coverageArt = false) {
            var texture = Keep(new Texture2D(64, 64, TextureFormat.RGBA32, false)); var pixels = new Color32[64 * 64];
            for (var y = 0; y < 64; ++y) for (var x = 0; x < 64; ++x) {
                var ring = (x - 32) * (x - 32) + (y - 32) * (y - 32);
                var art = coverageArt ? new Color32(0, 0, 255, 255) : new Color32(70, 155, 220, 255);
                pixels[y * 64 + x] = ring < 23 * 23 && ring > 7 * 7 ? art : default;
            }
            texture.SetPixels32(pixels); texture.Apply();
            return Keep(UnityEngine.Sprite.Create(texture, new Rect(0, 0, 64, 64), Vector2.one * .5f, 32, 0, SpriteMeshType.FullRect));
        }
        private SpriteRenderer Sprite(Transform parent, Vector3 position) {
            var go = Go("Sprite"); go.transform.SetParent(parent, false); go.transform.localPosition = position;
            var renderer = go.AddComponent<SpriteRenderer>(); renderer.sprite = MakeSprite(); renderer.sharedMaterial = Keep(new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"))); return renderer;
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
        [UnityTest] public IEnumerator StickerMatchesReferenceAndMembershipNeverResurrects() {
            var root = Go("Group"); root.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = 300;
            var a = Sprite(root.transform, new Vector3(-.5f,0,0)); var b = Sprite(root.transform, new Vector3(.5f,.2f,0));
            var old = ReferenceFixture.Add<Old.OutlineRenderer>(root,"RiseOn/Outline2D/OutlineRenderer"); var current = root.AddComponent<RendererOutlineGroup>();
            old.Color = current.Color = new Color(1,.95f,.87f,1); old.SortingOrder = current.SortingOrder = 10;
            old.WidthRange = current.WidthRange = new Vector2(.16f,.24f); old.OrthoRange = current.OrthoRange = new Vector2(3,10);
            old.ShadowDirection = current.ShadowDirection = new RiseOn.Utils.DirectionExt(300);
            old.ShadowEnabled = current.ShadowEnabled = true; old.ShadowColor = current.ShadowColor = new Color(0,0,0,.6f);
            old.ShadowDistanceRange = current.ShadowDistanceRange = new Vector2(.16f,.24f); old.ShadowSoftnessRange = current.ShadowSoftnessRange = new Vector2(.12f,.16f);
            current.enabled = false;
            foreach (var fast in new[] { false, true }) foreach (var light in new[] { false, true }) foreach (var zoom in new[] { 3f, 6.5f, 10f }) {
                camera.backgroundColor = light ? Color.white : new Color(.07f,.08f,.1f,1); camera.orthographicSize = zoom;
                var op = Old.OutlinePerformanceProfile.Default; op.Latency = Old.OutlineLatency.Immediate; op.Quality = fast ? Old.OutlineQuality.Fast : Old.OutlineQuality.Exact;
                old.Performance = op;
                var np = OutlinePerformanceProfile.Default; np.Latency = OutlineLatency.Immediate; np.Quality = fast ? OutlineQuality.Fast : OutlineQuality.Exact; current.Performance = np;
                current.enabled = false; old.enabled = true; old.SetTargets(new Renderer[] {a,b}); yield return null; yield return null;
                var label = (fast ? "fast" : "exact") + (light ? "-light-" : "-dark-") + zoom;
                var expected = Read("sticker-old-" + label);
                if (!light) Assert.Greater(System.Array.FindAll(expected,pixel=>pixel.r>200 && pixel.g>200 && pixel.b>180).Length,0,"Reference outline must contribute visible pixels.");
                old.enabled = false; current.enabled = true; current.SetTargets(new Renderer[] {a,b}); yield return null; yield return null;
                Equal(expected, Read("sticker-new-" + label), "sticker-" + label);
            }
            var asynchronous = OutlinePerformanceProfile.Default; asynchronous.Quality = OutlineQuality.Fast; current.Performance = asynchronous;
            current.SetTargets(new Renderer[] {a,b}); yield return null;
            current.SetTargets(Array.Empty<Renderer>()); yield return null; yield return null; yield return null; yield return null;
            var cleared = Read("membership-cleared"); current.enabled = false; yield return null; yield return null;
            Equal(cleared, Read("membership-disabled"), "clear-pending-generation");
            current.enabled = true; yield return null; yield return null;
            Equal(cleared, Read("membership-reenabled"), "empty-override-survives-enable");
        }
#if UNITY_EDITOR
        [UnityTest] public IEnumerator SpriteC1ImageGate() {
            var renderer = Sprite(null, Vector3.zero);
            renderer.sprite = MakeSprite(coverageArt: true);
            renderer.sharedMaterial = Keep(new Material(Shader.Find("RiseOn/Outline/SpriteInObject")));
            var outline = renderer.gameObject.AddComponent<RendererOutline>();
            outline.WidthRange = new Vector2(.08f, .12f);
            outline.SortingOrder = -1;
            outline.IndependentOrder = false;
            const OutlineInObjectGate.Combination Combination = OutlineInObjectGate.Combination.Sprite;
            foreach (var quality in new[] { OutlineQuality.Exact, OutlineQuality.Fast }) {
                var profile = OutlinePerformanceProfile.Default;
                profile.Latency = OutlineLatency.Immediate;
                profile.Quality = quality;
                outline.Performance = profile;
                outline.Invalidate();
                var passing = true;
                foreach (var offset in new[] { Vector3.zero, new Vector3(.017f, -.031f, 0) }) {
                    renderer.transform.position = offset;
                    var position = offset == Vector3.zero ? "" : "-offset";
                    foreach (var zoom in new[] { 3f, 6.5f, 10f }) {
                        camera.orthographicSize = zoom;
                        yield return CompareC1(Combination, quality, outline,
                            value => outline.Backend = value, () => outline.EffectiveBackend,
                            $"sprite-{quality}-{zoom}{position}", (passed, _) => passing &= passed, requireAuto: true);
                    }
                }
                if (HasRequiredC1Configuration) Assert.IsTrue(passing, "Sprite Auto must pass the image matrix.");
            }
        }

        [UnityTest] public IEnumerator SpriteAutoPreservesTheRingAcrossSlotBlockChanges() {
            if (!HasRequiredC1Configuration) Assert.Ignore("Requires the verified D3D11 Linear Sprite C1 configuration.");
            camera.backgroundColor = Color.clear;
            var renderer = Sprite(null, Vector3.zero);
            renderer.sprite = MakeSprite(coverageArt: true);
            renderer.sharedMaterial = Keep(new Material(Shader.Find("RiseOn/Outline/SpriteInObject")));
            var block = new MaterialPropertyBlock();
            block.SetFloat("_GameValue", 3);
            renderer.SetPropertyBlock(block);

            var outline = renderer.gameObject.AddComponent<RendererOutline>();
            outline.WidthRange = new Vector2(.08f, .12f);
            outline.SortingOrder = -1;
            outline.IndependentOrder = false;
            outline.Color = Color.red;
            var profile = OutlinePerformanceProfile.Default;
            profile.Latency = OutlineLatency.Immediate;
            outline.Performance = profile;

            yield return null;
            yield return null;
            var separate = Read("sprite-slot-separate");
            var coverage = Array.FindAll(separate, pixel => pixel.r > 0).Length;
            Assert.Greater(coverage, 0);
            outline.Backend = OutlineBackend.Auto;
            yield return null;
            yield return null;
            Assert.AreEqual(OutlineEffectiveBackend.InObject, outline.EffectiveBackend, outline.Reason);
            Assert.AreEqual(coverage, Array.FindAll(Read("sprite-slot-auto"), pixel => pixel.r > 0).Length);

            foreach (var tint in new[] { Color.white, Color.cyan }) {
                block.Clear();
                block.SetColor("_TintColor", tint);
                renderer.SetPropertyBlock(block, 0);
                yield return null;
                yield return null;
                Assert.AreEqual(OutlineEffectiveBackend.Separate, outline.EffectiveBackend, outline.Reason);
                StringAssert.Contains("material slot property block", outline.Reason);
                Equal(separate, Read($"sprite-slot-fallback-{tint.r}"), "A slot override keeps the Separate ring");
                renderer.GetPropertyBlock(block, 0);
                Assert.AreEqual(tint, block.GetColor("_TintColor"));
                Assert.IsFalse(block.HasProperty(Shader.PropertyToID("_OutlineActive")));
                renderer.GetPropertyBlock(block);
                Assert.AreEqual(3, block.GetFloat("_GameValue"));
                Assert.AreEqual(0, block.GetFloat("_OutlineActive"));
            }

            renderer.SetPropertyBlock(null, 0);
            yield return null;
            yield return null;
            Assert.AreEqual(OutlineEffectiveBackend.InObject, outline.EffectiveBackend, outline.Reason);
            Assert.AreEqual(coverage, Array.FindAll(Read("sprite-slot-removed"), pixel => pixel.r > 0).Length);

            outline.enabled = false;
            renderer.GetPropertyBlock(block);
            Assert.AreEqual(3, block.GetFloat("_GameValue"));
            Assert.AreEqual(0, block.GetFloat("_OutlineActive"));
            yield return null;
            Assert.AreEqual(0, Array.FindAll(Read("sprite-slot-disabled"), pixel => pixel.r > 0).Length);
        }

        [UnityTest] public IEnumerator SpriteAutoRechecksGeometryOnTheSameSprite() {
            if (!HasRequiredC1Configuration) Assert.Ignore("Requires the verified D3D11 Linear Sprite C1 configuration.");
            camera.backgroundColor = Color.clear;
            var renderer = Sprite(null, Vector3.zero);
            var art = MakeSprite(coverageArt: true);
            renderer.sprite = art;
            renderer.sharedMaterial = Keep(new Material(Shader.Find("RiseOn/Outline/SpriteInObject")));

            var outline = renderer.gameObject.AddComponent<RendererOutline>();
            outline.WidthRange = new Vector2(.08f, .12f);
            outline.SortingOrder = -1;
            outline.IndependentOrder = false;
            outline.Color = Color.red;
            var profile = OutlinePerformanceProfile.Default;
            profile.Latency = OutlineLatency.Immediate;
            profile.Frequency = OutlineFrequency.FrameInterval;
            profile.Frames = 1;
            outline.Performance = profile;
            outline.Backend = OutlineBackend.Auto;

            yield return null;
            yield return null;
            Assert.AreEqual(OutlineEffectiveBackend.InObject, outline.EffectiveBackend, outline.Reason);

            var texture = art.texture;
            var revision = texture.updateCount;
            // Only the CPU buffer changes. Restoring the quad must reuse the cached binary alpha result.
            var raw = texture.GetPixelData<Color32>(0);
            raw[42 * texture.width + 32] = new Color32(0, 0, 255, 127);
            var triangle = new[] { Vector2.zero, new Vector2(0, 64), new Vector2(64, 0) };
            var quad = new[] { triangle[0], triangle[1], triangle[2], new Vector2(64, 64) };
            var quadIndices = new ushort[] { 0, 1, 2, 2, 1, 3 };
            var cases = new[] {
                (label: "fixed-reach", vertices: quad, indices: new ushort[] { 0, 1, 2, 0, 1, 3 }, scale: 1f),
                (label: "scaled", vertices: triangle, indices: new ushort[] { 0, 1, 2 }, scale: 1.02f)
            };
            foreach (var geometry in cases) {
                art.OverrideGeometry(geometry.vertices, geometry.indices);
                renderer.transform.localScale = Vector3.one * geometry.scale;
                yield return null;
                yield return null;
                Assert.AreSame(art, renderer.sprite);
                Assert.AreEqual(revision, texture.updateCount);
                var autoBackend = outline.EffectiveBackend;
                var autoReason = outline.Reason;
                var actual = Read($"sprite-geometry-{geometry.label}-auto");

                outline.Backend = OutlineBackend.Separate;
                yield return null;
                yield return null;
                var expected = Read($"sprite-geometry-{geometry.label}-separate");
                Assert.Greater(Array.FindAll(expected, pixel => pixel.r > 0).Length, 0, "Separate must draw a visible ring.");
                Equal(expected, actual, $"sprite-geometry-{geometry.label}");
                Assert.AreEqual(OutlineEffectiveBackend.Separate, autoBackend, autoReason);
                StringAssert.Contains("FullRect sprite geometry", autoReason);

                outline.Backend = OutlineBackend.Auto;
                art.OverrideGeometry(quad, quadIndices);
                yield return null;
                yield return null;
                Assert.AreEqual(revision, texture.updateCount);
                Assert.AreEqual(OutlineEffectiveBackend.InObject, outline.EffectiveBackend, outline.Reason);
            }
        }

        [UnityTest] public IEnumerator AutoReevaluatesReachWithoutRescanningUnchangedStickerAndImageArt() {
            if (!HasRequiredC1Configuration) Assert.Ignore("Requires the verified D3D11 Linear C1 configuration.");
            var template = MakeSprite(coverageArt: true);
            var texture = Keep(new Texture2D(2048, 2048, TextureFormat.RGBA32, false));
            var rect = new Rect(16, 16, 64, 64);
            texture.SetPixels32(16, 16, 64, 64, template.texture.GetPixels32());
            texture.SetPixel(0, 0, new Color(1, 1, 1, .5f));
            texture.Apply();
            var art = Keep(UnityEngine.Sprite.Create(texture, rect, Vector2.one * .5f, 32, 0, SpriteMeshType.FullRect));

            var profile = OutlinePerformanceProfile.Default;
            profile.Latency = OutlineLatency.Immediate;
            var renderer = Sprite(null, Vector3.zero);
            renderer.sprite = art;
            renderer.sharedMaterial = Keep(new Material(Shader.Find("RiseOn/Outline/SpriteInObject")));
            var sticker = renderer.gameObject.AddComponent<RendererOutline>();
            sticker.WidthRange = new Vector2(.08f, .12f);
            sticker.SortingOrder = -1;
            sticker.IndependentOrder = false;
            sticker.Performance = profile;
            sticker.Backend = OutlineBackend.Auto;

            var canvas = Keep(new GameObject("C1 Canvas", typeof(RectTransform), typeof(Canvas))).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 2;
            var image = Keep(new GameObject("C1 Image", typeof(RectTransform), typeof(Image))).GetComponent<Image>();
            image.transform.SetParent(canvas.transform, false);
            image.sprite = art;
            image.rectTransform.sizeDelta = Vector2.one * 126;
            image.material = Keep(new Material(Shader.Find("RiseOn/Outline/GraphicInObject")));
            var graphic = image.gameObject.AddComponent<GraphicOutline>();
            graphic.Width = 4;
            graphic.IndependentOrder = false;
            graphic.Performance = profile;
            graphic.Backend = OutlineBackend.Auto;

            yield return WaitForLayout();
            Assert.AreEqual(OutlineEffectiveBackend.InObject, sticker.EffectiveBackend, sticker.Reason);
            Assert.AreEqual(OutlineEffectiveBackend.InObject, graphic.EffectiveBackend, graphic.Reason);

            // Edit CPU pixels without uploading. A new scan would see non-binary alpha, while the art revision is unchanged.
            var revision = texture.updateCount;
            var raw = texture.GetPixelData<Color32>(0);
            raw[32 * texture.width + 32] = new Color32(0, 0, 255, 127);
            Assert.AreEqual(revision, texture.updateCount);
            for (var step = 1; step <= 4; ++step) {
                renderer.transform.localScale = Vector3.one * (1 + step * .02f);
                image.rectTransform.sizeDelta = Vector2.one * (126 - 4 * step);
                sticker.WidthRange = new Vector2(.08f, .12f + step * .01f);
                graphic.Width = 4 + step * .1f;
                yield return WaitForLayout();
                Assert.AreEqual(OutlineEffectiveBackend.InObject, sticker.EffectiveBackend, sticker.Reason);
                Assert.AreEqual(OutlineEffectiveBackend.InObject, graphic.EffectiveBackend, graphic.Reason);
            }

            renderer.transform.localScale = Vector3.one * .2f;
            image.rectTransform.sizeDelta = Vector2.one * 20;
            yield return WaitForLayout();
            Assert.AreEqual(OutlineEffectiveBackend.Separate, sticker.EffectiveBackend);
            Assert.AreEqual(OutlineEffectiveBackend.Separate, graphic.EffectiveBackend);
            StringAssert.Contains("footprint", sticker.Reason);
            StringAssert.Contains("footprint", graphic.Reason);

            renderer.transform.localScale = Vector3.one;
            image.rectTransform.sizeDelta = Vector2.one * 126;
            yield return WaitForLayout();
            Assert.AreEqual(OutlineEffectiveBackend.InObject, sticker.EffectiveBackend, sticker.Reason);
            Assert.AreEqual(OutlineEffectiveBackend.InObject, graphic.EffectiveBackend, graphic.Reason);

            texture.SetPixel(32, 32, new Color32(0, 0, 255, 127));
            texture.Apply();
            yield return WaitForLayout();
            var uploadedRevision = texture.updateCount;
            texture.IncrementUpdateCount();
            Assert.AreNotEqual(revision, texture.updateCount);
            yield return WaitForLayout();
            Assert.AreEqual(OutlineEffectiveBackend.Separate, sticker.EffectiveBackend);
            Assert.AreEqual(OutlineEffectiveBackend.Separate, graphic.EffectiveBackend);
            StringAssert.Contains("binary source alpha", sticker.Reason);
            StringAssert.Contains("binary source alpha", graphic.Reason);

            texture.SetPixel(32, 32, new Color32(0, 0, 255, 255));
            texture.Apply();
            sticker.Invalidate();
            graphic.Invalidate();
            yield return WaitForLayout();
            Assert.AreEqual(OutlineEffectiveBackend.InObject, sticker.EffectiveBackend, sticker.Reason);
            Assert.AreEqual(OutlineEffectiveBackend.InObject, graphic.EffectiveBackend, graphic.Reason);
            File.WriteAllText(Path.Combine(Folder, "shared-art-reach.txt"),
                "A 64x64 rect on a 2048x2048 texture retained C1 for four scale, width and layout changes. "
                + "A larger reach used C2, a smaller reach restored C1, and explicit invalidation restored C1 after repairing alpha. "
                + $"Texture revision before CPU edit: {revision}; after SetPixel and Apply: {uploadedRevision}.");

            static IEnumerator WaitForLayout() {
                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return null;
            }
        }

        private static bool HasRequiredC1Configuration =>
            SystemInfo.graphicsDeviceType is GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace is ColorSpace.Linear;

        private IEnumerator CompareC1(OutlineInObjectGate.Combination combination, OutlineQuality quality, IOutline outline,
            Action<OutlineBackend> setBackend, Func<OutlineEffectiveBackend> effective, string label, Action<bool, int> report, bool requireAuto = false) {
            // Blue art on a transparent target has no red component. A red-only ring writes its visible alpha to red,
            // including any attenuation by the art or clipping, without inferring coverage from an opaque composite.
            var backgrounds = new[] { ("coverage", Color.clear), ("dark", new Color(.02f, .03f, .05f, 1)), ("light", Color.white) };
            var coverage = 0;
            var passing = true;
            var verified = OutlineInObjectGate.IsVerified(combination, quality);
            if (requireAuto && HasRequiredC1Configuration)
                Assert.IsTrue(verified, $"Auto must enable {combination} with {quality} on linear D3D11.");
            foreach (var (name, background) in backgrounds) {
                camera.backgroundColor = background;
                outline.Color = name == "coverage" ? Color.red : new Color(1, .85f, .2f, .8f);
                OutlineInObjectGate.candidateUnderTest = null;
                setBackend(OutlineBackend.Separate);
                yield return null; yield return null; yield return null;
                var separate = Read($"c1-{label}-{name}-separate");
                setBackend(OutlineBackend.Auto);
                yield return null; yield return null;
                Assert.AreEqual(verified ? OutlineEffectiveBackend.InObject : OutlineEffectiveBackend.Separate, effective());
                if (!verified && name == "coverage")
                    Equal(separate, Read($"c1-{label}-auto"), $"c1-{label}-fallback");

                if (!verified) {
                    OutlineInObjectGate.candidateUnderTest = (combination, quality);
                    yield return null; yield return null; yield return null;
                }
                Assert.AreEqual(OutlineEffectiveBackend.InObject, effective(), label);
                var candidate = Read($"c1-{label}-{name}-candidate");
                OutlineInObjectGate.candidateUnderTest = null;
                if (name == "coverage") {
                    var lost = 0;
                    var extra = 0;
                    for (var i = 0; i < separate.Length; i++) {
                        if (separate[i].r > 0) {
                            coverage++;
                            if (candidate[i].r == 0) lost++;
                        } else if (candidate[i].r > 0) extra++;
                    }
                    Assert.Greater(coverage, 0, label);
                    passing &= lost == 0 && extra == 0;
                    WriteGate($"{label},{name},pixels={coverage},lost={lost},extra={extra}");
                } else {
                    var max = Vector4IntDelta(separate, candidate);
                    passing &= Mathf.Max(max.x, max.y, max.z, max.w) <= 8;
                    WriteGate($"{label},{name},maxR={max.x},maxG={max.y},maxB={max.z},maxA={max.w}");
                }
            }
            WriteGate($"{label},pass={passing}");
            report(passing, coverage);

            static Vector4 Vector4IntDelta(Color32[] separate, Color32[] candidate) {
                var max = Vector4.zero;
                for (var i = 0; i < separate.Length; i++) {
                    var a = separate[i];
                    var b = candidate[i];
                    max.x = Mathf.Max(max.x, Mathf.Abs(a.r - b.r));
                    max.y = Mathf.Max(max.y, Mathf.Abs(a.g - b.g));
                    max.z = Mathf.Max(max.z, Mathf.Abs(a.b - b.b));
                    max.w = Mathf.Max(max.w, Mathf.Abs(a.a - b.a));
                }
                return max;
            }
        }

        private void WriteGate(string line) => File.AppendAllText(Path.Combine(Folder, "c1-gates.txt"), line + Environment.NewLine);
#endif

        [UnityTest] public IEnumerator UiMatchesReferenceAfterLayout() {
            var canvasGo = Keep(new GameObject("Canvas", typeof(RectTransform), typeof(Canvas))); var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 2;
            var imageGo = Keep(new GameObject("Image", typeof(RectTransform), typeof(Image))); imageGo.transform.SetParent(canvasGo.transform,false);
            var image = imageGo.GetComponent<Image>(); image.sprite = MakeSprite(); image.rectTransform.sizeDelta = new Vector2(180,180);
            var drawer = Keep(new GameObject("UI Group", typeof(RectTransform))); drawer.transform.SetParent(canvasGo.transform,false); drawer.transform.SetAsFirstSibling();
            var old = ReferenceFixture.Add<Old.OutlineGraphic>(drawer,"RiseOn/Outline2D/OutlineGraphic"); var current = drawer.AddComponent<GraphicOutlineGroup>(); current.enabled = false;
            var op = Old.OutlinePerformanceProfile.Default; op.Latency = Old.OutlineLatency.Immediate; old.Performance = op;
            var np = OutlinePerformanceProfile.Default; np.Latency = OutlineLatency.Immediate; current.Performance = np;
            old.Color = current.Color = Color.yellow; old.ShadowEnabled = current.ShadowEnabled = true;
            old.SetTargets(new[] {image}); Canvas.ForceUpdateCanvases(); yield return null; yield return null;
            var expected = Read("ui-old"); Assert.Greater(System.Array.FindAll(expected,pixel=>pixel.r>200 && pixel.g>200 && pixel.b<100).Length,0,"Reference UI outline must be visible."); old.enabled = false; current.enabled = true; current.SetTargets(new[] {image}); Canvas.ForceUpdateCanvases(); yield return null; yield return null;
            Equal(expected, Read("ui-new"), "ui-after-layout");
        }
#if UNITY_EDITOR
        [UnityTest] public IEnumerator UiC1ImageGateWithActualClipping() {
            var canvas = Keep(new GameObject("C1 Canvas", typeof(RectTransform), typeof(Canvas))).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 2;
            foreach (var quality in new[] { OutlineQuality.Exact, OutlineQuality.Fast }) {
                var unclipped = new Dictionary<float, int>();
                foreach (var context in new[] { "none", "mask", "rect", "both" }) {
                    var parent = Keep(new GameObject("Clip context", typeof(RectTransform))).GetComponent<RectTransform>();
                    parent.SetParent(canvas.transform, false);
                    var mask = parent;
                    if (context is "mask" or "both") {
                        mask = Keep(new GameObject("Stencil context", typeof(RectTransform))).GetComponent<RectTransform>();
                        mask.SetParent(parent, false);
                        mask.gameObject.AddComponent<Image>().color = Color.blue;
                        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                    }
                    if (context is "rect" or "both") parent.gameObject.AddComponent<RectMask2D>();
                    var image = Keep(new GameObject("C1 Image", typeof(RectTransform), typeof(Image))).GetComponent<Image>();
                    image.transform.SetParent(mask, false);
                    image.rectTransform.anchoredPosition = new Vector2(12.25f, -6.75f);
                    image.sprite = MakeSprite(coverageArt: true);
                    image.material = Keep(new Material(Shader.Find("RiseOn/Outline/GraphicInObject")));
                    var outline = image.gameObject.AddComponent<GraphicOutline>();
                    outline.Width = 4;
                    outline.IndependentOrder = false;
                    var profile = OutlinePerformanceProfile.Default;
                    profile.Latency = OutlineLatency.Immediate;
                    profile.Quality = quality;
                    outline.Performance = profile;
                    var expected = OutlineInObjectGate.Combination.Graphic;
                    if (context is "mask" or "both") expected |= OutlineInObjectGate.Combination.Stencil;
                    if (context is "rect" or "both") expected |= OutlineInObjectGate.Combination.RectClip;
                    var passing = true;
                    foreach (var size in new[] { 72f, 126f, 180f }) {
                        parent.sizeDelta = new Vector2(size * .63f, size);
                        mask.sizeDelta = new Vector2(size, size * .63f);
                        if (mask == parent) parent.sizeDelta = new Vector2(size * .63f, size);
                        image.rectTransform.sizeDelta = Vector2.one * size;
                        Canvas.ForceUpdateCanvases();
                        outline.Invalidate();
                        Assert.AreEqual(expected, OutlineGraphicGate.GetCombination(image));
                        yield return CompareC1(expected, quality, outline,
                            value => outline.Backend = value, () => outline.EffectiveBackend, $"ui-{context}-{quality}-{size}",
                            (passed, coverage) => {
                                passing &= passed;
                                if (context is "none") unclipped.Add(size, coverage);
                                else Assert.Less(coverage, unclipped[size], $"{context} must clip the actual Separate footprint.");
                            }, requireAuto: context is "none");
                    }
                    if (context is "none" && HasRequiredC1Configuration || OutlineInObjectGate.IsVerified(expected, quality))
                        Assert.IsTrue(passing, $"C1 must pass the image matrix for {context}.");
                    parent.gameObject.SetActive(false);
                }
            }
        }
#endif

        [UnityTest] public IEnumerator ViewProjectionIgnoresDrawerTransformAndTwoOwnersSurvive() {
            var mesh=Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));mesh.transform.rotation=Quaternion.Euler(25,35,10);mesh.GetComponent<Renderer>().sharedMaterial=Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")) {color=new Color(.1f,.3f,.5f,1)});
            var drawer=Go("View owners");var first=drawer.AddComponent<RendererOutlineGroup>();var second=drawer.AddComponent<RendererOutlineGroup>();
            foreach(var outline in new[]{first,second}) {outline.Projection=OutlineProjection.ViewCamera;outline.ViewCamera=camera;outline.Color=Color.white;var profile=OutlinePerformanceProfile.Default;profile.Latency=OutlineLatency.Immediate;outline.Performance=profile;outline.SetTargets(new[]{mesh.GetComponent<Renderer>()});}
            second.enabled=false;yield return null;yield return null;var expected=Read("view-owner-identity"); Assert.Greater(System.Array.FindAll(expected,pixel=>pixel.r>230 && pixel.g>230 && pixel.b>230).Length,0,"ViewCamera outline must be visible.");
            drawer.transform.SetPositionAndRotation(new Vector3(6,7,8),Quaternion.Euler(20,70,30));drawer.transform.localScale=new Vector3(-2,.4f,0);
            yield return null;yield return null;Equal(expected,Read("view-owner-arbitrary-trs"),"view-owner-transform-independent");
            first.enabled=false;second.enabled=true;yield return null;yield return null;Equal(expected,Read("view-second-owner"),"independent-output-ownership");
        }
        [UnityTest] public IEnumerator ViewCameraAsyncSurvivesPanRotateAndClearsMembership() {
            var mesh = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            mesh.transform.rotation = Quaternion.Euler(25, 35, 10);
            var renderer = mesh.GetComponent<Renderer>();
            renderer.sharedMaterial = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.blue });
            var outline = Go("Moving ViewCamera owner").AddComponent<RendererOutlineGroup>();
            outline.Projection = OutlineProjection.ViewCamera;
            outline.ViewCamera = camera;
            var drawing = outline.GetComponentInChildren<SpriteRenderer>();

            foreach (var quality in new[] { OutlineQuality.Exact, OutlineQuality.Fast }) {
                var profile = OutlinePerformanceProfile.Default;
                profile.Quality = quality;
                profile.Latency = OutlineLatency.Async;
                outline.Performance = profile;
                camera.transform.SetPositionAndRotation(new Vector3(0, 0, -10), Quaternion.identity);
                outline.SetTargets(new[] { renderer });
                for (var frame = 0; frame < 60 && !drawing.enabled; frame++) yield return null;
                Assert.IsTrue(drawing.enabled, outline.StatusReason);
                Assert.AreEqual(quality, outline.EffectiveQuality);
                for (var frame = 0; frame < 24; frame++) {
                    camera.transform.position += Vector3.right * .018f;
                    camera.orthographicSize = 3 + frame * .02f;
                    yield return null;
                    Assert.IsTrue(drawing.enabled, "Pan and zoom must keep the current orthographic field.");
                    Assert.AreEqual(OutlineStatus.Ready, outline.Status);
                }
                Read("view-camera-pan-" + quality);

                outline.SetTargets(new[] { renderer });
                Assert.IsFalse(drawing.enabled, "Changing the target generation clears the previous output immediately.");
                var firstVisible = -1;
                var uploaded = 0;
                for (var frame = 0; frame < 48; frame++) {
                    camera.transform.rotation = Quaternion.Euler(0, frame * .25f, 0);
                    yield return null;
                    if (drawing.enabled && firstVisible < 0) firstVisible = frame;
                    if (firstVisible < 0) continue;
                    Assert.IsTrue(drawing.enabled, "An in-flight rotation update must keep the last completed field.");
                    if (outline.Status is OutlineStatus.Ready) uploaded++;
                }
                File.AppendAllText(Path.Combine(Folder, "view-camera-motion.txt"),
                    $"{quality}: pan=24/24; rotateFirstVisible={firstVisible}; rotateReadyFrames={uploaded}{Environment.NewLine}");
                Assert.GreaterOrEqual(firstVisible, 0, "Continuous rotation must allow the in-flight field to land.");
                Assert.Greater(uploaded, 1, "The newest view must keep refreshing during rotation.");
                Read("view-camera-rotate-" + quality);

                outline.SetTargets(Array.Empty<Renderer>());
                Assert.IsFalse(drawing.enabled);
                for (var frame = 0; frame < 12; frame++) {
                    yield return null;
                    Assert.IsFalse(drawing.enabled, "An older capture must never reappear after clearing membership.");
                }
                Assert.AreEqual(OutlineStatus.NoTargets, outline.Status);
            }
        }

        [UnityTest] public IEnumerator UiSeparateOutputStaysInTheOwnersLayoutAndMaskContext() {
            var canvas = Keep(new GameObject("Layout canvas", typeof(RectTransform), typeof(Canvas)));
            var row = Keep(new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(RectMask2D)));
            row.transform.SetParent(canvas.transform, false);
            var image = Keep(new GameObject("Image", typeof(RectTransform), typeof(Image)));
            image.transform.SetParent(row.transform, false);
            var outline = image.AddComponent<GraphicOutline>();
            outline.Backend = OutlineBackend.Separate;
            outline.IndependentOrder = false;
            yield return null;
            yield return null;
            var output = image.GetComponentInChildren<OutlineCanvasGraphic>();
            Assert.IsNotNull(output);
            Assert.AreSame(image.transform, output.transform.parent);
            Assert.AreEqual(1, row.transform.childCount);
            Assert.IsTrue(output.ignoreLayout);
            Assert.AreSame(output.GetComponentInParent<RectMask2D>(), image.GetComponentInParent<RectMask2D>());
            File.WriteAllText(Path.Combine(Folder, "ui-output-hierarchy.txt"),
                $"Parent={output.transform.parent.name}; RowChildren={row.transform.childCount}; IgnoreLayout={output.ignoreLayout}");
        }

        [UnityTest] public IEnumerator DepthGroupsRoiCacheAndSourceClear() {
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D") {
                var target = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
                var outline = target.AddComponent<Outline3D>();
                Assert.IsFalse(camera.TryGetComponent<UniversalAdditionalCameraData>(out _));
                yield return null; yield return null;
                Assert.AreEqual(OutlineStatus.Unsupported, outline.Status, outline.Reason);
                StringAssert.Contains("Renderer2D", outline.Reason);
                yield break;
            }
            var a = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube)); a.name = "Near target"; a.transform.position = new Vector3(-.3f,.6f,0); a.transform.localScale = new Vector3(1.8f,1.5f,1);
            var b = Keep(GameObject.CreatePrimitive(PrimitiveType.Sphere)); b.name = "Far target"; b.transform.position = new Vector3(.7f,.2f,.5f);
            var occluder = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube)); occluder.name = "Opaque tray"; occluder.transform.position = new Vector3(.8f,0,-1); occluder.transform.localScale = new Vector3(.7f,2.1f,.3f);
            foreach (var renderer in new[] {a.GetComponent<Renderer>(), b.GetComponent<Renderer>(), occluder.GetComponent<Renderer>()}) renderer.sharedMaterial = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.2f,.45f,.6f,1) });
            var fish = Resources.LoadAll<Mesh>("Fish/Puffer");
            if (fish.Length > 0) {
                var selected = fish[0]; foreach (var candidate in fish) if (candidate.vertexCount > selected.vertexCount) selected = candidate;
                b.GetComponent<MeshFilter>().sharedMesh = selected;
                var extent=selected.bounds.size; b.transform.localScale=Vector3.one*(1.5f/Mathf.Max(extent.x,extent.y,extent.z));
            }
            var group = Go("Depth group").AddComponent<Outline3DGroup>(); group.Color = Color.white; group.Width = 2.88f; group.SetTargets(new[] {a.GetComponent<Renderer>(),b.GetComponent<Renderer>()});
            a.transform.SetPositionAndRotation(new Vector3(-1, .8f, -1), Quaternion.Euler(15,30,10));
            yield return null; yield return null;
            var sloped = Read("3d-sloped-disk-coverage");
            Assert.Greater(Array.FindAll(sloped, pixel => pixel.r > 230 && pixel.g > 230 && pixel.b > 230).Length, 100,
                "A sloped target must keep an opaque inner ring when depth-valid seeds also lie on the antialias fringe.");
            a.transform.position = new Vector3(-.3f, .6f, 0);
            foreach (var ortho in new[] {true,false}) foreach (var light in new[] {false,true}) foreach (var yaw in new[] {0f,45f,90f}) {
                camera.orthographic = ortho; camera.fieldOfView = 35; camera.backgroundColor = light ? Color.white : Color.black;
                a.transform.rotation = Quaternion.Euler(20,yaw,0); yield return null; yield return null;
                Assert.AreEqual(OutlineStatus.Ready, group.Status, group.Reason);
                var label = (ortho ? "ortho" : "perspective") + (light ? "-light-" : "-dark-") + yaw;
                group.ConservativeRoi = false; group.CacheMode = OutlineCacheMode.EveryRender; yield return null; yield return null;
                var baseline = Read("3d-full-"+label);
                Assert.AreEqual(0,Array.FindAll(baseline,pixel=>pixel.a!=255).Length,"Opaque camera output alpha must remain one.");
                if (!light && System.Array.FindAll(baseline,pixel=>pixel.r>230 && pixel.g>230 && pixel.b>230).Length==0) {
                    group.Visibility=OutlineVisibility.AlwaysVisible;yield return null;yield return null;Read("3d-diagnostic-xray-"+label);group.Visibility=OutlineVisibility.Visible;
                    Assert.Fail("3D outline must be visible; xray diagnostic saved.");
                }
                group.ConservativeRoi = true; group.CacheMode = OutlineCacheMode.Static; yield return null; yield return null;
                Equal(baseline, Read("3d-roi-cache-"+label), "roi-cache-"+label);
                group.ConservativeRoi = false; group.CacheMode = OutlineCacheMode.EveryRender;
            }
            camera.backgroundColor = Color.black;
            var skinned = Go("Represented Skinned").AddComponent<SkinnedMeshRenderer>();
            group.SetTargets(new Renderer[] { skinned });
            using var source = new Source(a.GetComponent<MeshFilter>().sharedMesh, a.transform.localToWorldMatrix, skinned);
            LogAssert.Expect(LogType.Warning, "Outline: a source Represents a renderer in this group; the renderer is skipped.");
            group.Add(source);
            yield return null; yield return null;
            Assert.AreEqual(OutlineStatus.Ready, group.Status, group.Reason);
            var proxyPixels = Read("3d-source-instance");
            Assert.Greater(Array.FindAll(proxyPixels, p => p.r > 230 && p.g > 230 && p.b > 230).Length, 20);
            source.Empty = true; ++source.Revision;
            yield return null; yield return null;
            Assert.AreEqual(OutlineStatus.NotVisible, group.Status, group.Reason);
            var empty = Read("3d-source-empty");
            Assert.AreEqual(0, Array.FindAll(empty, p => p.r > 230 && p.g > 230 && p.b > 230).Length);
            group.enabled = false; yield return null; yield return null;
            Equal(empty,Read("3d-source-disabled"),"source-empty-clears-next-render");
        }
        [UnityTest] public IEnumerator DepthR2IsOrderIndependentAcrossMsaaAndRenderScale() {
            if (Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D") Assert.Ignore("Outline3D is unsupported on Renderer2D.");
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;Assert.IsNotNull(pipeline);
            var oldScale=pipeline.renderScale;var oldMsaa=pipeline.msaaSampleCount;
            var near=Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));near.transform.position=new Vector3(-.2f,.4f,0);near.transform.localScale=new Vector3(2,1.5f,1);
            var far=Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));far.transform.position=new Vector3(.7f,.15f,.8f);far.transform.rotation=Quaternion.Euler(0,30,15);
            var tray=Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));tray.transform.position=new Vector3(.65f,-.2f,-1);tray.transform.localScale=new Vector3(.65f,1.8f,.4f);
            foreach(var renderer in new[]{near.GetComponent<Renderer>(),far.GetComponent<Renderer>(),tray.GetComponent<Renderer>()})renderer.sharedMaterial=Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=new Color(.15f,.3f,.45f,1)});
            var group=Go("R2 group").AddComponent<Outline3DGroup>();group.Color=Color.white;group.Width=2.88f;group.DepthBias=.001f;
            try {
                foreach(var msaa in new[]{1,2,4})foreach(var scale in new[]{.5f,1f})foreach(var ortho in new[]{true,false}) {
                    pipeline.msaaSampleCount=msaa;pipeline.renderScale=scale;camera.allowMSAA=true;camera.orthographic=ortho;camera.nearClipPlane=.03f;camera.farClipPlane=1000;camera.backgroundColor=Color.black;
                    camera.targetTexture=null;output.Release();output.antiAliasing=msaa;output.Create();camera.targetTexture=output;
                    group.SetTargets(new[]{near.GetComponent<Renderer>(),far.GetComponent<Renderer>()});yield return null;yield return null;yield return null;
                    Assert.AreEqual(OutlineStatus.Ready,group.Status,group.Reason);
                    var label="r2-msaa"+msaa+"-scale"+scale+(ortho?"-ortho":"-perspective");
                    var expected=Read(label+"-near-first");Assert.Greater(System.Array.FindAll(expected,pixel=>pixel.r>230&&pixel.g>230&&pixel.b>230).Length,0,"R2 outline must be visible.");
                    group.SetTargets(new[]{far.GetComponent<Renderer>(),near.GetComponent<Renderer>()});yield return null;yield return null;
                    Equal(expected,Read(label+"-far-first"),label+"-nearest-depth-order");
                    var bounds=tray.GetComponent<Renderer>().bounds;
                    var min=camera.WorldToViewportPoint(new Vector3(bounds.min.x,bounds.min.y,bounds.min.z));var max=camera.WorldToViewportPoint(new Vector3(bounds.max.x,bounds.max.y,bounds.min.z));
                    var leaks=0;
                    for(var y=Mathf.CeilToInt(min.y*512)+2;y<Mathf.FloorToInt(max.y*512)-2;++y)for(var x=Mathf.CeilToInt(min.x*512)+2;x<Mathf.FloorToInt(max.x*512)-2;++x) {
                        if(x<0||x>=512||y<0||y>=512)continue;var pixel=expected[y*512+x];if(pixel.r>230&&pixel.g>230&&pixel.b>230)++leaks;
                    }
                    Assert.AreEqual(0,leaks,label+" outline leaked into the opaque tray.");
                    File.AppendAllText(Path.Combine(Folder,"r2-config.txt"),label+": "+group.Reason+"; trayLeaks="+leaks+"\n");
                }
                pipeline.msaaSampleCount=2;pipeline.renderScale=1;camera.orthographic=true;camera.targetTexture=null;output.Release();output.width=1080;output.height=2400;output.antiAliasing=2;output.Create();camera.targetTexture=output;
                group.Width=2.88f;yield return null;yield return null;yield return null;Read("r2-output-1080x2400-width2.88-msaa2");Assert.AreEqual(OutlineStatus.Ready,group.Status);
                File.AppendAllText(Path.Combine(Folder,"r2-config.txt"),"1080x2400 output width 2.88: "+group.Reason+"\n");
                camera.targetTexture=null;output.Release();output.width=512;output.height=512;output.antiAliasing=1;output.Create();camera.targetTexture=output;
                group.Width=12;group.Visibility=OutlineVisibility.Visible;yield return null;yield return null;Read("r2-wide-jfa-visible");
                group.Visibility=OutlineVisibility.AlwaysVisible;yield return null;yield return null;Read("r2-wide-jfa-xray");
            } finally {pipeline.renderScale=oldScale;pipeline.msaaSampleCount=oldMsaa;}
        }
        [UnityTest] public IEnumerator DepthLifecycleResizeAndOverlayHud() {
            if(Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER")=="2D") Assert.Ignore("3D requires Universal Renderer.");
            var target=Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));var renderer=target.GetComponent<Renderer>();renderer.sharedMaterial=Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=new Color(.1f,.3f,.5f,1)});
            var group=Go("Lifecycle group").AddComponent<Outline3DGroup>();group.Camera=camera;group.Color=Color.white;group.Width=4;group.SetTargets(new[]{renderer});
            yield return null;yield return null;var original=Read("lifecycle-visible");Assert.Greater(Array.FindAll(original,p=>p.r>230&&p.g>230&&p.b>230).Length,0);
            renderer.enabled=false;yield return null;yield return null;var hidden=Read("lifecycle-renderer-hidden");Assert.AreEqual(0,Array.FindAll(hidden,p=>p.r>230&&p.g>230&&p.b>230).Length);
            renderer.enabled=true;target.transform.rotation=Quaternion.Euler(20,30,15);target.transform.localScale=new Vector3(1.4f,.8f,1);
            yield return null;yield return null;Assert.AreEqual(OutlineStatus.Ready,group.Status);Read("lifecycle-rotated-scaled");
            var sphere=Keep(GameObject.CreatePrimitive(PrimitiveType.Sphere));sphere.SetActive(false);target.GetComponent<MeshFilter>().sharedMesh=sphere.GetComponent<MeshFilter>().sharedMesh;
            yield return null;yield return null;Read("lifecycle-mesh-swapped");
            camera.targetTexture=null;output.Release();output.width=640;output.height=384;output.Create();camera.targetTexture=output;yield return null;yield return null;Assert.AreEqual(OutlineStatus.Ready,group.Status);Read("lifecycle-resized-640x384");
            var otherCamera = Go("Second base camera").AddComponent<Camera>();
            otherCamera.CopyFrom(camera);
            otherCamera.transform.SetPositionAndRotation(new Vector3(4, 2, -10), Quaternion.identity);
            otherCamera.transform.LookAt(Vector3.zero);
            otherCamera.depth = camera.depth + 1;
            var otherOutput = Keep(new RenderTexture(401, 257, 24, RenderTextureFormat.ARGB32));
            otherCamera.targetTexture = otherOutput;
            group.CacheMode = OutlineCacheMode.Static;
            yield return null; yield return null;
            var mainWithSecond = Read("lifecycle-main-camera-with-second");
            Assert.Greater(Array.FindAll(mainWithSecond, p => p.r > 230 && p.g > 230 && p.b > 230).Length, 20);
            var mainOutput = output;
            output = otherOutput;
            var otherUnbound = Read("lifecycle-second-camera-unbound");
            Assert.AreEqual(0, Array.FindAll(otherUnbound, p => p.r > 230 && p.g > 230 && p.b > 230).Length);
            group.Camera = otherCamera;
            yield return null; yield return null;
            var otherBound = Read("lifecycle-second-camera-bound");
            Assert.Greater(Array.FindAll(otherBound, p => p.r > 230 && p.g > 230 && p.b > 230).Length, 20);
            output = mainOutput;
            var mainUnbound = Read("lifecycle-main-camera-unbound");
            Assert.AreEqual(0, Array.FindAll(mainUnbound, p => p.r > 230 && p.g > 230 && p.b > 230).Length);
            otherCamera.enabled = false;
            group.Camera = camera;
            group.CacheMode = OutlineCacheMode.EveryRender;
            var hudCamera=Go("Overlay HUD camera").AddComponent<Camera>();hudCamera.cullingMask=1<<5;hudCamera.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);hudCamera.orthographic=true;hudCamera.orthographicSize=camera.orthographicSize;hudCamera.targetTexture=output;hudCamera.aspect=camera.aspect;
            var additional=hudCamera.GetUniversalAdditionalCameraData();additional.renderType=CameraRenderType.Overlay;camera.GetUniversalAdditionalCameraData().cameraStack.Add(hudCamera);
            var canvasGo=Keep(new GameObject("HUD",typeof(RectTransform),typeof(Canvas)));canvasGo.layer=5;var canvas=canvasGo.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=hudCamera;canvas.planeDistance=1;
            var panel=Keep(new GameObject("HUD panel",typeof(RectTransform),typeof(Image)));panel.layer=5;panel.transform.SetParent(canvasGo.transform,false);panel.GetComponent<RectTransform>().sizeDelta=new Vector2(140,100);panel.GetComponent<RectTransform>().anchoredPosition=new Vector2(80,0);panel.GetComponent<Image>().color=Color.magenta;
            group.enabled=false;Canvas.ForceUpdateCanvases();yield return null;yield return null;var hud=Read("stack-hud-baseline");File.WriteAllText(Path.Combine(Folder,"stack-hud-metrics.txt"),"base="+camera.pixelRect+"; overlay="+hudCamera.pixelRect+"; canvas="+canvasGo.GetComponent<RectTransform>().rect+"; panel="+panel.GetComponent<RectTransform>().rect);group.enabled=true;group.Visibility=OutlineVisibility.AlwaysVisible;group.Width=20;yield return null;yield return null;var outlined=Read("stack-hud-outline");
            var checkedPixels=0;for(var i=0;i<hud.Length;++i)if(hud[i].r>245&&hud[i].b>245&&hud[i].g<10){Assert.AreEqual(hud[i],outlined[i],"HUD must remain above the base-camera outline.");++checkedPixels;}Assert.Greater(checkedPixels,100);
            camera.GetUniversalAdditionalCameraData().cameraStack.Clear();UnityEngine.Object.Destroy(target);yield return null;yield return null;Assert.AreEqual(OutlineStatus.NoTargets,group.Status);Read("lifecycle-destroy-cleared");
        }
        [UnityTest] public IEnumerator IsolatedRoiCachePassTimingsAndOwnerRelease() {
            if(Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER")=="2D") Assert.Ignore("3D requires Universal Renderer.");
            var target=Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));target.GetComponent<Renderer>().sharedMaterial=Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            var group=Go("Timing group").AddComponent<Outline3DGroup>();group.Camera=camera;group.Width=2.88f;group.SetTargets(new[]{target.GetComponent<Renderer>()});
            OutlineFeature.maskTiming.enableRecording=true;OutlineFeature.compositeTiming.enableRecording=true;
            try {
                foreach(var mode in new[]{"full","roi","static","revision"}) {
                    group.ConservativeRoi=mode!="full";group.CacheMode=mode=="static"?OutlineCacheMode.Static:mode=="revision"?OutlineCacheMode.ExplicitRevision:OutlineCacheMode.EveryRender;
                    for(var i=0;i<30;++i)yield return null;
                    double maskGpu=0,compositeGpu=0,maskCpu=0,compositeCpu=0;var maskSamples=0;var compositeSamples=0;
                    for(var i=0;i<60;++i) {yield return null;maskGpu+=OutlineFeature.maskTiming.gpuElapsedTime;compositeGpu+=OutlineFeature.compositeTiming.gpuElapsedTime;maskCpu+=OutlineFeature.maskTiming.cpuElapsedTime;compositeCpu+=OutlineFeature.compositeTiming.cpuElapsedTime;maskSamples+=OutlineFeature.maskTiming.gpuSampleCount;compositeSamples+=OutlineFeature.compositeTiming.gpuSampleCount;}
                    File.AppendAllText(Path.Combine(Folder,"isolated-pass-timings.csv"),mode+","+SystemInfo.graphicsDeviceName+",512,512,60,"+maskGpu/60+","+compositeGpu/60+","+maskCpu/60+","+compositeCpu/60+","+maskSamples+","+compositeSamples+"\n");
                    Assert.Greater(compositeSamples,0,"GPU pass recorder must provide real samples.");
                }
                for(var cycle=0;cycle<20;++cycle) {group.enabled=false;yield return null;group.enabled=true;yield return null;}
                group.Dispose();yield return null;yield return null;yield return null;
                var held=0;long bytes=0;foreach(var rt in Resources.FindObjectsOfTypeAll<RenderTexture>())if(rt.name=="Outline3D cached mask"||rt.name=="Outline3D cached depth"){++held;bytes+=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(rt);}
                File.WriteAllText(Path.Combine(Folder,"cache-release.txt"),"cycles=20; remainingOwnedTextures="+held+"; bytes="+bytes);Assert.AreEqual(0,held,"Disposed owners must release all persistent cache textures.");
            } finally {OutlineFeature.maskTiming.enableRecording=false;OutlineFeature.compositeTiming.enableRecording=false;}
        }
        private sealed class Source : IOutline3DSource {
            private readonly Mesh mesh; private readonly Matrix4x4 matrix;
            internal bool Empty; internal ulong Revision;
            internal Source(Mesh mesh, Matrix4x4 matrix, Renderer represented) {
                this.mesh = mesh;
                this.matrix = matrix;
                Represents = new[] { represented };
            }
            public IEnumerable<Renderer> Represents { get; }
            public void GetSnapshot(List<Outline3DElement> elements,out ulong revision,out Bounds? bounds) { if (!Empty) elements.Add(new Outline3DElement(mesh,0,matrix)); revision=Revision;bounds=null; }
            public void Dispose() { Empty=true; }
        }
    }
}