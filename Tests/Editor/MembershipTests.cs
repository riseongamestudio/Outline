using System;
using System.Collections.Generic;
using NUnit.Framework;
using RiseOn.Outline.Editor;
using UnityEngine;
using UnityEngine.TestTools;
namespace RiseOn.Outline.Tests {
    public class MembershipTests {
        private readonly List<GameObject> objects = new();
        private MeshRenderer Make(string name) {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); objects.Add(go); return go.GetComponent<MeshRenderer>();
        }
        [TearDown] public void Cleanup() { foreach (var go in objects) if (go != null) UnityEngine.Object.DestroyImmediate(go); objects.Clear(); }

        [Test] public void DefaultsOverrideResetFlagsAndToggle() {
            var a = Make("A"); var b = Make("B"); var c = Make("C");
            var defaults = new Renderer[] { a, b }; var members = new OutlineTargets<Renderer>();
            members.Scan(defaults); CollectionAssert.AreEqual(defaults, members.Effective);
            members.SetEnabled(b, false, defaults, a); members.Scan(defaults); CollectionAssert.AreEqual(new[] { a }, members.Effective);
            members.Set(new[] { c }); members.Scan(defaults); CollectionAssert.AreEqual(new[] { c }, members.Effective);
            members.Set(Array.Empty<Renderer>()); members.Scan(defaults); Assert.IsEmpty(members.Effective);
            members.UseDefaults(); members.Scan(defaults); CollectionAssert.AreEqual(defaults, members.Effective);
            Assert.IsTrue(a.enabled && b.enabled);
        }
        [Test] public void SetSnapshotsEnumerableAndAlwaysAdvancesGeneration() {
            var a = Make("A"); var list = new List<Renderer> { a, a, null }; var members = new OutlineTargets<Renderer>();
            members.Set(list); list.Clear(); members.Scan(null); Assert.AreEqual(1, members.Effective.Count);
            var generation = members.Generation; members.Set(new[] { a }); Assert.Greater(members.Generation, generation);
            members.Set(null); members.Scan(new[] { a }); Assert.IsEmpty(members.Effective);
        }
        [Test] public void VisibilityDestroyAndMultipleOwnersAreIndependent() {
            var a = Make("A"); var one = new OutlineTargets<Renderer>(); var two = new OutlineTargets<Renderer>();
            one.Set(new[] { a }); two.Set(new[] { a }); one.Scan(null); two.Scan(null);
            one.Remove(a, null); one.Scan(null); Assert.IsEmpty(one.Effective); Assert.AreEqual(1, two.Effective.Count);
            a.enabled = false; Assert.IsTrue(two.Scan(null)); Assert.IsFalse(OutlineTargets<Renderer>.Active(a));
            a.enabled = true; Assert.IsTrue(two.Scan(null));
            UnityEngine.Object.DestroyImmediate(a.gameObject); Assert.IsTrue(two.Scan(null)); Assert.IsEmpty(two.Effective);
        }
        [Test] public void UnknownSetEnabledDoesNotAdd() {
            var a = Make("A"); var members = new OutlineTargets<Renderer>();
            LogAssert.Expect(LogType.Warning, "Outline: SetEnabled ignored a target outside this group.");
            Assert.IsFalse(members.SetEnabled(a, true, Array.Empty<Renderer>(), a)); members.Scan(null); Assert.IsEmpty(members.Effective);
            Assert.IsFalse(members.SetEnabled(a, true, null, a));
        }
        [Test] public void SpriteChangesInvalidateButRigidTransformDoesNot() {
            var go = new GameObject("sprite", typeof(SpriteRenderer)); objects.Add(go); var sprite = go.GetComponent<SpriteRenderer>();
            var texture = Texture2D.whiteTexture; var art = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
            sprite.sprite = art; var members = new OutlineTargets<Renderer>(); members.Set(new[] { sprite }); members.Scan(null);
            go.transform.position = Vector3.one; Assert.IsFalse(members.Scan(null));
            sprite.flipX = true; Assert.IsTrue(members.Scan(null)); sprite.sprite = null; Assert.IsTrue(members.Scan(null));
            UnityEngine.Object.DestroyImmediate(art);
        }
        [Test] public void SelfInterfacesHaveNoSetTargets() {
            Assert.IsNull(typeof(RendererOutline).GetMethod("SetTargets"));
            Assert.IsNull(typeof(GraphicOutline).GetMethod("SetTargets"));
            Assert.IsNull(typeof(Outline3D).GetMethod("SetTargets"));
            Assert.IsNotNull(typeof(IRendererOutlineGroup).GetMethod("SetTargets"));
        }
        [Test] public void SourceEmptySnapshotRepresentsAndOwnership() {
            var target = Make("proxy"); var cameraGo = new GameObject("camera", typeof(Camera)); objects.Add(cameraGo);
            var oneGo = new GameObject("one"); var twoGo = new GameObject("two"); objects.Add(oneGo); objects.Add(twoGo);
            var one = oneGo.AddComponent<Outline3DGroup>(); var two = twoGo.AddComponent<Outline3DGroup>();
            var source = new Source(); one.Add(source); two.Add(source);
            Assert.IsEmpty(one.Snapshot(cameraGo.GetComponent<Camera>(), out _, out _));
            one.Dispose(); one.Dispose(); Assert.IsFalse(source.Disposed);
            Assert.IsEmpty(two.Snapshot(cameraGo.GetComponent<Camera>(), out _, out _));
        }
        [Test] public void ConservativeRoiFallsBackAtNearPlaneAndUnknownBounds() {
            var go = new GameObject("roi camera", typeof(Camera)); objects.Add(go); var camera = go.GetComponent<Camera>();
            camera.transform.position = new Vector3(0,0,-10); camera.orthographic = true; camera.orthographicSize = 3; camera.aspect = 1;
            var full = new Rect(0,0,512,512);
            Assert.AreEqual(full, OutlineRoi.Conservative(camera,null,512,512,3));
            Assert.AreEqual(full, OutlineRoi.Conservative(camera,new Bounds(new Vector3(0,0,-9.8f),Vector3.one),512,512,3));
            var cropped = OutlineRoi.Conservative(camera,new Bounds(Vector3.zero,Vector3.one),512,512,3);
            Assert.Less(cropped.width,512); Assert.Greater(cropped.width,80);
            Assert.IsTrue(cropped.Contains(new Vector2(256,256)));
        }
        [TestCase(5.184f)]
        [TestCase(8f)]
        [TestCase(8.001f)]
        public void JumpWorkClosureMatchesUnboundedPropagation(float radius) {
            const int width = 63, height = 47;
            var random = new System.Random(173);
            var mask = new bool[width, height];
            for (var y = 0; y < height; ++y) for (var x = 0; x < width; ++x) mask[x, y] = random.Next(11) == 0;
            foreach (var output in new[] {new Rect(24, 18, 7, 5), new Rect(0, 0, 4, 6), new Rect(width - 6, height - 3, 6, 3)}) {
                var work = OutlineRoi.Expand(output, OutlineRoi.JumpHalo(radius, width, height), width, height);
                var reference = PropagateSeeds(mask, new Rect(0, 0, width, height), OutlineRoi.FirstJump(radius, width, height));
                var bounded = PropagateSeeds(mask, work, OutlineRoi.FirstJump(radius, width, height));
                for (var y = (int)output.yMin; y < output.yMax; ++y) for (var x = (int)output.xMin; x < output.xMax; ++x) Assert.AreEqual(reference[x, y], bounded[x, y], "Cropping must preserve every seed dependency at " + x + "," + y);
            }
            Assert.AreEqual(new Rect(0, 0, width, height), OutlineRoi.Expand(new Rect(0, 0, width, height), 100, width, height));
        }
        private static Vector2Int[,] PropagateSeeds(bool[,] mask, Rect work, int firstJump) {
            var width = mask.GetLength(0); var height = mask.GetLength(1); var none = new Vector2Int(-1, -1);
            var current = new Vector2Int[width, height];
            for (var y = 0; y < height; ++y) for (var x = 0; x < width; ++x) current[x, y] = work.Contains(new Vector2(x, y)) && mask[x, y] ? new Vector2Int(x, y) : none;
            var steps = new List<int>(); for (var step = firstJump; step > 0; step >>= 1) steps.Add(step); steps.Add(1);
            foreach (var step in steps) {
                var next = new Vector2Int[width, height];
                for (var y = 0; y < height; ++y) for (var x = 0; x < width; ++x) {
                    var best = none; var distance = int.MaxValue;
                    if (work.Contains(new Vector2(x, y))) for (var dy = -1; dy <= 1; ++dy) for (var dx = -1; dx <= 1; ++dx) {
                        var qx = x + dx * step; var qy = y + dy * step;
                        if (qx < 0 || qx >= width || qy < 0 || qy >= height) continue;
                        var candidate = current[qx, qy]; if (candidate.x < 0) continue;
                        var squared = (candidate - new Vector2Int(x, y)).sqrMagnitude;
                        if (squared < distance) { distance = squared; best = candidate; }
                    }
                    next[x, y] = best;
                }
                current = next;
            }
            return current;
        }
        [TestCase(0, 255, false)]
        [TestCase(4, 127, false)]
        [TestCase(4, 255, true)]
        public void C1NeedsBinaryAlphaAndActualPaddingWithinASharedTexture(int border, byte alpha, bool expected) {
            var texture = new Texture2D(32, 16, TextureFormat.RGBA32, false);
            var pixels = new Color32[32 * 16];
            var sprite = Sprite.Create(texture, new Rect(16, 0, 16, 16), new Vector2(.3f, .6f), 16, 0, SpriteMeshType.FullRect);
            try {
                for (var y = 0; y < 16; ++y) {
                    for (var x = 0; x < 16; ++x) {
                        pixels[y * 32 + x] = new Color32(255, 0, 255, 255);
                        if (x >= border && x < 16 - border && y >= border && y < 16 - border)
                            pixels[y * 32 + x + 16] = new Color32(0, 0, 255, alpha);
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                Assert.IsTrue(OutlineInObjectGate.IsFullRect(sprite));
                var padding = new OutlineInObjectGate.Padding();
                Assert.IsFalse(padding.Allows(sprite, 2.1f, out _));
                Assert.AreEqual(expected, padding.Allows(sprite, 1.6f, out var reason), reason);
            } finally {
                UnityEngine.Object.DestroyImmediate(sprite);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        [Test] public void GroupInterfacesAlwaysReportSeparate() {
            var group = new GameObject("Group", typeof(RectTransform));
            objects.Add(group);
            IRendererOutlineGroup renderer = group.AddComponent<RendererOutlineGroup>();
            IGraphicOutlineGroup graphic = group.AddComponent<GraphicOutlineGroup>();
            renderer.Backend = graphic.Backend = OutlineBackend.Auto;
            Assert.AreEqual(OutlineBackend.Auto, renderer.Backend);
            Assert.AreEqual(OutlineBackend.Auto, graphic.Backend);
            Assert.AreEqual(OutlineEffectiveBackend.Separate, renderer.EffectiveBackend);
            Assert.AreEqual(OutlineEffectiveBackend.Separate, graphic.EffectiveBackend);
            StringAssert.Contains("Groups", renderer.Reason);
            StringAssert.Contains("Groups", graphic.Reason);
        }

        [Test] public void OpaqueCoverageIgnoresTextureAlphaAndClipUsesOverrides() {
            var renderer=Make("coverage"); var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));renderer.sharedMaterial=material;
            Assert.IsFalse(OutlineCoverage.Read(renderer,material,0,.5f,false,out _,out _,out _,out _,out _));
            material.EnableKeyword("_ALPHATEST_ON");material.SetFloat("_Cutoff",.3f);
            var block=new MaterialPropertyBlock();block.SetFloat("_Cutoff",.8f);block.SetColor("_BaseColor",new Color(1,1,1,.6f));renderer.SetPropertyBlock(block);
            Assert.IsTrue(OutlineCoverage.Read(renderer,material,0,.5f,false,out var texture,out _,out var cutoff,out var alpha,out _));
            Assert.IsNotNull(texture);Assert.AreEqual(.8f,cutoff);Assert.AreEqual(.6f,alpha);
            UnityEngine.Object.DestroyImmediate(material);
        }
        [Test] public void MaterialSlotBlockShadowsRendererBlockForBothCaptureFamilies() {
            var renderer = Make("Two material slots");
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var defaults = new Texture2D(2, 2);
            var wholeRenderer = new Texture2D(2, 2);
            var slotTexture = new Texture2D(2, 2);
            try {
                renderer.sharedMaterials = new[] { material, material };
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetTexture("_BaseMap", defaults);
                material.SetTextureScale("_BaseMap", new Vector2(2, 3));
                material.SetTextureOffset("_BaseMap", new Vector2(.25f, .5f));
                material.SetFloat("_Cutoff", .55f);
                material.SetColor("_BaseColor", new Color(1, 1, 1, .75f));
                var rendererBlock = new MaterialPropertyBlock();
                rendererBlock.SetTexture("_BaseMap", wholeRenderer);
                rendererBlock.SetVector("_BaseMap_ST", new Vector4(3, 4, .1f, .2f));
                rendererBlock.SetFloat("_Cutoff", .95f);
                rendererBlock.SetColor("_BaseColor", new Color(1, 1, 1, .35f));
                renderer.SetPropertyBlock(rendererBlock);

                var slot = new MaterialPropertyBlock();
                slot.SetColor("_BaseColor", new Color(1, 1, 1, .65f));
                renderer.SetPropertyBlock(slot, 0);
                foreach (var sticker in new[] { false, true }) {
                    Check(sticker, 0, defaults, new Vector4(2, 3, .25f, .5f), .55f, .65f);
                    Check(sticker, 1, wholeRenderer, new Vector4(3, 4, .1f, .2f), .95f, .35f);
                }

                slot.Clear();
                slot.SetTexture("_BaseMap", slotTexture);
                slot.SetVector("_BaseMap_ST", new Vector4(4, 5, .2f, .3f));
                slot.SetFloat("_Cutoff", .45f);
                renderer.SetPropertyBlock(slot, 0);
                foreach (var sticker in new[] { false, true })
                    Check(sticker, 0, slotTexture, new Vector4(4, 5, .2f, .3f), .45f, .75f);

                renderer.SetPropertyBlock(null, 0);
                Check(false, 0, wholeRenderer, new Vector4(3, 4, .1f, .2f), .95f, .35f);
            } finally {
                UnityEngine.Object.DestroyImmediate(material);
                UnityEngine.Object.DestroyImmediate(defaults);
                UnityEngine.Object.DestroyImmediate(wholeRenderer);
                UnityEngine.Object.DestroyImmediate(slotTexture);
            }

            void Check(bool sticker, int index, Texture expected, Vector4 expectedSt, float expectedCutoff, float expectedAlpha) {
                Assert.IsTrue(OutlineCoverage.Read(renderer, material, index, .5f, sticker, out var texture,
                    out var st, out var cutoff, out var alpha, out _));
                Assert.AreSame(expected, texture);
                Assert.AreEqual(expectedSt, st);
                Assert.AreEqual(expectedCutoff, cutoff);
                Assert.AreEqual(expectedAlpha, alpha);
            }
        }

        [Test] public void DepthDefaultsAndRuntimeReportUnsupportedAndEmptySeparately() {
            var owner = Make("Owner").gameObject;
            var group = owner.AddComponent<Outline3DGroup>();
            var camera = Make("Camera").gameObject.AddComponent<Camera>();
            var skinned = Make("Skinned").gameObject.AddComponent<SkinnedMeshRenderer>();
            Assert.That(OutlineTargetsValidator.GetIssue(group, null), Does.Contain("missing"));
            Assert.That(OutlineTargetsValidator.GetIssue(group, skinned), Does.Contain("MeshRenderer"));
            var output = Make("Generated output");
            output.gameObject.AddComponent<OutlineOutput>();
            Assert.That(OutlineTargetsValidator.GetIssue(group, output), Does.Contain("generated"));
            var inspector = UnityEditor.Editor.CreateEditor(group);
            try { Assert.AreEqual("DepthTargetsInspector", inspector.GetType().Name); }
            finally { UnityEngine.Object.DestroyImmediate(inspector); }
            Assert.IsEmpty(group.Snapshot(camera, out _, out _));
            Assert.AreEqual(OutlineStatus.NoTargets, group.Status);
            LogAssert.Expect(LogType.Warning, "Outline: 3D targets require a live MeshRenderer. Use an explicit mesh source for unsupported renderer types.");
            group.SetTargets(new Renderer[] { skinned });
            Assert.IsEmpty(group.Snapshot(camera, out _, out _));
            Assert.AreEqual(OutlineStatus.Unsupported, group.Status);
            group.UseDefaultTargets();
            Assert.IsEmpty(group.Snapshot(camera, out _, out _));
            Assert.AreEqual(OutlineStatus.NoTargets, group.Status);
        }

        [Test] public void DepthSelfDiagnosesSkinnedAndExcludesParticleLineAndGeneratedRenderers() {
            var root = new GameObject("Depth self");
            objects.Add(root);
            var owner = root.AddComponent<Outline3D>();
            var camera = Make("Camera").gameObject.AddComponent<Camera>();
            var particle = new GameObject("Particle", typeof(ParticleSystem));
            particle.transform.SetParent(root.transform, false);
            var line = new GameObject("Line", typeof(LineRenderer));
            line.transform.SetParent(root.transform, false);
            var generated = new GameObject("Generated", typeof(SkinnedMeshRenderer), typeof(OutlineOutput));
            generated.transform.SetParent(root.transform, false);
            owner.IncludeChildren = true;

            Assert.IsEmpty(owner.Snapshot(camera, out _, out _));
            Assert.AreEqual(OutlineStatus.NoTargets, owner.Status);
            root.AddComponent<SkinnedMeshRenderer>();
            owner.IncludeChildren = false;
            LogAssert.Expect(LogType.Warning, "Outline: 3D targets require a live MeshRenderer. Use an explicit mesh source for unsupported renderer types.");
            Assert.IsEmpty(owner.Snapshot(camera, out _, out _));
            Assert.AreEqual(OutlineStatus.Unsupported, owner.Status);
            Assert.IsEmpty(owner.EffectiveTargets);

            var childMesh = Make("Supported child");
            childMesh.transform.SetParent(root.transform, false);
            owner.IncludeChildren = true;
            owner.Snapshot(camera, out _, out _);
            Assert.AreEqual(OutlineStatus.Pending, owner.Status);
            CollectionAssert.AreEqual(new[] { childMesh }, owner.EffectiveTargets);
        }

        [Test] public void DepthProxyReplacesSkinnedBeforeValidationEvenWhenItsSnapshotIsEmpty() {
            const string Unsupported = "Outline: 3D targets require a live MeshRenderer. Use an explicit mesh source for unsupported renderer types.";
            const string Duplicate = "Outline: a source Represents a renderer in this group; the renderer is skipped.";
            var camera = Make("Camera").gameObject.AddComponent<Camera>();
            var skinned = Make("Skinned target").gameObject.AddComponent<SkinnedMeshRenderer>();
            var geometry = GameObject.CreatePrimitive(PrimitiveType.Cube);
            objects.Add(geometry);
            var meshRenderer = geometry.GetComponent<MeshRenderer>();
            var mesh = geometry.GetComponent<MeshFilter>().sharedMesh;
            var group = Make("Proxy group").gameObject.AddComponent<Outline3DGroup>();
            using var proxy = new Proxy(mesh, skinned, meshRenderer);
            group.SetTargets(new Renderer[] { skinned, meshRenderer });
            group.Add(proxy);
            var duplicateWarnings = 0;
            Application.LogCallback countWarnings = (condition, _, type) => {
                if (type is LogType.Warning && condition is Duplicate) ++duplicateWarnings;
            };
            Application.logMessageReceived += countWarnings;
            try {
                LogAssert.Expect(LogType.Warning, Duplicate);
                Assert.AreEqual(1, group.Snapshot(camera, out _, out _).Count, group.Reason);
                Assert.AreEqual(1, proxy.Calls);

                proxy.Empty = true;
                Assert.IsEmpty(group.Snapshot(camera, out _, out _));
                Assert.AreEqual(OutlineStatus.Pending, group.Status, "Empty proxy still replaces both renderers; the render pass will report NotVisible.");
                Assert.AreEqual(2, proxy.Calls);

                group.SetEnabled(proxy, false);
                LogAssert.Expect(LogType.Warning, Unsupported);
                Assert.IsEmpty(group.Snapshot(camera, out _, out _));
                Assert.AreEqual(OutlineStatus.Unsupported, group.Status);
                Assert.AreEqual(2, proxy.Calls);

                group.SetEnabled(proxy, true);
                proxy.Empty = false;
                Assert.AreEqual(1, group.Snapshot(camera, out _, out _).Count, group.Reason);
                Assert.AreEqual(3, proxy.Calls);

                var unrelated = Make("Unrepresented skinned").gameObject.AddComponent<SkinnedMeshRenderer>();
                group.Add(unrelated);
                Assert.IsEmpty(group.Snapshot(camera, out _, out _));
                Assert.AreEqual(OutlineStatus.Unsupported, group.Status);
                Assert.AreEqual(1, duplicateWarnings);
            } finally {
                Application.logMessageReceived -= countWarnings;
            }
        }

        [TestCase("disabled", false)]
        [TestCase("inactive parent", false)]
        [TestCase("forceRenderingOff", false)]
        [TestCase("disabled", true)]
        [TestCase("inactive parent", true)]
        [TestCase("forceRenderingOff", true)]
        public void DepthValidatesOnlyParticipatingUnrepresentedRenderers(string state, bool skinned) {
            const string Unsupported = "Outline: 3D targets require a live MeshRenderer. Use an explicit mesh source for unsupported renderer types.";
            const string Duplicate = "Outline: a source Represents a renderer in this group; the renderer is skipped.";
            var camera = Make("Camera").gameObject.AddComponent<Camera>();
            var parent = Make("Parent").transform;
            var candidate = Make("Unsupported renderer").gameObject;
            candidate.transform.SetParent(parent, false);
            Renderer target = skinned ? candidate.AddComponent<SkinnedMeshRenderer>() : candidate.AddComponent<LineRenderer>();
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            objects.Add(cube);
            var mesh = cube.GetComponent<MeshFilter>().sharedMesh;
            var valid = cube.GetComponent<MeshRenderer>();
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { renderQueue = 2000 };
            valid.sharedMaterial = material;
            var group = Make("Group").gameObject.AddComponent<Outline3DGroup>();
            group.SetTargets(new[] { target, valid });
            try {
                SetParticipating(false);
                Assert.AreEqual(1, group.Snapshot(camera, out _, out _).Count, group.Reason);
                Assert.That(OutlineTargetsValidator.GetIssue(group, target), Does.Contain("MeshRenderer"));

                SetParticipating(true);
                LogAssert.Expect(LogType.Warning, Unsupported);
                Assert.IsEmpty(group.Snapshot(camera, out _, out _));
                Assert.AreEqual(OutlineStatus.Unsupported, group.Status);

                using var proxy = new Proxy(mesh, target);
                group.Add(proxy);
                LogAssert.Expect(LogType.Warning, Duplicate);
                Assert.AreEqual(2, group.Snapshot(camera, out _, out _).Count, group.Reason);

                group.SetEnabled(proxy, false);
                group.SetEnabled(target, false);
                Assert.AreEqual(1, group.Snapshot(camera, out _, out _).Count, group.Reason);

                var revision = group.Revision;
                valid.enabled = false;
                Assert.IsEmpty(group.Snapshot(camera, out _, out _));
                Assert.AreNotEqual(revision, group.Revision, "Scene participation invalidates even a static mask cache.");
            } finally {
                UnityEngine.Object.DestroyImmediate(material);
            }

            void SetParticipating(bool value) {
                switch (state) {
                    case "disabled": target.enabled = value; break;
                    case "inactive parent": parent.gameObject.SetActive(value); break;
                    case "forceRenderingOff": target.forceRenderingOff = !value; break;
                }
            }
        }

        private sealed class Proxy : IOutline3DSource {
            private readonly Mesh mesh;
            public IEnumerable<Renderer> Represents { get; }
            internal int Calls { get; private set; }
            internal bool Empty { get; set; }

            internal Proxy(Mesh mesh, params Renderer[] renderers) {
                this.mesh = mesh;
                Represents = renderers;
            }

            public void GetSnapshot(List<Outline3DElement> elements, out ulong revision, out Bounds? bounds) {
                ++Calls;
                if (!Empty) elements.Add(new Outline3DElement(mesh, 0, Matrix4x4.identity));
                revision = (ulong)Calls;
                bounds = mesh.bounds;
            }

            public void Dispose() { }
        }

        [Test] public void SettingsRequireShadersForUsedFamiliesOnly() {
            var resources = new OutlineResources();
            resources.Configure();
            var shader = typeof(OutlineResources).GetField("depthMaskShader",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            shader.SetValue(resources, null);
            Assert.AreEqual(OutlineSettings.Families.None, OutlineSettings.MissingShaders(OutlineSettings.Families.Sticker, resources));
            Assert.AreEqual(OutlineSettings.Families.None, OutlineSettings.MissingShaders(OutlineSettings.Families.Graphic, resources));
            Assert.AreEqual(OutlineSettings.Families.Depth, OutlineSettings.MissingShaders(OutlineSettings.Families.Depth, resources));
            var candidate = typeof(OutlineResources).GetField("spriteInObjectShader",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            candidate.SetValue(resources, null);
            Assert.AreEqual(OutlineSettings.Families.None, OutlineSettings.MissingShaders(OutlineSettings.Families.Sticker, resources));
        }

        [Test] public void RuntimeOverrideToggleCloneAndDisposeKeepOwnership() {
            var a=Make("default A");var b=Make("default B");var c=Make("runtime C");var owner=Make("owner").gameObject;
            var group=owner.AddComponent<Outline3DGroup>();
            var serialized=new UnityEditor.SerializedObject(group);var defaults=serialized.FindProperty("targets");defaults.arraySize=2;
            defaults.GetArrayElementAtIndex(0).objectReferenceValue=a;defaults.GetArrayElementAtIndex(1).objectReferenceValue=b;serialized.ApplyModifiedPropertiesWithoutUndo();group.UseDefaultTargets();
            CollectionAssert.AreEqual(new[]{a,b},group.EffectiveTargets);
            group.SetEnabled(b,false);CollectionAssert.AreEqual(new[]{a},group.EffectiveTargets);
            group.SetTargets(new[]{c});group.enabled=false;group.enabled=true;CollectionAssert.AreEqual(new[]{c},group.EffectiveTargets);
            var clone=UnityEngine.Object.Instantiate(owner);objects.Add(clone);var cloned=clone.GetComponent<Outline3DGroup>();cloned.Invalidate();
            CollectionAssert.AreEqual(new[]{a,b},cloned.EffectiveTargets,"A clone starts from serialized defaults, not another owner's runtime override.");
            group.SetTargets(Array.Empty<Renderer>());Assert.IsEmpty(group.EffectiveTargets);group.UseDefaultTargets();CollectionAssert.AreEqual(new[]{a,b},group.EffectiveTargets);
            group.Dispose();group.Dispose();Assert.IsEmpty(group.EffectiveTargets);CollectionAssert.AreEqual(new[]{a,b},cloned.EffectiveTargets);
        }
        [Test] public void IncludeChildrenSupportsEmptyRootAndExcludesHiddenOutput() {
            var root=Make("collector root").gameObject;UnityEngine.Object.DestroyImmediate(root.GetComponent<MeshRenderer>());
            var child=Make("child");child.transform.SetParent(root.transform,false);
            var hidden=Make("owned output");hidden.transform.SetParent(root.transform,false);hidden.gameObject.AddComponent<OutlineOutput>();
            var group=root.AddComponent<Outline3D>();group.IncludeChildren=true;group.Invalidate();CollectionAssert.AreEqual(new[]{child},group.EffectiveTargets);
            UnityEngine.Object.DestroyImmediate(child.gameObject);group.Invalidate();Assert.IsEmpty(group.EffectiveTargets);
        }
        private sealed class Source : IOutline3DSource {
            public bool Disposed;
            public IEnumerable<Renderer> Represents => Array.Empty<Renderer>();
            public void GetSnapshot(List<Outline3DElement> elements, out ulong revision, out Bounds? bounds) { revision = 1; bounds = null; }
            public void Dispose() { Disposed = true; }
        }
    }
}