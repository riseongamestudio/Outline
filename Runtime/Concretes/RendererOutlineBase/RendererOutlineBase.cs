using System.Collections.Generic;
using RiseOn.Utils;
using Sirenix.OdinInspector;
using UnityEngine;

namespace RiseOn.Outline {
    /// <summary>
    /// Outlines the merged silhouette of a group of renderers, sprites or meshes.<br/>
    /// The SpriteRenderer that draws it is spawned hidden under this transform when the component wakes; color, sorting and mask interaction are set here and handed to it.<br/>
    /// The silhouette is captured in this transform's local space in the LateUpdate after <see cref="SetTargets"/>, which runs after constraints have moved it onto the group, and again as often as the performance profile says; the outline shows once the field is built.
    /// </summary>
    [HideMonoScript]
    public abstract class RendererOutlineBase : CapturedOutline, IRendererOutline {
        internal const string OutlineShader = "RiseOn/Outline/RendererOutlineBase";

        private static readonly int orthoRangeId = Shader.PropertyToID("_OrthoRange");
        private static readonly int widthRangeId = Shader.PropertyToID("_WidthRange");
        private static readonly int texelSizeId = Shader.PropertyToID("_TexelSize");
        private static readonly int maxRadiusId = Shader.PropertyToID("_MaxRadius");
        private static readonly int fieldSizeId = Shader.PropertyToID("_FieldSize");
        private static readonly int frameSizeId = Shader.PropertyToID("_FrameSize");
        private static readonly int shadowColorId = Shader.PropertyToID("_ShadowColor");
        private static readonly int shadowDirectionId = Shader.PropertyToID("_ShadowDirection");
        private static readonly int shadowDistanceRangeId = Shader.PropertyToID("_ShadowDistanceRange");
        private static readonly int shadowSoftnessRangeId = Shader.PropertyToID("_ShadowSoftnessRange");
        private static readonly int shadowLevelsId = Shader.PropertyToID("_ShadowLevels");
        private static readonly int shadowSpreadRangeId = Shader.PropertyToID("_ShadowSpreadRange");

        // Orthographic sizes at which every range below takes its .x and its .y; interpolated between, held outside. One
        // range for the outline and the shadow, so the two keep their proportions at every zoom.
        [SerializeField, SectionGroup("Visual"), PropertyOrder(-1)]
        protected Vector2 orthoRange = new(3, 10);

        // World width at the two ends of orthoRange. The larger one is the padding each capture reserves, to which the
        // shadow's reach adds while it shows; the shadow is also grown by the width, so then it takes a new capture.
        [SerializeField, SectionGroup("Visual/Outline")]
        protected Vector2 widthRange = new(.05f, .2f);

        // A soft shadow of silhouette and outline together, as if the group were a sticker lifted off the scene; the
        // checkbox in the Shadow foldout's header.
        [SerializeField, SectionGroup("Visual/Shadow", Toggle = nameof(shadowEnabled))]
        protected bool shadowEnabled;

        // Moved one way, or spread all around; the settings of the other kind are hidden.
        [SerializeField, SectionGroup("Visual/Shadow"), LabelText("Type")]
        protected OutlineShadowType shadowType;

        // Its alpha is scaled by the outline color's, so fading the outline fades the shadow too.
        [SerializeField, SectionGroup("Visual/Shadow"), LabelText("Color")]
        protected Color shadowColor = new(0, 0, 0, .5f);

        // The way the shadow falls along the world axes, the screen's when the camera is not rotated, whatever the group's
        // rotation or flip.
        [SerializeField, SectionGroup("Visual/Shadow"), LabelText("Direction"), ShowIf(nameof(IsDirectional)), Indent]
        protected DirectionExt shadowDirection = new(Direction.Down);

        // World distance the shadow falls at the two ends of orthoRange.
        [SerializeField, SectionGroup("Visual/Shadow"), LabelText("Distance Range"), ShowIf(nameof(IsDirectional)), Indent]
        protected Vector2 shadowDistanceRange = new(.12f, .48f);

        // World distance the shadow's edge fades out over at the two ends of orthoRange. Baked at capture as three blur
        // levels, at the two ends of orthoRange and one zoom between, so changing it takes a new capture.
        [SerializeField, SectionGroup("Visual/Shadow"), LabelText("Softness Range"), MinValue(0), ShowIf(nameof(IsDirectional)), Indent]
        protected Vector2 shadowSoftnessRange = new(.12f, .48f);

