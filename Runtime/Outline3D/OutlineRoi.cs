using UnityEngine;
namespace RiseOn.Outline {
    internal static class OutlineRoi {
        internal static Rect Conservative(Camera camera, Bounds? bounds, int width, int height, float radius) {
            var full = new Rect(0, 0, width, height);
            if (!bounds.HasValue || !float.IsFinite(radius) || width <= 0 || height <= 0) return full;
            var box = bounds.Value;
            if (!Finite(box.center) || !Finite(box.extents)) return full;
            var min = Vector2.one * float.PositiveInfinity; var max = Vector2.one * float.NegativeInfinity;
            for (var i = 0; i < 8; ++i) {
                var corner = new Vector3((i & 1) == 0 ? box.min.x : box.max.x, (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z);
                var point = camera.WorldToViewportPoint(corner);
                if (!Finite(point) || point.z <= camera.nearClipPlane) return full;
                min = Vector2.Min(min, new Vector2(point.x * width, point.y * height)); max = Vector2.Max(max, new Vector2(point.x * width, point.y * height));
            }
            var padding = Mathf.Ceil(radius) + 1;
            min -= Vector2.one * padding; max += Vector2.one * padding;
            return Rect.MinMaxRect(Mathf.Clamp(Mathf.Floor(min.x), 0, width), Mathf.Clamp(Mathf.Floor(min.y), 0, height), Mathf.Clamp(Mathf.Ceil(max.x), 0, width), Mathf.Clamp(Mathf.Ceil(max.y), 0, height));
        }
        private static bool Finite(Vector3 value) { return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z); }
    }
}