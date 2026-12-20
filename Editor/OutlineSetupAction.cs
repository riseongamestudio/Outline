using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace RiseOn.Outline.Editor {
    [Serializable]
    internal sealed class OutlineRendererInput {
        public string rendererPath = "";
    }

    internal sealed class OutlineSetupAction : ICoreAction {
        internal const string Resources = "outline.resources.apply";
        internal const string Feature = "outline.renderer.addFeature";
        public ActionDescriptor Descriptor { get; }

        internal OutlineSetupAction(string id) {
            if (id is not (Resources or Feature)) throw new ArgumentException("Unknown Outline action.", nameof(id));
            Descriptor = new ActionDescriptor {
                id = id, kind = ActionKind.Mutation, requiresRequestId = true, headless = true, undo = true,
                description = id == Resources ? "Install Outline shaders in the active URP global settings" : "Add OutlineFeature to one configured 3D renderer asset",
                sideEffects = "Saves the reviewed project-owned URP asset using the Project Settings operation."
            };
        }

        Object Owner(string input) {
            if (Descriptor.id == Resources) {
                ActionInput.Parse<EmptyActionInput>(input);
                return GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
            }
            var path = ActionInput.Parse<OutlineRendererInput>(input).rendererPath;
            ActionInput.Require(!string.IsNullOrEmpty(path) && path.StartsWith("Assets/", StringComparison.Ordinal) &&
                path.EndsWith(".asset", StringComparison.Ordinal) && !path.Contains("\\") && !path.Contains(":") &&
                !path.Split('/').Any(p => p is "" or "." or ".."), "Supply rendererPath as the exact project asset path.");
            var renderer = OutlineSettings.RendererData().SingleOrDefault(r => r && AssetDatabase.GetAssetPath(r) == path);
            if (!renderer || renderer is Renderer2DData)
                throw new InvalidOperationException("Choose a configured URP renderer that supports 3D Outline.");
            return renderer;
        }

        static bool Current(Object owner) {
            if (owner is ScriptableRendererData renderer) {
                var features = renderer.rendererFeatures.OfType<OutlineFeature>().ToArray();
                if (features.Length == 0) return false;
                if (!features.Any(f => f && f.isActive))
                    throw new InvalidOperationException("The existing OutlineFeature is inactive. Review its activation in the renderer.");
                return true;
            }
            var resources = GraphicsSettings.GetRenderPipelineSettings<OutlineResources>();
            return OutlineSettings.MissingShaders(OutlineSettings.Families.Sticker | OutlineSettings.Families.Graphic |
                OutlineSettings.Families.Depth, resources) == OutlineSettings.Families.None;
        }

        public ActionPlan Preview(string inputJson) {
            var owner = Owner(inputJson);
            var path = owner ? AssetDatabase.GetAssetPath(owner) : "";
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !File.Exists(path) || !File.Exists(path + ".meta") ||
                !AssetDatabase.IsMainAsset(owner) || AssetDatabase.LoadAllAssetsAtPath(path).Any(o => o && EditorUtility.IsDirty(o)))
                throw new InvalidOperationException("Assign and save a project-owned URP asset before preview.");
            var hash = Hash(path);
            var plan = new ActionPlan {
                actionId = Descriptor.id, inputJson = inputJson, revision = Revision.Current(),
                preparationJson = path + "\n" + hash + "\n" + Hash(path + ".meta")
            };
            if (!Current(owner)) {
                plan.changes.Add(new FileChange(path, hash, "", "update"));
                plan.warnings = new[] { "Unity serializes the renderer or graphics settings during Apply." };
            }
            return plan;
        }

        public ActionResult Apply(ActionPlan plan, string expectedRevision) {
            if (plan == null || plan.actionId != Descriptor.id || string.IsNullOrEmpty(expectedRevision) ||
                expectedRevision != plan.revision || expectedRevision != Revision.Current()) return Error("stalePlan");
            try {
                var reviewed = Preview(plan.inputJson);
                if (plan.preparationJson != reviewed.preparationJson || plan.changes == null ||
                    plan.changes.Count != reviewed.changes.Count) return Error("stalePlan");
                if (reviewed.changes.Count == 0) return new ActionResult { status = "noOp" };
                var edit = reviewed.changes[0];
                var supplied = plan.changes[0];
                if (supplied == null || supplied.path != edit.path || supplied.operation != edit.operation ||
                    supplied.beforeHash != edit.beforeHash || supplied.afterHash != edit.afterHash) return Error("stalePlan");
                if (EditorApplication.isPlayingOrWillChangePlaymode) return Error("unsupportedMode");
                IssueService.RequireMutation();
                var owner = Owner(plan.inputJson);
                if (owner is ScriptableRendererData renderer) OutlineSettings.AddFeature(renderer);
                else OutlineSettings.AddResources((RenderPipelineGlobalSettings)owner);
                edit.afterHash = Hash(edit.path);
                if (edit.afterHash == edit.beforeHash || !Current(owner)) return Error("writeFailed");
                return new ActionResult { status = "applied", changed = true, changes = reviewed.changes, undo = true };
            } catch (ArgumentException) {
                return Error("invalidInput");
            } catch (InvalidOperationException) {
                return Error("needsInput");
            } catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                return Error("writeFailed");
            }
        }

        static ActionResult Error(string code) => new() { status = code, errorCode = code, message = "Check the URP settings and preview the Outline change again." };
        static string Hash(string path) {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
    }
}