        // World distance a spread shadow reaches past the outline at the two ends of orthoRange; part of the padding, so
        // changing it takes a new capture.
        [SerializeField, SectionGroup("Visual/Shadow"), LabelText("Spread Range"), MinValue(0), ShowIf(nameof(IsSpread)), Indent]
        protected Vector2 shadowSpreadRange = new(.15f, .6f);

        [SerializeField, SectionGroup("Visual/Advanced", Foldable = true, Closed = true), ValueDropdown(nameof(SortingLayers))]
        protected int sortingLayerID;

        // Renderers keep the order in 16 bits and wrap anything outside; Unity's own inspector clamps, so this one does too.
        [SerializeField, SectionGroup("Visual/Advanced"), MinValue(short.MinValue), MaxValue(short.MaxValue)]
        protected int sortingOrder;

        [SerializeField, SectionGroup("Visual/Advanced")]
        protected SpriteMaskInteraction maskInteraction;

        [SerializeField] protected OutlineProjection projection;
        [SerializeField] protected Camera viewCamera;
        private Matrix4x4 pendingBasis;
        private Matrix4x4 viewBasis;
        private int geometryHash;
        private bool hasValidView;
        private OutlineProjection activeProjection;
        private Camera activeViewCamera;
        public OutlineProjection Projection { get => projection; set { projection = value; Invalidate(); } }
        public Camera ViewCamera { get => viewCamera; set { viewCamera = value; Invalidate(); } }
        private protected override Matrix4x4 CaptureMatrix => projection is OutlineProjection.LocalPlane ? base.CaptureMatrix : pendingBasis.inverse;
        private readonly RendererSource source = new();
        private readonly OutlineTargets<Renderer> membership = new();
        private protected abstract IEnumerable<Renderer> DefaultTargets { get; }
        private protected OutlineTargets<Renderer> Membership => membership;
        [ShowInInspector, ReadOnly, HideInEditorMode, LabelText("Effective")]
        public IReadOnlyList<Renderer> EffectiveTargets => membership.Effective;
        private protected virtual bool SupportsInObject => false;
        [SerializeField, SectionGroup("Visual/Advanced"), ShowIf(nameof(SupportsInObject))]
        private OutlineBackend backend = OutlineBackend.Separate;
        public OutlineBackend Backend { get => backend; set => backend = value; }
        [ShowInInspector, ReadOnly, SectionGroup("Visual/Advanced")]
        public virtual OutlineEffectiveBackend EffectiveBackend => OutlineEffectiveBackend.Separate;
        [ShowInInspector, ReadOnly, SectionGroup("Visual/Advanced")]
        public virtual string Reason => "Groups always draw a separate outline.";
        public override void Invalidate() {
            if (IsDisposed) return;
            CollectTargets();
            RequestCapture(membership.Scan(DefaultTargets));
        }
        private protected virtual void CollectTargets() { }
        private protected void RefreshMembership() {
            if (IsDisposed) return;
            membership.Scan(DefaultTargets);
            RequestCapture(true);
        }
        private void ScanMembership() {
            if (membership.Scan(DefaultTargets)) RequestCapture(true);
        }


        private SpriteRenderer spriteRenderer;
        private Sprite sprite;
        private OutlineFrame spriteFrame;
        private bool shown;
        private protected bool HasShownField => shown;
        private protected Bounds SeparateBounds => sprite.bounds;
        private protected void ShowSeparate(bool value) { if (spriteRenderer != null) spriteRenderer.enabled = value && shown && isActiveAndEnabled; }

        // Where between the ends of orthoRange the capture in flight bakes its middle blur level, and in w whether it
        // bakes any, handed to the shader with the field that holds them.
        private Vector4 capturedLevels;

        public int SortingLayerID {
            get => sortingLayerID;
            set {
                sortingLayerID = value;
                ApplyRendering();
            }
        }

        public int SortingOrder {
            get => sortingOrder;
            set {
                sortingOrder = value;
                ApplyRendering();
            }
        }

        public SpriteMaskInteraction MaskInteraction {
            get => maskInteraction;
            set {
                maskInteraction = value;
                ApplyRendering();
            }
        }

        public Vector2 OrthoRange {
            get => orthoRange;
            set {
                orthoRange = value;
                ApplySettings();
            }
        }

