using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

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
            var owners = new OwnerControls(Refresh);
            return new SettingsProvider("Project/RiseOn/Outline", SettingsScope.Project) {
                label = "Outline", guiHandler = _ => Draw(owners), activateHandler = (_, _) => owners.Activate(),
                deactivateHandler = owners.Dispose,
                keywords = new HashSet<string> { "Outline", "Sticker", "3D", "shader", "renderer", "URP", "width", "color" }
            };
        }
        private static void Draw(OwnerControls owners) {
            using var page = SettingsPage.Begin();
            var wrapped = EditorStyles.wordWrappedLabel;
            EditorGUILayout.HelpBox("These controls edit the existing URP asset, Renderer Data, OutlineFeature and selected Outline component directly. Component color, width, shadow and target settings stay on that component; no project-wide style asset is created.", MessageType.Info);
            owners.Draw();
            using (var section = Section.Foldout("RiseOn.Outline.SetupDiagnostics", "Setup checks", "Checks enabled build scenes, project prefabs and configured renderers when opened or refreshed.", open: false)) {
                if (section.Open) {
                    if (GUILayout.Button("Refresh setup checks", GUILayout.Width(180))) Refresh();
                    cached ??= Issues().ToArray();
                    SettingsIssue.Draw(cached);
                    if (cached.Length == 0) EditorGUILayout.LabelField("No setup issues found in build scenes, project prefabs and configured URP renderers.", wrapped);
                }
            }
            using (var section = Section.Foldout("RiseOn.Outline.BuildConfiguration", "Build configuration", open: false)) {
                if (section.Open) {
                    var target = EditorUserBuildSettings.activeBuildTarget;
                    var api = PlayerSettings.GetGraphicsAPIs(target);
                    var apiMode = PlayerSettings.GetUseDefaultGraphicsAPIs(target) ? "automatic" : "explicit order";
                    EditorGUILayout.LabelField($"{target}  •  {string.Join(", ", api)} ({apiMode})", wrapped);
                    foreach (var pipeline in Pipelines()) {
                        var renderers = Renderers(pipeline).Select(data => $"{data.name} ({(data is Renderer2DData ? "2D" : "Universal")})");
                        EditorGUILayout.LabelField($"{pipeline.name}  •  MSAA {pipeline.msaaSampleCount}×  •  {string.Join(", ", renderers)}", wrapped);
                    }
                }
            }
            using (var section = Section.Foldout("RiseOn.Outline.EditorGpu", "Editor GPU diagnostics", "Editor measurements only; target-device capabilities must be checked on that device.", open: false)) {
                if (section.Open) {
                    EditorGUILayout.LabelField($"{SystemInfo.graphicsDeviceType}  •  {SystemInfo.supportedRenderTargetCount} color targets", wrapped);
                    foreach (var format in formats) {
                        var render = SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render);
                        var sample = SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample);
                        EditorGUILayout.LabelField($"{format}  •  Render {(render ? "yes" : "no")}  •  Sample {(sample ? "yes" : "no")}", wrapped);
                    }
                    EditorGUILayout.LabelField("These measurements describe the Editor GPU. Check resolved depth and formats on the target device.", wrapped);
                }
            }
        }

        internal static IEnumerable<SettingsIssue> Issues() {
            var used = FindFamilies();
            if (used is Families.None) yield break;
            var global = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
            var resources = GraphicsSettings.GetRenderPipelineSettings<OutlineResources>();
            if (global == null)
                yield return new SettingsIssue(BuildTarget.NoTarget, false, "No URP Global Settings asset is assigned for Outline shaders.", "Open Graphics", () => SettingsService.OpenProjectSettings("Project/Graphics")).WithIdentity("urp-global-settings", "setup", "No URP Global Settings asset is assigned for Outline shaders.");
            else {
                var missing = MissingShaders(used, resources);
                if (missing is not Families.None)
                    yield return new SettingsIssue(BuildTarget.NoTarget, false, "Missing Outline shaders: " + missing + ".", "Add Outline shaders", () => AddResources(global)).WithIdentity("shaders-missing", "setup", "Missing Outline shaders: " + missing + ".");
            }
            if ((used & Families.Depth) is Families.None) yield break;
            foreach (var data in RendererData()) {
                if (data is Renderer2DData) {
                    yield return new SettingsIssue(BuildTarget.NoTarget, false, data.name + ": Outline3D is unsupported on Renderer2D. Sticker/UI remain valid.", "Select Renderer Data", () => Selection.activeObject = data).WithIdentity("renderer-2d-depth", RendererSubject(data), "Outline3D is unsupported on a configured Renderer2D. Sticker/UI remain valid.");
                    continue;
                }
                var features = data.rendererFeatures.OfType<OutlineFeature>().ToArray();
                if (features.Length == 0) yield return new SettingsIssue(BuildTarget.NoTarget, false, data.name + ": no OutlineFeature. Only needed by cameras serving 3D groups.", "Add OutlineFeature", () => AddFeature(data)).WithIdentity("feature-missing", RendererSubject(data), "A configured Renderer Data has no OutlineFeature. Only needed by cameras serving 3D groups.");
                else if (!features.Any(feature => feature.isActive)) yield return new SettingsIssue(BuildTarget.NoTarget, false, data.name + ": OutlineFeature is inactive.", "Select Renderer Data", () => Selection.activeObject = data).WithIdentity("feature-inactive", RendererSubject(data), "OutlineFeature is inactive on a configured Renderer Data.");
            }
        }

        private static string RendererSubject(ScriptableRendererData data) =>
            SettingsIssueIdentity.HashSubject(GlobalObjectId.GetGlobalObjectIdSlow(data).ToString());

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

        /// <summary>Embeds the inspectors of the assets and components that actually own Outline settings.</summary>
        private sealed class OwnerControls : IDisposable {
            private readonly Action changed;
            private UniversalRenderPipelineAsset[] pipelines = Array.Empty<UniversalRenderPipelineAsset>();
            private ScriptableRendererData[] renderers = Array.Empty<ScriptableRendererData>();
            private OutlineFeature[] features = Array.Empty<OutlineFeature>();
            private UniversalRenderPipelineAsset pipeline;
            private ScriptableRendererData renderer;
            private OutlineFeature feature;
            private Component appearance;
            private UnityEditor.Editor pipelineEditor, rendererEditor, featureEditor, appearanceEditor;
            private RenderPipelineGlobalSettings global;
            private bool active;
            private bool dirty = true;

            internal OwnerControls(Action changed) { this.changed = changed; }

            internal void Activate() {
                if (active) return;
                active = true;
                EditorApplication.projectChanged += Invalidate;
                Undo.undoRedoPerformed += Invalidate;
                Selection.selectionChanged += Invalidate;
                dirty = true;
            }

            private void Invalidate() { dirty = true; }

            private void RefreshOwners() {
                if (!active || !dirty) return;
                dirty = false;
                pipelines = Pipelines().ToArray();
                if (!pipeline || !pipelines.Contains(pipeline)) pipeline = pipelines.FirstOrDefault();
                global = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
                RefreshRenderers();
            }

            private void RefreshRenderers() {
                var rows = new List<ScriptableRendererData>();
                if (pipeline) {
                    using var serialized = new SerializedObject(pipeline);
                    var list = serialized.FindProperty("m_RendererDataList");
                    if (list != null) for (var i = 0; i < list.arraySize; ++i)
                        if (list.GetArrayElementAtIndex(i).objectReferenceValue is ScriptableRendererData data && !rows.Contains(data)) rows.Add(data);
                }
                renderers = rows.ToArray();
                if (!renderer || !renderers.Contains(renderer)) renderer = renderers.FirstOrDefault();
                RefreshFeatures();
            }

            private void RefreshFeatures() {
                features = renderer ? renderer.rendererFeatures.OfType<OutlineFeature>().Where(value => value != null).ToArray() : Array.Empty<OutlineFeature>();
                if (!feature || !features.Contains(feature)) feature = features.FirstOrDefault();
            }

            internal void Draw() {
                RefreshOwners();
                EditorGUILayout.LabelField("Actual owners", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("Select an existing owner below. Embedded inspectors write to that asset or component and retain its normal styling and Undo history.", MessageType.Info);
                if (GUILayout.Button("Refresh owners", GUILayout.Width(160))) { dirty = true; RefreshOwners(); }
                if (pipelines.Length == 0) {
                    EditorGUILayout.HelpBox("No Universal Render Pipeline asset is assigned in Graphics or Quality.", MessageType.Warning);
                } else {
                    var selectedPipeline = Pick("URP asset", pipelines, pipeline);
                    if (selectedPipeline != pipeline) { pipeline = selectedPipeline; RefreshRenderers(); }
                    DrawOwner(pipeline);
                    Embedded(pipeline, ref pipelineEditor);

                    var selectedRenderer = Pick("Renderer Data", renderers, renderer);
                    if (selectedRenderer != renderer) { renderer = selectedRenderer; RefreshFeatures(); }
                    if (renderer is Renderer2DData)
                        EditorGUILayout.HelpBox("Renderer2D does not serve Outline3D. Sticker and Graphic components remain valid.", MessageType.Info);
                    if (renderer) {
                        DrawOwner(renderer);
                        Embedded(renderer, ref rendererEditor);
                        if (renderer is not Renderer2DData) DrawFeatureOwner();
                    }
                }
                DrawResourcesOwner();
                DrawAppearanceOwner();
            }

            private void DrawFeatureOwner() {
                using var section = Section.Foldout("RiseOn.Outline.FeatureOwner", "OutlineFeature owner", "This is the renderer feature used by Outline3D cameras.", open: true);
                if (!section.Open) return;
                if (features.Length == 0) {
                    if (GUILayout.Button("Add OutlineFeature to this renderer")) {
                        AddFeature(renderer); RefreshRenderers(); changed();
                    }
                    return;
                }
                var selected = Pick("Feature", features, feature);
                if (selected != feature) feature = selected;
                DrawOwner(feature);
                if (feature) {
                    var enabled = EditorGUILayout.Toggle("Enabled", feature.isActive);
                    if (enabled != feature.isActive) {
                        Undo.RecordObject(feature, "Toggle OutlineFeature");
                        feature.SetActive(enabled);
                        EditorUtility.SetDirty(feature);
                        renderer.SetDirty();
                        changed();
                    }
                    Embedded(feature, ref featureEditor);
                }
            }

            private void DrawResourcesOwner() {
                using var section = Section.Foldout("RiseOn.Outline.ResourceOwner", "Shader resources owner", "Outline shader references are stored in URP Global Settings.", open: false);
                if (!section.Open) return;
                if (!global) {
                    EditorGUILayout.HelpBox("URP Global Settings is unavailable. Assign it from Project/Graphics.", MessageType.Warning);
                    if (GUILayout.Button("Open Graphics")) SettingsService.OpenProjectSettings("Project/Graphics");
                    return;
                }
                DrawOwner(global);
                using var serialized = new SerializedObject(global);
                serialized.Update();
                var list = serialized.FindProperty("m_Settings.m_SettingsList.m_List");
                SerializedProperty resources = null;
                if (list != null) for (var i = 0; i < list.arraySize; ++i) {
                    var item = list.GetArrayElementAtIndex(i);
                    if (item.managedReferenceValue is OutlineResources) { resources = item; break; }
                }
                if (resources == null) {
                    if (GUILayout.Button("Add Outline shader resources")) { AddResources(global); changed(); }
                    return;
                }
                foreach (var name in new[] { "maskShader", "jumpFloodShader", "rendererShader", "graphicShader", "depthMaskShader", "depthCompositeShader", "depthJfaShader", "spriteInObjectShader", "graphicInObjectShader" }) {
                    var property = resources.FindPropertyRelative(name);
                    if (property != null) EditorGUILayout.PropertyField(property);
                }
                if (serialized.ApplyModifiedProperties()) { EditorUtility.SetDirty(global); AssetDatabase.SaveAssetIfDirty(global); changed(); }
                if (GUILayout.Button("Restore package shader references")) { AddResources(global); changed(); }
            }

            private void DrawAppearanceOwner() {
                using var section = Section.Foldout("RiseOn.Outline.AppearanceOwner", "Component appearance owner", "Color, width, shadow, targets and capture settings remain on the selected component.", open: true);
                if (!section.Open) return;
                var selected = EditorGUILayout.ObjectField("Outline component", appearance, typeof(Component), true) as Component;
                if (selected && SupportsAppearance(selected)) appearance = selected;
                if (GUILayout.Button("Use selected Outline component")) appearance = SelectedAppearance().FirstOrDefault();
                if (!appearance) {
                    EditorGUILayout.HelpBox("Select an Outline3D, RendererOutline or GraphicOutline component to edit its real settings.", MessageType.Info);
                    return;
                }
                if (!SupportsAppearance(appearance)) {
                    EditorGUILayout.HelpBox("The selected object is not an Outline component.", MessageType.Warning);
                    return;
                }
                DrawOwner(appearance);
                Embedded(appearance, ref appearanceEditor);
            }

            private static bool SupportsAppearance(Component value) => value is Outline3DBase || value is RendererOutlineBase || value is GraphicOutlineBase;

            private static IEnumerable<Component> SelectedAppearance() {
                foreach (var value in Selection.objects) {
                    if (value is Component selectedComponent && SupportsAppearance(selectedComponent)) yield return selectedComponent;
                    else if (value is GameObject gameObject)
                        foreach (var childComponent in gameObject.GetComponents<Component>()) if (SupportsAppearance(childComponent)) yield return childComponent;
                }
            }

            private static T Pick<T>(string label, T[] values, T current) where T : Object {
                if (values.Length == 0) { EditorGUILayout.LabelField(label, "None"); return null; }
                var index = Array.IndexOf(values, current);
                var labels = values.Select(value => value.name + " — " + AssetDatabase.GetAssetPath(value)).ToArray();
                return values[EditorGUILayout.Popup(label, Math.Max(0, index), labels)];
            }

            private static void DrawOwner(Object value) {
                if (!value) return;
                using (new EditorGUI.DisabledScope(true)) EditorGUILayout.ObjectField("Editing", value, value.GetType(), false);
                if (GUILayout.Button("Select " + value.name)) { Selection.activeObject = value; EditorGUIUtility.PingObject(value); }
            }

            private static void Embedded(Object value, ref UnityEditor.Editor editor) {
                if (!value) return;
                UnityEditor.Editor.CreateCachedEditor(value, null, ref editor);
                if (!editor) return;
                EditorGUI.BeginChangeCheck();
                editor.OnInspectorGUI();
                if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(value);
            }

            public void Dispose() {
                active = false;
                EditorApplication.projectChanged -= Invalidate;
                Undo.undoRedoPerformed -= Invalidate;
                Selection.selectionChanged -= Invalidate;
                foreach (var editor in new[] { pipelineEditor, rendererEditor, featureEditor, appearanceEditor }) if (editor) Object.DestroyImmediate(editor);
                pipelineEditor = rendererEditor = featureEditor = appearanceEditor = null;
            }
        }
    }
}