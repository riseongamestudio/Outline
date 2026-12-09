using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
namespace RiseOn.Outline {
    [AddComponentMenu("RiseOn/Outline/Renderer Outline")]
    public class RendererOutline : RendererOutlineBase {
        [SerializeField] protected bool includeChildren;
        private readonly List<Renderer> collected = new();
        [SerializeField] protected bool independentOrder = true;
        private SpriteRenderer inObjectTarget;
        private MaterialPropertyBlock properties;
        private bool inObject;
        private OutlineInObjectGate.Padding padding;
        public override void Invalidate() {
            padding = default;
            base.Invalidate();
        }
        private string reason = "Separate requested.";
        public bool IndependentOrder { get => independentOrder; set => independentOrder = value; }
        public override OutlineEffectiveBackend EffectiveBackend => inObject ? OutlineEffectiveBackend.InObject : OutlineEffectiveBackend.Separate;
        public override string Reason => reason;
        private protected override bool SupportsInObject => true;
        protected override void OnEnable() {
            base.OnEnable();
            var renderer = GetComponent<SpriteRenderer>();
            if (renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.shader.name == "RiseOn/Outline/SpriteInObject") {
                ClearBinding(renderer);
            }
        }
        private protected override void ApplyRendering() { base.ApplyRendering(); if (isActiveAndEnabled) UpdateBackend(); }
        private protected override void AfterCaptureUpdate() { UpdateBackend(); }
        protected override void OnDisable() { ClearInObject(); base.OnDisable(); }
        private void ClearInObject() {
            if (inObjectTarget != null) ClearBinding(inObjectTarget);
            inObjectTarget = null;
            inObject = false;
        }

        private void ClearBinding(SpriteRenderer target) {
            properties ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(properties);
            if (properties.GetFloat("_OutlineActive") <= 0) return;
            properties.SetFloat("_OutlineActive", 0);
            properties.SetTexture("_OutlineField", Texture2D.blackTexture);
            target.SetPropertyBlock(properties);
        }
        private void UpdateBackend() {
            var target = GetComponent<SpriteRenderer>();
            if (!CanUseInObject(target) || !HasShownField) {
                ClearInObject();
                ShowSeparate(true);
                return;
            }
            if (inObjectTarget != target) ClearInObject();
            inObjectTarget = target; properties ??= new MaterialPropertyBlock(); target.GetPropertyBlock(properties);
            var frame = capture.Frame;
            // Match both the rasterized vertices and field UVs of the Separate quad.
            var bounds = SeparateBounds;
            var art = target.sprite.bounds;
            var artUv = DataUtility.GetOuterUV(target.sprite);
            properties.SetVector("_OutlineQuad", new Vector4(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y));
            properties.SetVector("_OutlineArtBounds", new Vector4(art.min.x, art.min.y, art.size.x, art.size.y));
            properties.SetVector("_OutlineArtUv", artUv);
            properties.SetFloat("_OutlineActive", 1); properties.SetTexture("_OutlineField", capture.Texture);
            properties.SetVector("_OutlineFieldSize", new Vector4(frame.TexelSize, capture.Texture.width, frame.Width, frame.Height));
            properties.SetVector("_OutlineRanges", new Vector4(OrthoRange.x, OrthoRange.y, WidthRange.x, WidthRange.y));
            properties.SetFloat("_OutlineRadius", frame.MaxRadius); properties.SetVector("_OutlineColor", OutlineInObjectGate.VertexTint(Color));
            target.SetPropertyBlock(properties); inObject = true; ShowSeparate(false);
        }
        private bool CanUseInObject(SpriteRenderer target) {
            reason = "Separate requested.";
            if (Backend is OutlineBackend.Separate) return false;

            reason = "A separate order slot, union, projection, shadow or mask requires C2.";
            if (independentOrder || includeChildren || Projection is not OutlineProjection.LocalPlane || ShadowEnabled
                || MaskInteraction is not SpriteMaskInteraction.None || GetComponents<RendererOutline>().Length != 1
                || EffectiveTargets.Count != 1 || EffectiveTargets[0] != target) return false;

            reason = "Assign the pack SpriteInObject shader explicitly.";
            if (target == null || target.sharedMaterial == null || target.sharedMaterial.shader.name is not "RiseOn/Outline/SpriteInObject") return false;

            // A block on slot 0 replaces the renderer-wide block for this draw.
            properties ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(properties, 0);
            reason = "A material slot property block requires C2.";
            if (!properties.isEmpty) return false;

            reason = "C1 needs the background slot immediately before the sprite in the same sorting layer.";
            if (SortingLayerID != target.sortingLayerID || SortingOrder != target.sortingOrder - 1) return false;

            reason = "C1 requires an unpacked, readable Simple sprite without flip or mask and the default alpha cutoff.";
            var art = target.sprite;
            if (art == null || art.packed || !art.texture.isReadable || target.drawMode is not SpriteDrawMode.Simple
                || target.flipX || target.flipY || target.maskInteraction is not SpriteMaskInteraction.None || AlphaCutoff is not .5f) return false;

            reason = "This sprite, field quality and graphics configuration have no passing C1 image comparison.";
            if (!OutlineInObjectGate.CanUse(OutlineInObjectGate.Combination.Sprite, EffectiveQuality)) return false;

            reason = "C1 requires a positive uniform scale.";
            var scale = target.transform.lossyScale;
            if (scale.x <= 0 || scale.y <= 0 || !Mathf.Approximately(scale.x, scale.y)) return false;
            reason = "C1 requires FullRect sprite geometry.";
            if (!OutlineInObjectGate.IsFullRect(art)) return false;

            var reach = Mathf.Max(WidthRange.x, WidthRange.y) * art.pixelsPerUnit / scale.x;
            return padding.Allows(art, reach, out reason);
        }

        private protected override IEnumerable<Renderer> DefaultTargets => collected;
        public bool IncludeChildren { get => includeChildren; set { includeChildren = value; Invalidate(); } }
        private protected override void CollectTargets() {
            collected.Clear();
            if (includeChildren) GetComponentsInChildren(true, collected);
            else GetComponents(collected);
            collected.RemoveAll(value => !OutlineTargets<Renderer>.IsLiveTarget(value) || !OutlineTargets<Renderer>.Supported(value));
        }
        protected virtual void OnTransformChildrenChanged() { Invalidate(); }
    }
}