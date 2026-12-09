using System;
using System.IO;
using RiseOn.Outline.Editor;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RiseOn.Outline.Tests {
    public static class OutlineRenderSetup {
        public static void Prepare() {
            try {
                var folder = "Assets/OutlineFixture";
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "OutlineFixture");
                var twoD = Environment.GetEnvironmentVariable("RISEON_OUTLINE_RENDERER") == "2D";
                var name = twoD ? "Renderer2D" : "Universal";
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(folder + "/" + name + ".asset");
                if (data == null) {
                    data = twoD ? ScriptableObject.CreateInstance<Renderer2DData>() : ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(data, folder + "/" + name + ".asset");
                    if (!twoD) OutlineSettings.AddFeature(data);
                }
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(folder + "/" + name + "Pipeline.asset");
                if (pipeline == null) { pipeline = UniversalRenderPipelineAsset.Create(data); AssetDatabase.CreateAsset(pipeline, folder + "/" + name + "Pipeline.asset"); }
                PlayerSettings.colorSpace = ColorSpace.Linear;
                pipeline.supportsCameraDepthTexture = true; pipeline.msaaSampleCount = 1;
                GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
                var global = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
                if (global == null) {
                    AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(pipeline), ImportAssetOptions.ForceUpdate);
                    global = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
                    if (global == null) throw new InvalidOperationException("Unity has not created URP Global Settings for the selected pipeline.");
                }
                OutlineSettings.AddResources(global);
                EditorUtility.SetDirty(pipeline); AssetDatabase.SaveAssets();
                File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath,"../fixture-setup.json")), "{\"ok\":true,\"renderer\":\"" + name + "\"}");
                EditorApplication.Exit(0);
            } catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(3); }
        }
    }
}