        public Vector2 WidthRange {
            get => widthRange;
            set {
                widthRange = value;
                ApplySettings();
            }
        }

        // Turning the shadow on or off takes a new capture, into a field with the blur or without it.
        public bool ShadowEnabled {
            get => shadowEnabled;
            set {
                shadowEnabled = value;
                ApplySettings();
            }
        }

        public Color ShadowColor {
            get => shadowColor;
            set {
                shadowColor = value;
                ApplySettings();
            }
        }

        // Switching between the kinds takes a new capture: only a directional shadow bakes blur levels.
        public OutlineShadowType ShadowType {
            get => shadowType;
            set {
                shadowType = value;
                ApplySettings();
            }
        }

        public Vector2 ShadowSpreadRange {
            get => shadowSpreadRange;
            set {
                shadowSpreadRange = value;
                ApplySettings();
            }
        }

        public DirectionExt ShadowDirection {
            get => shadowDirection;
            set {
                shadowDirection = value;
                ApplyRendering();
            }
        }

        public Vector2 ShadowDistanceRange {
            get => shadowDistanceRange;
            set {
                shadowDistanceRange = value;
                ApplySettings();
            }
        }

        // A new softness is baked by the next capture, which is due once this one has landed.
        public Vector2 ShadowSoftnessRange {
            get => shadowSoftnessRange;
            set {
                shadowSoftnessRange = value;
                ApplySettings();
            }
        }

        private protected override string ShaderName => OutlineShader;

        private bool HasShadow => shadowEnabled;
        private bool IsDirectional => shadowType is OutlineShadowType.Directional;
        private bool IsSpread => shadowType is OutlineShadowType.Spread;

        // The ring's width is picked in the shader for the zoom; the larger end is what a capture must make room for, plus
        // the shadow's farthest reach while it shows: a directional one's distance and softness, past the outline it is
        // grown by, or a spread one's reach. The frame pads every side alike, so a directional shadow's far side costs
        // texels too.
        private protected override float CaptureWidth {
            get {
                var width = Mathf.Max(widthRange.x, widthRange.y);

                if (!HasShadow) return width;
                if (IsSpread) return width + Mathf.Max(shadowSpreadRange.x, shadowSpreadRange.y);

                return width + Mathf.Max(shadowDistanceRange.x, shadowDistanceRange.y) + Mathf.Max(shadowSoftnessRange.x, shadowSoftnessRange.y);
            }
        }

        private protected override OutlineShadowType? ShadowVariant => HasShadow ? shadowType : null;

        private protected override int BlurLevels => HasShadow && IsDirectional ? 3 : 0;

        // The three blur levels are three zooms: the two ends of orthoRange and one between, each grown by the outline's
        // width and blurred to the shadow's softness at that zoom, for the shader to blend by zoom. The one between is
        // where the softness is the geometric mean of the ends, so that neighboring levels are at most twice apart in
        // softness for a range up to 4:1, which keeps them close where the shader's logit blend is only approximate
        // (corners, thin parts); the sharper end is taken as no less than a sixteenth of the softer for the mean, so an
        // end at 0 still gets a level between.
        private float MiddleZoom {
            get {
                var near = shadowSoftnessRange.x;
                var far = shadowSoftnessRange.y;

                if (Mathf.Approximately(near, far)) return .5f;

                var softest = Mathf.Max(near, far);
                var mean = Mathf.Sqrt(Mathf.Max(Mathf.Min(near, far), softest / 16) * softest);

                return Mathf.Clamp01((mean - near) / (far - near));
            }
        }

        private protected override Vector3 BlurSoftness => BlurLevels > 0
            ? new Vector3(shadowSoftnessRange.x, Mathf.Lerp(shadowSoftnessRange.x, shadowSoftnessRange.y, MiddleZoom), shadowSoftnessRange.y)
            : Vector3.zero;

        private protected override Vector3 BlurGrowth => BlurLevels > 0
            ? new Vector3(widthRange.x, Mathf.Lerp(widthRange.x, widthRange.y, MiddleZoom), widthRange.y)
            : Vector3.zero;

        protected virtual void OnEnable() {
            if (IsDisposed) { enabled = false; return; }
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += BeforeCamera;
            CollectTargets();
            RefreshMembership();
        }

