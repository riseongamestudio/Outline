using UnityEngine;
using UnityEngine.UI;
namespace RiseOn.Outline {
    internal static class OutlineGraphicGate {
        internal static OutlineInObjectGate.Combination GetCombination(Image image) {
            var combination = OutlineInObjectGate.Combination.Graphic;
            var sortingCanvas = MaskUtilities.FindRootSortOverrideCanvas(image.transform);
            if (MaskUtilities.GetStencilDepth(image.transform, sortingCanvas) > 0)
                combination |= OutlineInObjectGate.Combination.Stencil;
            if (MaskUtilities.GetRectMaskForClippable(image) != null)
                combination |= OutlineInObjectGate.Combination.RectClip;
            return combination;
        }

        internal static bool AllowsSharedSlot(Image image) {
            if (image.type is not Image.Type.Simple || image.preserveAspect || image.useSpriteMesh || image.color != Color.white
                || image.GetComponent<Mask>() != null || image.GetComponent<RectMask2D>() != null
                || image.GetComponent<Canvas>() != null || image.GetComponent<CanvasGroup>() != null) return false;
            foreach (var group in image.GetComponentsInParent<CanvasGroup>())
                if (group.alpha is not 1f) return false;
            return true;
        }
    }
}