using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace RiseOn.Outline {
    internal static class Outline3DRegistry {
        private static readonly List<Outline3DBase> groups = new();
        internal static IReadOnlyList<Outline3DBase> Groups => groups;
        internal static void Add(Outline3DBase group) {
            if (groups.Contains(group)) return;
            if (groups.Count == 0) RenderPipelineManager.beginCameraRendering += CheckCamera;
            groups.Add(group);
        }
        internal static void Remove(Outline3DBase group) {
            groups.Remove(group);
            if (groups.Count == 0) RenderPipelineManager.beginCameraRendering -= CheckCamera;
        }
        private static void CheckCamera(ScriptableRenderContext context, Camera camera) {
            if (camera.cameraType is not CameraType.Game || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline) return;
            camera.TryGetComponent<UniversalAdditionalCameraData>(out var data);
            var renderer = data != null ? data.scriptableRenderer : pipeline.scriptableRenderer;
            foreach (var group in groups) {
                if (group == null || !group.Accepts(camera) || !group.HasInput) continue;
                if (data != null && data.renderType is CameraRenderType.Overlay) {
                    if (group.Camera == camera) group.Report(OutlineStatus.Unsupported,"Outline3D binds to base cameras; overlay cameras do not composite again.");
                } else if (renderer is not UniversalRenderer) group.Report(OutlineStatus.Unsupported,"Outline3D requires Universal Renderer; Renderer2D supports Sticker/UI only.");
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { RenderPipelineManager.beginCameraRendering -= CheckCamera; groups.Clear(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Restore() {
            foreach (var group in Object.FindObjectsByType<Outline3DBase>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (group.isActiveAndEnabled) Add(group);
        }
    }
}