        protected virtual void OnDisable() {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            capture.Restart(false);
            Report(OutlineStatus.Inactive,"The owner is disabled.");
            Hide();
        }

        public override void Dispose() {
            if (IsDisposed) return;
            base.Dispose(); membership.Clear(); source.Set(System.Array.Empty<Renderer>());
            OutlineMask.SafeDestroy(sprite); sprite = null;
        }

        private void RequestCapture(bool clearShown) {
            source.Set(membership.Effective);
            capture.Restart(source.Count > 0);
            if (membership.HasUnsupportedTargets && source.Count == 0)
                Report(OutlineStatus.Unsupported, "No supported live Renderer targets. Check target type, asset references and generated outputs.");
            else Report(source.Count > 0 ? OutlineStatus.Pending : OutlineStatus.NoTargets, source.Count > 0 ? "Capture requested." : "The target set is empty.");

            if (!clearShown) return;

            // The old outline belongs to the old group; the new one shows once its field lands.
            Hide();
        }

        private void BeforeCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera) {
            if (projection is OutlineProjection.ViewCamera && camera == viewCamera && isActiveAndEnabled) UpdateCapture();
        }

        private void LateUpdate() { UpdateCapture(); }

        private protected virtual void AfterCaptureUpdate() { }

        private void UpdateCapture() {
            UpdateField();
            AfterCaptureUpdate();
        }

        private void UpdateField() {
            ScanMembership();
            if (material == null) return;
            if (projection != activeProjection || viewCamera != activeViewCamera) {
                activeProjection = projection;
                activeViewCamera = viewCamera;
                hasValidView = false;
                capture.Restart(source.Count > 0);
                Hide();
            }
            if (projection is OutlineProjection.ViewCamera) {
                if (viewCamera == null || !viewCamera.orthographic) {
                    if (hasValidView) capture.Restart(source.Count > 0);
                    hasValidView = false;
                    Hide();
                    Report(OutlineStatus.Unsupported, "ViewCamera requires an explicitly assigned orthographic camera.");
                    return;
                }
                var bounds = new Bounds();
                var any = false;
                var hash = 0;
                foreach (var target in EffectiveTargets) {
                    if (!OutlineTargets<Renderer>.Active(target)) continue;
                    if (any) bounds.Encapsulate(target.bounds); else bounds = target.bounds;
                    any = true;
                    hash = unchecked(hash * 397 ^ target.localToWorldMatrix.GetHashCode());
                }

                // Pan and zoom do not change the orthographic silhouette. A new basis or geometry queues a capture
                // behind the one in flight. The uploaded field always uses the basis it was captured with.
                var next = Matrix4x4.TRS(bounds.center, viewCamera.transform.rotation, Vector3.one);
                if (!hasValidView || next != viewBasis || hash != geometryHash) capture.MarkOutdated();
                hasValidView = true;
                viewBasis = next;
                geometryHash = hash;
            }
            // A capture in flight is never restarted: an inspector change waits for it to land, then takes the latest values.
            // An immediate one lands right away, so it shows in this frame.
            if (capture.IsDue) Capture(this);
            if (capture.TryUpload()) Show(this);
            ReportReadbackFailure();

            // LateUpdate runs after this frame's constraints, so the transform already sits on the group. A new field
            // texture leaves the shown sprite pointing at the old one, so it hides until the next lands.
            static void Capture(RendererOutlineBase context) {
                var worldPerLocal = context.projection is OutlineProjection.ViewCamera ? 1 : context.transform.localToWorldMatrix.GetColumn(0).magnitude;

                context.pendingBasis = context.viewBasis;
                context.capturedLevels = new Vector4(context.MiddleZoom, 0, 0, context.BlurLevels > 0 ? 1 : 0);

                var (captured, reallocated) = context.RunCapture(context.source, 1 / worldPerLocal);

                if (!captured || reallocated) context.Hide();
                if (!captured) context.Report(OutlineStatus.NotVisible,"No active drawable bounds or the local scale is collapsed.");
            }

            // A sprite over the frame's texels from the first center to the last: its corners sit on texel centers, so
            // bilinear sampling never reaches the texels outside this frame. A rect that starts half a texel in costs a
            // few microseconds, where OverrideGeometry for the same corners took about 190 (measured in the Editor).
            // One pixel per texel, and the pivot on this transform's origin so that the sprite's local space is this
            // transform's; pivot and pixels per unit only exist at creation, so each capture over a new frame makes its own.
            static void Show(RendererOutlineBase context) {
                var frame = context.capture.Frame;

                if (context.sprite == null || context.sprite.texture != context.capture.Texture || !frame.Matches(context.spriteFrame)) {
                    CreateSprite(context, frame);
                }

                context.material.SetFloat(fieldSizeId, context.capture.Texture.width);
                context.material.SetFloat(texelSizeId, frame.TexelSize);
                context.material.SetFloat(maxRadiusId, frame.MaxRadius);
                context.material.SetVector(frameSizeId, new Vector2(frame.Width, frame.Height));
                context.material.SetVector(shadowLevelsId, context.capturedLevels);

                if (context.projection is OutlineProjection.ViewCamera) {
                    var basis = context.pendingBasis;
                    context.material.SetFloat("_OutlineViewProjection", 1);
                    context.material.SetVector("_OutlineOriginWS", basis.GetColumn(3));
                    context.material.SetVector("_OutlineRightWS", basis.GetColumn(0));
                    context.material.SetVector("_OutlineUpWS", basis.GetColumn(1));
                    var center = new Vector3(frame.Origin.x + frame.Width * frame.TexelSize * .5f, frame.Origin.y + frame.Height * frame.TexelSize * .5f, 0);
                    var half = new Vector2(frame.Width, frame.Height) * frame.TexelSize * .5f;
                    var bounds = new Bounds(basis.MultiplyPoint3x4(center), Vector3.zero);
                    for (var i = 0; i < 4; ++i) bounds.Encapsulate(basis.MultiplyPoint3x4(center + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, 0)));
                    bounds.Expand(.001f);
                    context.spriteRenderer.bounds = bounds;
                } else {
                    context.material.SetFloat("_OutlineViewProjection", 0);
                    context.spriteRenderer.ResetBounds();
                }
                context.Report(OutlineStatus.Ready,"Field uploaded.");
                context.shown = true;
                context.spriteRenderer.enabled = true;
            }

