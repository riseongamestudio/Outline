using UnityEngine;
using UnityEngine.Rendering;
namespace RiseOn.Outline {
    internal static class OutlineCoverage {
        private static MaterialPropertyBlock properties;
        internal static bool Read(Renderer renderer, Material material, int submesh, float defaultCutoff, bool sticker, out Texture texture, out Vector4 st, out float cutoff, out float alpha, out CullMode cull) {
            texture = null; st = new Vector4(1,1,0,0); cutoff = defaultCutoff; alpha = 1; cull = CullMode.Back;
            if (material == null) return false;
            var clip = material.IsKeywordEnabled("_ALPHATEST_ON") || material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0;
            var textureAlpha = clip || sticker && material.renderQueue > 2500;
            if (material.HasProperty("_Cull")) cull = (CullMode)Mathf.RoundToInt(material.GetFloat("_Cull"));
            if (!textureAlpha) return false;
            var property = material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
            if (material.HasProperty(property)) {
                texture = material.GetTexture(property);
                var scale = material.GetTextureScale(property); var offset = material.GetTextureOffset(property);
                st = new Vector4(scale.x,scale.y,offset.x,offset.y);
            }
            if (clip && material.HasProperty("_Cutoff")) cutoff = material.GetFloat("_Cutoff");
            if (clip && material.HasProperty("_BaseColor")) alpha = material.GetColor("_BaseColor").a;
            properties ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties, submesh);
            if (properties.isEmpty) renderer.GetPropertyBlock(properties);
            Apply(properties, property, clip, ref texture, ref st, ref cutoff, ref alpha);
            if (clip && texture == null) texture = Texture2D.whiteTexture;
            return texture != null;
        }
        private static void Apply(MaterialPropertyBlock block,string property,bool clip,ref Texture texture,ref Vector4 st,ref float cutoff,ref float alpha) {
            var textureId = Shader.PropertyToID(property); var stId = Shader.PropertyToID(property + "_ST");
            if (block.HasProperty(textureId)) texture = block.GetTexture(textureId);
            if (block.HasProperty(stId)) st = block.GetVector(stId);
            if (clip && block.HasProperty(Shader.PropertyToID("_Cutoff"))) cutoff = block.GetFloat("_Cutoff");
            if (clip && block.HasProperty(Shader.PropertyToID("_BaseColor"))) alpha = block.GetColor("_BaseColor").a;
        }
    }
}