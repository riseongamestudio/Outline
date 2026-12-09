using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RiseOn.Outline {
    /// <summary>
    /// The package's internal resources, kept in the project's URP Global Settings the way URP keeps its own: the Editor fills each field from its ResourcePath, relative to the package root, and the settings asset carries them into every build, so there is nothing to assign and nothing to show.
    /// </summary>
    // The Graphics settings window reads this on the class and leaves the entry out, as URP does for its own resources.
    // ReSharper disable once Unity.RedundantAttributeOnTarget
    [Serializable, HideInInspector]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    internal sealed class OutlineResources : IRenderPipelineResources {
        [SerializeField]
        private int version;

        [SerializeField, ResourcePath("Runtime/Shaders/OutlineMask.shader")]
        private Shader maskShader;

        [SerializeField, ResourcePath("Runtime/Shaders/OutlineJumpFlood.shader")]
        private Shader jumpFloodShader;
        [SerializeField, ResourcePath("Runtime/Concretes/RendererOutlineBase/RendererOutlineBase.shader")]
        private Shader rendererShader;
        [SerializeField, ResourcePath("Runtime/Concretes/GraphicOutlineBase/GraphicOutlineBase.shader")]
        private Shader graphicShader;
        [SerializeField, ResourcePath("Runtime/Outline3D/Shaders/OutlineDepthMask.shader")]
        private Shader depthMaskShader;
        [SerializeField, ResourcePath("Runtime/Outline3D/Shaders/OutlineDepthComposite.shader")]
        private Shader depthCompositeShader;
        [SerializeField, ResourcePath("Runtime/Outline3D/Shaders/OutlineDepthJfa.shader")]
        private Shader depthJfaShader;
        [SerializeField, ResourcePath("Runtime/RendererOutline/Concretes/SpriteInObject.shader")]
        private Shader spriteInObjectShader;
        [SerializeField, ResourcePath("Runtime/GraphicOutline/Concretes/GraphicInObject.shader")]
        private Shader graphicInObjectShader;
        internal bool HasSticker => maskShader != null && jumpFloodShader != null && rendererShader != null;
        internal bool HasGraphic => maskShader != null && jumpFloodShader != null && graphicShader != null;
        internal bool HasDepth => depthMaskShader != null && depthCompositeShader != null && depthJfaShader != null;

#if UNITY_EDITOR
        internal void Configure() {
            maskShader = Shader.Find("Hidden/RiseOn/Outline/Mask");
            jumpFloodShader = Shader.Find("Hidden/RiseOn/Outline/JumpFlood");
            rendererShader = Shader.Find("RiseOn/Outline/RendererOutlineBase");
            graphicShader = Shader.Find("RiseOn/Outline/GraphicOutlineBase");
            depthMaskShader = Shader.Find("Hidden/RiseOn/Outline/DepthMask");
            depthCompositeShader = Shader.Find("Hidden/RiseOn/Outline/DepthComposite");
            depthJfaShader = Shader.Find("Hidden/RiseOn/Outline/DepthJfa");
            spriteInObjectShader = Shader.Find("RiseOn/Outline/SpriteInObject");
            graphicInObjectShader = Shader.Find("RiseOn/Outline/GraphicInObject");
        }

#endif

        internal static Shader Mask => GraphicsSettings.GetRenderPipelineSettings<OutlineResources>()?.maskShader ?? Shader.Find("Hidden/RiseOn/Outline/Mask");
        internal static Shader JumpFlood => GraphicsSettings.GetRenderPipelineSettings<OutlineResources>()?.jumpFloodShader ?? Shader.Find("Hidden/RiseOn/Outline/JumpFlood");

        int IRenderPipelineGraphicsSettings.version => version;
        bool IRenderPipelineGraphicsSettings.isAvailableInPlayerBuild => true;
    }
}