            static void CreateSprite(RendererOutlineBase context, in OutlineFrame frame) {
                var span = new Vector2(frame.Width - 1, frame.Height - 1);

                var sprite = Sprite.Create(
                    context.capture.Texture
                  , new Rect(new Vector2(.5f, .5f), span)
                  , -(frame.Origin / frame.TexelSize + new Vector2(.5f, .5f)) / span
                  , 1 / frame.TexelSize
                  , 0
                  , SpriteMeshType.FullRect
                  , Vector4.zero
                  , false);

                sprite.name = "Outline";
                sprite.hideFlags = HideFlags.HideAndDontSave;

                context.spriteRenderer.sprite = sprite;
                OutlineMask.SafeDestroy(context.sprite);
                context.sprite = sprite;
                context.spriteFrame = frame;
            }
        }

        private protected override void Spawn() {
            spriteRenderer = SpawnChild(typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            spriteRenderer.sharedMaterial = material;
            spriteRenderer.enabled = false;
        }

        // The zoom range goes to the material, the rest to the spawned renderer; the color tints the white ring the
        // shader draws, as a sprite's color does.
        private protected override void ApplyRendering() {
            if (spriteRenderer == null) return;

            if (ApplyShadowKeywords()) spriteRenderer.sharedMaterial = material;

            material.SetVector(orthoRangeId, orthoRange);
            material.SetVector(widthRangeId, widthRange);
            material.SetColor(shadowColorId, shadowColor);
            material.SetVector(shadowDirectionId, shadowDirection.ToVector2());
            material.SetVector(shadowDistanceRangeId, shadowDistanceRange);
            material.SetVector(shadowSoftnessRangeId, shadowSoftnessRange);
            material.SetVector(shadowSpreadRangeId, shadowSpreadRange);

            spriteRenderer.color = color;
            spriteRenderer.sortingLayerID = sortingLayerID;
            spriteRenderer.sortingOrder = sortingOrder;
            spriteRenderer.maskInteraction = maskInteraction;
        }

        private void Hide() {
            shown = false;
            if (spriteRenderer != null) spriteRenderer.enabled = false;
        }

        private static IEnumerable<ValueDropdownItem<int>> SortingLayers() {
            foreach (var layer in SortingLayer.layers) yield return new ValueDropdownItem<int>(layer.name, layer.id);
        }
    }
}