using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;
namespace RiseOn.Outline {
    internal static class OutlineInObjectGate {
        [Flags]
        internal enum Combination {
            Sprite = 1,
            Graphic = 2,
            Stencil = 4,
            RectClip = 8
        }

#if UNITY_EDITOR
        internal static (Combination combination, OutlineQuality quality)? candidateUnderTest;
#endif

        internal static bool CanUse(Combination combination, OutlineQuality quality) {
#if UNITY_EDITOR
            if (candidateUnderTest == (combination, quality)) return true;
#endif
            return IsVerified(combination, quality);
        }

        internal static bool IsVerified(Combination combination, OutlineQuality quality) {
            return combination is Combination.Sprite or Combination.Graphic
                && quality is OutlineQuality.Exact or OutlineQuality.Fast
                && QualitySettings.activeColorSpace is ColorSpace.Linear
                && SystemInfo.graphicsDeviceType is GraphicsDeviceType.Direct3D11;
        }

        internal static Color VertexTint(Color value) {
            if (QualitySettings.activeColorSpace is ColorSpace.Linear) value = value.linear;
            return (Color32)value;
        }
        internal static bool IsFullRect(Sprite sprite) {
            var vertices = sprite.GetVertexAttribute<Vector3>(VertexAttribute.Position);
            var indices = sprite.GetIndices();
            if (vertices.Length is not 4 || indices.Length is not 6) return false;

            var rect = sprite.rect;
            var pixelsPerUnit = sprite.pixelsPerUnit;
            var pivot = sprite.pivot;
            Span<int> cornerBits = stackalloc int[4];
            var corners = 0;
            for (var i = 0; i < vertices.Length; ++i) {
                var pixel = (Vector2)vertices[i] * pixelsPerUnit + pivot;
                var right = Mathf.Abs(pixel.x - rect.width) < .01f;
                var top = Mathf.Abs(pixel.y - rect.height) < .01f;
                if ((!right && Mathf.Abs(pixel.x) >= .01f) || (!top && Mathf.Abs(pixel.y) >= .01f)) return false;

                var cornerBit = 1 << ((right ? 1 : 0) + (top ? 2 : 0));
                cornerBits[i] = cornerBit;
                corners |= cornerBit;
            }
            if (corners is not 0b1111) return false;

            var firstTriangle = cornerBits[indices[0]] | cornerBits[indices[1]] | cornerBits[indices[2]];
            var secondTriangle = cornerBits[indices[3]] | cornerBits[indices[4]] | cornerBits[indices[5]];
            // The two triangles must cover all four corners and share either diagonal.
            return (firstTriangle | secondTriangle) == corners
                && (firstTriangle & secondTriangle) is 0b1001 or 0b0110;
        }

        internal struct Padding {
            private const string InsufficientPadding = "The art geometry does not cover the complete outline footprint.";

            private (Sprite sprite, Texture2D texture, Rect rect, uint revision)? source;
            private int padding;
            private string failure;

            internal bool Allows(Sprite sprite, float reachInPixels, out string reason) {
                var texture = sprite.texture;
                var rect = sprite.rect;
                var inputs = (sprite, texture, rect, texture.updateCount);
                if (source != inputs) {
                    padding = Read(texture, rect, out failure);
                    source = inputs;
                }

                if (failure != null) {
                    reason = failure;
                    return false;
                }
                if (padding < Mathf.CeilToInt(reachInPixels) + 2) {
                    reason = InsufficientPadding;
                    return false;
                }
                reason = "Padded binary art, sharing its draw slot.";
                return true;
            }

            private static int Read(Texture2D texture, Rect rect, out string failure) {
                var pixels = texture.GetPixels32();
                var width = (int)rect.width;
                var height = (int)rect.height;
                var padding = int.MaxValue;
                for (var y = 0; y < height; ++y) {
                    var row = ((int)rect.y + y) * texture.width + (int)rect.x;
                    for (var x = 0; x < width; ++x) {
                        var alpha = pixels[row + x].a;
                        if (alpha is 0) continue;
                        if (alpha is not 255) {
                            failure = "C1 requires binary source alpha.";
                            return 0;
                        }
                        padding = Mathf.Min(padding, Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y)));
                    }
                }
                failure = padding is int.MaxValue ? InsufficientPadding : null;
                return padding;
            }
        }
    }
}