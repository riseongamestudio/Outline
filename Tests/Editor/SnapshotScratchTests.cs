using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RiseOn.Outline.Tests {
    public class SnapshotScratchTests {
        private readonly List<GameObject> objects = new();
        private Mesh mesh;
        private Camera camera;

        [SetUp] public void Setup() {
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            objects.Add(primitive);
            mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            var cameraObject = new GameObject("Snapshot camera", typeof(Camera));
            objects.Add(cameraObject); camera = cameraObject.GetComponent<Camera>();
        }

        private Outline3DGroup Group() {
            var go = new GameObject("Snapshot group"); objects.Add(go);
            return go.AddComponent<Outline3DGroup>();
        }

        [TearDown] public void Cleanup() {
            foreach (var value in objects) if (value != null) UnityEngine.Object.DestroyImmediate(value);
            objects.Clear();
        }

        [Test] public void ResultsRemainIndependentAcrossCamerasAndInvalidation() {
            var group = Group(); var source = new Source(mesh) { Count = 3 };
            group.Add(source);
            var first = group.Snapshot(camera, out _, out var revision);
            source.Count = 1; source.Revision = 17;
            group.Invalidate(); camera.cullingMask = 0;
            var hidden = group.Snapshot(camera, out _, out _);
            camera.cullingMask = -1;
            var current = group.Snapshot(camera, out _, out var updated);
            Assert.AreNotSame(first, current);
            Assert.AreEqual(3, first.Count); Assert.IsEmpty(hidden); Assert.AreEqual(1, current.Count);
            Assert.AreNotEqual(revision, updated);
            group.Dispose(); Assert.AreEqual(3, first.Count);
        }

        [Test] public void ReentrantSourceUsesIndependentScratchBuffers() {
            var group = Group(); var source = new Source(mesh) { Count = 3 };
            group.Add(source);
            List<Outline3DElement> nested = null;
            var inside = false;
            source.Before = () => {
                if (inside) return;
                inside = true;
                nested = group.Snapshot(camera, out _, out _);
                inside = false;
            };
            var outer = group.Snapshot(camera, out _, out _);
            Assert.AreEqual(3, nested.Count); Assert.AreEqual(3, outer.Count);
            source.Before = null; source.Count = 1;
            Assert.AreEqual(1, group.Snapshot(camera, out _, out _).Count);
            Assert.AreEqual(3, outer.Count); Assert.AreEqual(3, nested.Count);
        }

        [Test] public void SourceExceptionDoesNotLeakScratchIntoFollowingCall() {
            var group = Group(); var source = new Source(mesh) { Count = 2 };
            group.Add(source);
            source.Before = () => throw new InvalidOperationException("Expected test failure.");
            Assert.Throws<InvalidOperationException>(() => group.Snapshot(camera, out _, out _));
            source.Before = null;
            Assert.AreEqual(2, group.Snapshot(camera, out _, out _).Count);
            source.Count = 0;
            Assert.IsEmpty(group.Snapshot(camera, out _, out _));
        }

        [Test] public void SourceOnlyGroupDoesNotTraverseUnneededRepresentedRenderers() {
            var group = Group(); var source = new Source(mesh) { Count = 2 };
            source.Renderers = new[] { objects[0].GetComponent<MeshRenderer>() };
            group.Add(source);
            group.Snapshot(camera, out _, out _);
            Assert.AreEqual(0, source.RepresentsReads);
        }

        [Test] public void DirectMemberDuplicateSuppressionRefreshesAfterEverySnapshot() {
            var group = Group(); var renderer = objects[0].GetComponent<MeshRenderer>();
            var source = new Source(mesh) { Renderers = new[] { renderer } };
            group.Add(renderer); group.Add(source);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
                "Outline: a source Represents a renderer in this group; the renderer is skipped.");
            Assert.AreEqual(1, group.Snapshot(camera, out _, out _).Count);
            source.Renderers = Array.Empty<Renderer>();
            Assert.AreEqual(2, group.Snapshot(camera, out _, out _).Count);
            renderer.enabled = false;
            Assert.AreEqual(1, group.Snapshot(camera, out _, out _).Count);
            renderer.enabled = true;
            Assert.AreEqual(2, group.Snapshot(camera, out _, out _).Count);
        }

        [Test] public void OwnerDisposalDuringSourceCallKeepsReturnedResultValid() {
            var group = Group(); var source = new Source(mesh) { Count = 2 };
            group.Add(source); source.Before = group.Dispose;
            var result = group.Snapshot(camera, out _, out _);
            Assert.AreEqual(2, result.Count);
            Assert.IsEmpty(group.Snapshot(camera, out _, out _));
            Assert.AreEqual(2, result.Count);
        }

        private sealed class Source : IOutline3DSource {
            private readonly Mesh mesh;
            internal int Count = 1;
            internal ulong Revision = 1;
            internal Action Before;
            internal Renderer[] Renderers = Array.Empty<Renderer>();
            internal int RepresentsReads;
            public IEnumerable<Renderer> Represents { get { ++RepresentsReads; return Renderers; } }
            internal Source(Mesh mesh) { this.mesh = mesh; }
            public void GetSnapshot(List<Outline3DElement> elements, out ulong revision, out Bounds? bounds) {
                Before?.Invoke();
                for (var i = 0; i < Count; ++i) elements.Add(new Outline3DElement(mesh, 0, Matrix4x4.Translate(new Vector3(i, 0, 0))));
                revision = Revision; bounds = mesh.bounds;
            }
            public void Dispose() { }
        }
    }
}