using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Outline.Editor {
    [CustomEditor(typeof(CapturedOutline), true), CanEditMultipleObjects]
    internal sealed class CapturedTargetsInspector : OutlineTargetsInspector { }

    [CustomEditor(typeof(Outline3DBase), true), CanEditMultipleObjects]
    internal sealed class DepthTargetsInspector : OutlineTargetsInspector { }

    internal abstract class OutlineTargetsInspector : OdinEditor {
        public override void OnInspectorGUI() {
            base.OnInspectorGUI();
            foreach (var owner in targets) {
                using var serialized = new SerializedObject(owner);
                var defaults = serialized.FindProperty("targets");
                if (defaults == null) continue;
                for (var i = 0; i < defaults.arraySize; ++i) {
                    var member = defaults.GetArrayElementAtIndex(i).objectReferenceValue as Component;
                    var issue = OutlineTargetsValidator.GetIssue((Component)owner, member);
                    if (issue != null) EditorGUILayout.HelpBox($"{owner.name}: {issue}", MessageType.Warning);
                }
            }
        }

    }

    internal static class OutlineTargetsValidator {
        internal static string GetIssue(Component owner, Component member) {
            if (member == null) return "Defaults contains a null or missing target.";
            if (member.GetComponent<OutlineOutput>() != null) return "Defaults cannot reference generated Outline output.";
            if (EditorUtility.IsPersistent(member) && AssetDatabase.GetAssetPath(member) != AssetDatabase.GetAssetPath(owner))
                return "Defaults cannot reference a target from a different prefab asset.";
            if (owner is Outline3DBase && member is not MeshRenderer) return "3D Defaults require MeshRenderer targets.";
            if (owner is RendererOutlineBase && member is not (SpriteRenderer or MeshRenderer))
                return "Sticker Defaults require SpriteRenderer or MeshRenderer targets.";
            if (member is Graphic graphic && !SameContext(owner, graphic))
                return "UI members must share the drawer's Canvas and Mask/RectMask2D context.";
            return null;
        }

        internal static bool SameContext(Component drawer, Graphic member) {
            if (drawer.GetComponentInParent<Canvas>() != member.canvas) return false;
            return drawer.GetComponentInParent<Mask>() == member.GetComponentInParent<Mask>()
                && drawer.GetComponentInParent<RectMask2D>() == member.GetComponentInParent<RectMask2D>();
        }
    }
}