using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RiseOn.Outline.Editor {
    internal static class OutlineSettings {
        [Flags]
        internal enum Families { None = 0, Sticker = 1, Graphic = 2, Depth = 4 }

        private static readonly GraphicsFormat[] formats = {
            GraphicsFormat.R8_UNorm, GraphicsFormat.R8G8B8A8_UNorm,
            GraphicsFormat.R32_SFloat, GraphicsFormat.R32G32_SFloat,
            GraphicsFormat.D32_SFloat, GraphicsFormat.D32_SFloat_S8_UInt, GraphicsFormat.D24_UNorm_S8_UInt
        };

        private static SettingsIssue[] cached;
        static OutlineSettings() {
            EditorApplication.projectChanged += Refresh;
            EditorBuildSettings.sceneListChanged += Refresh;
            Undo.undoRedoPerformed += Refresh;
        }
        private static void Refresh() { cached = null; }
        [SettingsProvider]
        private static SettingsProvider Create() {
            return new SettingsProvider("Project/RiseOn/Outline", SettingsScope.Project) {
                label = "Outline", guiHandler = _ => Draw(), keywords = new HashSet<string> { "Outline", "Sticker", "3D", "shader" }
            };
        }
        private static void Draw() {
            using var page = SettingsPage.Begin();
            var wrapped = EditorStyles.wordWrappedLabel;
            EditorGUILayout.HelpBox("Setup only. Style belongs to each component. Scope: build scenes, project prefabs, and Renderer Data from Graphics/Quality. Runtime camera assignments are not known here.", MessageType.Info);
            if (GUILayout.Button("Refresh setup checks", GUILayout.Width(180))) Refresh();
            cached ??= Issues().ToArray();
            SettingsIssue.Draw(cached);
            using (new Section("Build configuration")) {
                var target = EditorUserBuildSettings.activeBuildTarget;
                var api = PlayerSettings.GetGraphicsAPIs(target);
                var apiMode = PlayerSettings.GetUseDefaultGraphicsAPIs(target) ? "automatic" : "explicit order";
                EditorGUILayout.LabelField($"{target}  •  {string.Join(", ", api)} ({apiMode})", wrapped);
                foreach (var pipeline in Pipelines()) {
                    var renderers = Renderers(pipeline).Select(data => $"{data.name} ({(data is Renderer2DData ? "2D" : "Universal")})");
                    EditorGUILayout.LabelField($"{pipeline.name}  •  MSAA {pipeline.msaaSampleCount}×  •  {string.Join(", ", renderers)}", wrapped);
                }
            }
            using (new Section("Editor GPU formats")) {
                EditorGUILayout.LabelField($"{SystemInfo.graphicsDeviceType}  •  {SystemInfo.supportedRenderTargetCount} color targets", wrapped);
                foreach (var format in formats) {
                    var render = SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render);
                    var sample = SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample);
                    EditorGUILayout.LabelField($"{format}  •  Render {(render ? "yes" : "no")}  •  Sample {(sample ? "yes" : "no")}", wrapped);
                }
                EditorGUILayout.LabelField("These measurements describe the Editor GPU. Check resolved depth and formats on the target device.", wrapped);
            }
        }

        internal static IEnumerable<SettingsIssue> Issues() {
            var used = FindFamilies();
            if (used is Families.None) yield break;
            var global = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
            var resources = GraphicsSettings.GetRenderPipelineSettings<OutlineResources>();
            if (global == null)
                yield return new SettingsIssue(BuildTarget.NoTarget, false, "No URP Global Settings asset is assigned for Outline shaders.", "Open Graphics", () => SettingsService.OpenProjectSettings("Project/Graphics"));
            else {
                var missing = MissingShaders(used, resources);
                if (missing is not Families.None)
                    yield return new SettingsIssue(BuildTarget.NoTarget, false, "Missing Outline shaders: " + missing + ".", "Add Outline shaders", () => AddResources(global));
            }
            if ((used & Families.Depth) is Families.None) yield break;
            foreach (var data in RendererData()) {
                if (data is Renderer2DData) {
                    yield return new SettingsIssue(BuildTarget.NoTarget, false, data.name + ": Outline3D is unsupported on Renderer2D. Sticker/UI remain valid.", "Select Renderer Data", () => Selection.activeObject = data);
                    continue;
                }
                var features = data.rendererFeatures.OfType<OutlineFeature>().ToArray();
                if (features.Length == 0) yield return new SettingsIssue(BuildTarget.NoTarget, false, data.name + ": no OutlineFeature. Only needed by cameras serving 3D groups.", "Add OutlineFeature", () => AddFeature(data));
                else if (!features.Any(feature => feature.isActive)) yield return new SettingsIssue(BuildTarget.NoTarget, false, data.name + ": OutlineFeature is inactive.", "Select Renderer Data", () => Selection.activeObject = data);
            }
        }

        internal static Families MissingShaders(Families used, OutlineResources resources) {
            var missing = Families.None;
            if ((used & Families.Sticker) is not Families.None && resources?.HasSticker != true) missing |= Families.Sticker;
            if ((used & Families.Graphic) is not Families.None && resources?.HasGraphic != true) missing |= Families.Graphic;
            if ((used & Families.Depth) is not Families.None && resources?.HasDepth != true) missing |= Families.Depth;
            return missing;
        }

        private static Families FindFamilies() {
            var roots = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path)
                .Concat(AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)).ToArray();
            if (roots.Length == 0) return Families.None;
            var used = Families.None;
            foreach (var path in AssetDatabase.GetDependencies(roots, true)) {
                if (!path.EndsWith(".cs", StringComparison.Ordinal)) continue;
                var type = AssetDatabase.LoadAssetAtPath<MonoScript>(path)?.GetClass();
                if (type == null) continue;
                if (typeof(Outline3DBase).IsAssignableFrom(type)) used |= Families.Depth;
                else if (typeof(RendererOutlineBase).IsAssignableFrom(type)) used |= Families.Sticker;
                else if (typeof(GraphicOutlineBase).IsAssignableFrom(type)) used |= Families.Graphic;
            }
            return used;
        }

        private static IEnumerable<UniversalRenderPipelineAsset> Pipelines() {
            var pipelines = new HashSet<UniversalRenderPipelineAsset>();
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset graphics) pipelines.Add(graphics);
            for (var i = 0; i < QualitySettings.names.Length; ++i)
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset quality) pipelines.Add(quality);
            return pipelines;
        }

        internal static IEnumerable<ScriptableRendererData> RendererData() => Pipelines().SelectMany(Renderers).Distinct();

        private static IEnumerable<ScriptableRendererData> Renderers(UniversalRenderPipelineAsset pipeline) {
            using var serialized = new SerializedObject(pipeline);
            var list = serialized.FindProperty("m_RendererDataList");
            if (list == null) yield break;
            for (var i = 0; i < list.arraySize; ++i)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is ScriptableRendererData renderer) yield return renderer;
        }

        internal static void AddFeature(ScriptableRendererData data) {
            Undo.RecordObject(data, "Add OutlineFeature");
            var feature = ScriptableObject.CreateInstance<OutlineFeature>(); feature.name = "OutlineFeature";
            Undo.RegisterCreatedObjectUndo(feature, "Add OutlineFeature"); AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature); data.SetDirty(); EditorUtility.SetDirty(data); AssetDatabase.SaveAssetIfDirty(data); Refresh();
        }

        internal static void AddResources(RenderPipelineGlobalSettings global) {
            Undo.RecordObject(global, "Add Outline shaders");
            var serialized = new SerializedObject(global);
            var list = serialized.FindProperty("m_Settings.m_SettingsList.m_List");
            if (list == null) throw new InvalidOperationException("URP Global Settings graphics-settings collection is unavailable.");
            var resources = new OutlineResources(); resources.Configure();
            var index = -1;
            for (var i = 0; i < list.arraySize; ++i) if (list.GetArrayElementAtIndex(i).managedReferenceValue is OutlineResources) { index = i; break; }
            if (index < 0) { index = list.arraySize; list.InsertArrayElementAtIndex(index); }
            list.GetArrayElementAtIndex(index).managedReferenceValue = resources;
            serialized.ApplyModifiedProperties(); EditorUtility.SetDirty(global); AssetDatabase.SaveAssetIfDirty(global); Refresh();
        }
    }
}