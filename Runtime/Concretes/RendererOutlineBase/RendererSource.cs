using UnityEngine;
using UnityEngine.Rendering;

namespace RiseOn.Outline {
    /// <summary>
    /// Renderers drawn through themselves, so their geometry is theirs, a sprite's flipX / flipY and a mesh renderer's latest mesh alike.<br/>
    /// A sprite hands its texture over itself; any other renderer draws each submesh with the main texture of the material it has there, set globally just before, as the mask material's own _MainTex would hide a per-draw value.
    /// </summary>
    internal sealed class RendererSource : MaskSource<Renderer> {
        private const int SpritePass = 0;
        private const int TexturePass = 1;

        private static readonly int sourceTexId = Shader.PropertyToID("_OutlineSourceTex");

        protected override bool TryGetLocalBounds(Renderer target, out Bounds bounds) {
            bounds = target.localBounds;

            return OutlineTargets<Renderer>.Supported(target) && OutlineTargets<Renderer>.Active(target);
        }

        protected override void DrawTarget(CommandBuffer cmd, Material material, Renderer target) {
            if (target is SpriteRenderer sprite) {
                if (sprite.sprite != null) cmd.DrawRenderer(target, material, 0, SpritePass);
                return;
            }

            var mesh = target.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) return;
            var materials = target.sharedMaterials;
            for (var i = 0; i < mesh.subMeshCount; ++i) {
                var source = i < materials.Length ? materials[i] : null;
                var textureAlpha = OutlineCoverage.Read(target, source, i, material.GetFloat("_Cutoff"), true, out var texture, out var st, out var cutoff, out var alpha, out _);
                if (!textureAlpha) { cmd.DrawRenderer(target, material, i, 2); continue; }
                cmd.SetGlobalTexture(sourceTexId, texture);
                cmd.SetGlobalVector("_OutlineSourceST", st);
                cmd.SetGlobalFloat("_OutlineSourceCutoff", cutoff);
                cmd.SetGlobalFloat("_OutlineSourceAlpha", alpha);
                cmd.DrawRenderer(target, material, i, TexturePass);
            }
        }
    }
}