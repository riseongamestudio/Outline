using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiseOn.Outline {
    public readonly struct Outline3DElement {
        public readonly Mesh Mesh;
        public readonly int SubmeshIndex;
        public readonly Matrix4x4 Matrix;
        public readonly Texture AlphaTexture;
        public readonly float Cutoff;
        public readonly float Alpha;
        public readonly CullMode Cull;
        public readonly int Layer;
        public readonly Vector4 TextureTransform;
        public Outline3DElement(Mesh mesh, int submeshIndex, Matrix4x4 matrix, Texture alphaTexture = null, float cutoff = .5f, Vector4? textureTransform = null, float alpha = 1, CullMode cull = CullMode.Back, int layer = 0) {
            Mesh = mesh; SubmeshIndex = submeshIndex; Matrix = matrix;
            AlphaTexture = alphaTexture; Cutoff = cutoff; Alpha = alpha; Cull = cull; Layer = layer;
            TextureTransform = textureTransform ?? new Vector4(1, 1, 0, 0);
        }
    }

    // Populate the caller-owned empty buffer; do not retain it. Zero elements clears the silhouette.
    public interface IOutline3DSource : IDisposable {
        IEnumerable<Renderer> Represents { get; }
        void GetSnapshot(List<Outline3DElement> elements, out ulong revision, out Bounds? bounds);
    }
}