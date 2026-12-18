using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Sprites;
namespace RiseOn.Outline {
    [AddComponentMenu("RiseOn/Outline/Graphic Outline")]
    public class GraphicOutline : GraphicOutlineBase {
        [SerializeField] protected bool includeChildren;
        private readonly List<Graphic> collected = new();
        [SerializeField] protected bool independentOrder = true;
        private Image inObjectTarget;
        [SerializeField, HideInInspector] private Material authoredMaterial;
        private Material original;
        private Material instance;
        private bool inObject;
        // Material override tags are not shader inputs. Keep the full owner identity so two owners can never
        // inherit one another's C1 material through a 32-bit hash collision.
        private const string OwnerTag = "RiseOn.Outline.Owner";
        private string OwnerIdentity {
            get {
#if UNITY_6000_7_OR_NEWER
                return GetEntityId().ToString();
#else
                return GetInstanceID().ToString();
#endif
            }
        }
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
        private protected override void OnCaptureStateChanged() {
            if (!inObject || instance == null || inObjectTarget == null) return;
            var image = inObjectTarget;
            if (image.material == instance && HasShownField && CanUseInObject(image, out var toLocal, out var geometry)) {
                BindField(image, toLocal, geometry);
                return;
            }

            // Material changes are deferred until LateUpdate. The current Canvas rebuild needs the Separate ring.
            instance.SetFloat("_C1Active", 0);
            var rendered = image.canvasRenderer.GetMaterial();
            if (rendered != null && rendered.HasProperty("_C1Active")) rendered.SetFloat("_C1Active", 0);
            inObject = false;
            SuppressDuringCapture(false);
        }
        protected override void OnEnable() {
            var image = GetComponent<Image>();
            if (image != null && image.material != null && image.material.shader.name == "RiseOn/Outline/GraphicInObject") {
                var inherited = image.material.GetTag(OwnerTag, false, "") is { Length: > 0 } owner && owner != OwnerIdentity;
                if (inherited && authoredMaterial != null) image.material = authoredMaterial;
                else if (!inherited) authoredMaterial = image.material;
            }
            base.OnEnable();
        }
        private protected override void ApplyRendering() { base.ApplyRendering(); if (isActiveAndEnabled) UpdateBackend(); }
        protected override void LateUpdate() { base.LateUpdate(); UpdateBackend(); }
        protected override void OnDisable() { ClearInObject(); base.OnDisable(); }
        private void ClearInObject() {
            if (inObjectTarget != null && inObjectTarget.material == instance) { inObjectTarget.material = original; inObjectTarget.SetMaterialDirty(); }
            OutlineMask.SafeDestroy(instance); instance = null; original = null; inObjectTarget = null; inObject = false; SuppressSeparate(false);
        }
        private void UpdateBackend() {
            var image = GetComponent<Image>();
            if (!CanUseInObject(image, out var toLocal, out var geometry) || !HasShownField) {
                ClearInObject();
                return;
            }

            if (inObjectTarget != image || instance == null || image.material != instance) {
                ClearInObject();
                inObjectTarget = image;
                original = image.material;
                authoredMaterial = original;
                instance = new Material(original) { hideFlags = HideFlags.HideAndDontSave };
                instance.SetOverrideTag(OwnerTag, OwnerIdentity);
                image.material = instance;
                image.SetMaterialDirty();
            }
            BindField(image, toLocal, geometry);
            inObject = true;
            SuppressSeparate(true);
        }

        private bool CanUseInObject(Image image, out float toLocal, out Bounds geometry) {
            toLocal = 1;
            geometry = default;
            reason = "Separate requested.";
            if (Backend is OutlineBackend.Separate) return false;

            reason = "A separate hierarchy slot, union or shadow requires C2.";
            if (independentOrder || includeChildren || ShadowEnabled || AlphaCutoff is not .5f
                || GetComponents<GraphicOutline>().Length != 1 || EffectiveTargets.Count != 1 || EffectiveTargets[0] != image) return false;

            reason = "Assign the pack GraphicInObject shader explicitly.";
            if (image == null || image.material == null || image.material.shader.name is not "RiseOn/Outline/GraphicInObject") return false;

            reason = "This UI clipping context, field quality and graphics configuration have no passing C1 image comparison.";
            if (!OutlineInObjectGate.CanUse(OutlineGraphicGate.GetCombination(image), EffectiveQuality)) return false;

            reason = "C1 requires a white Simple Image with the same clipping as its outline.";
            if (!Maskable || !image.maskable || !OutlineGraphicGate.AllowsSharedSlot(image)) return false;

            reason = "C1 requires an unpacked, readable sprite and nonempty Image geometry.";
            var art = image.overrideSprite;
            var canvas = image.canvas;
            if (art == null || art.packed || !art.texture.isReadable || canvas == null || DataUtility.GetPadding(art) != Vector4.zero)
                return false;

            var mesh = GraphicSource.GetMesh(image);
            if (mesh == null || mesh.vertexCount is not 4) return false;
            geometry = mesh.bounds;
            if (geometry.size.x <= 0 || geometry.size.y <= 0) return false;

            toLocal = CanvasToLocal();
            var reach = Width * toLocal * Mathf.Max(art.rect.width / geometry.size.x, art.rect.height / geometry.size.y);
            return padding.Allows(art, reach, out reason);
        }

        private void BindField(Image image, float toLocal, Bounds geometry) {
            var frame = capture.Frame;
            var fieldSpan = frame.TexelSize * capture.Texture.width;
            var art = DataUtility.GetOuterUV(image.overrideSprite);
            var artSpan = new Vector2(art.z - art.x, art.w - art.y);

            // Canvas batching can submit positions in canvas space. The mesh UVs keep the Image-local mapping.
            var scale = Vector2.Scale((Vector2)geometry.size / fieldSpan, new Vector2(1 / artSpan.x, 1 / artSpan.y));
            var offset = ((Vector2)geometry.min - frame.Origin) / fieldSpan - Vector2.Scale(scale, new Vector2(art.x, art.y));
            var fieldUv = new Vector4(scale.x, scale.y, offset.x, offset.y);
            ApplyBinding(instance, toLocal, fieldUv);
            var rendered = image.materialForRendering;
            if (rendered != null && rendered != instance) ApplyBinding(rendered, toLocal, fieldUv);
        }

        private void ApplyBinding(Material material, float toLocal, Vector4 fieldUv) {
            var frame = capture.Frame;
            material.SetFloat("_C1Active", 1);
            material.SetTexture("_OutlineField", capture.Texture);
            material.SetVector("_C1FieldUV", fieldUv);
            material.SetFloat("_C1FieldSize", capture.Texture.width);
            material.SetVector("_C1Extent", new Vector4(frame.Width, frame.Height, 0, 0));
            material.SetFloat("_C1Radius", Mathf.Min(Width * toLocal / frame.TexelSize, frame.MaxRadius));
            material.SetColor("_C1Color", Color);
        }
        private protected override IEnumerable<Graphic> DefaultTargets => collected;
        public bool IncludeChildren { get => includeChildren; set { includeChildren = value; Invalidate(); } }
        private protected override void CollectTargets() {
            collected.Clear();
            if (includeChildren) GetComponentsInChildren(true, collected);
            else GetComponents(collected);
            collected.RemoveAll(value => !OutlineTargets<Graphic>.IsLiveTarget(value) || !OutlineTargets<Graphic>.Supported(value));
        }
        protected virtual void OnTransformChildrenChanged() { Invalidate(); }
    }
}