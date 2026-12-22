using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RiseOn.Core;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiseOn.Outline {
    public abstract class Outline3DBase : MonoBehaviour, IOutline3D, IDisposable {
        [SerializeField] protected Color color = Color.white;
        [SerializeField, MinValue(0)] protected float width = 3;
        [SerializeField] protected OutlineWidthUnit widthUnit;
        [SerializeField, MinValue(1)] protected float referenceHeight = 1080;
        [SerializeField, MinValue(0)] protected float depthBias = .001f;
        [SerializeField] protected OutlineVisibility visibility;
        [SerializeField] protected Camera targetCamera;
        [SerializeField] protected int priority;
        [SerializeField] protected bool conservativeRoi;
        [SerializeField] protected OutlineCacheMode cacheMode;
        public bool ConservativeRoi { get => conservativeRoi; set => conservativeRoi = value; }
        public OutlineCacheMode CacheMode { get => cacheMode; set { cacheMode = value; Invalidate(); } }
        public ulong ExplicitRevision { get; set; }
        [SerializeField, ShowIf(nameof(UsesExplicitRevision)), Tooltip("Async spreads five jumps across three frames for cached Visible outlines over 4 through 6.5 render pixels. The last completed pose can trail motion by four frames.")]
        private OutlineLatency latency = OutlineLatency.Immediate;
        private bool UsesExplicitRevision => cacheMode is OutlineCacheMode.ExplicitRevision && visibility is OutlineVisibility.Visible;
        /// <summary>Async stages wide Visible captures and repairs rigid motion locally. Invalidate after editing mesh data in place.</summary>
        public OutlineLatency Latency { get => latency; set => latency = value; }
        private readonly OutlineTargets<Renderer> members = new(value => value is MeshRenderer);
        private readonly HashSet<string> reported = new();
        // Only temporary input buffers are reused. Snapshot results remain caller-owned and
        // immutable by later calls, including another camera or an in-flight RenderGraph.
        // A source may reenter Snapshot; each active call leases separate scratch state.
        private readonly Stack<SnapshotScratch> snapshotScratch = new();
        private sealed class SnapshotScratch {
            internal readonly List<IOutline3DSource> Sources = new();
            internal readonly List<MeshRenderer> Renderers = new();
            internal readonly List<Outline3DElement> Elements = new();
            internal readonly HashSet<Renderer> Represented = new();
            internal void Clear() {
                Sources.Clear(); Renderers.Clear(); Elements.Clear(); Represented.Clear();
            }
        }
        private SnapshotScratch RentSnapshotScratch() => snapshotScratch.Count > 0 ? snapshotScratch.Pop() : new SnapshotScratch();
        private void ReturnSnapshotScratch(SnapshotScratch scratch) {
            scratch.Clear();
            if (!disposed) snapshotScratch.Push(scratch);
        }
        private bool disposed;
        private int heartbeat;
        private protected abstract IEnumerable<Renderer> DefaultTargets { get; }
        private protected OutlineTargets<Renderer> Members => members;
        private protected virtual bool DiscoversTargets => false;
        private protected virtual IEnumerable<IOutline3DSource> Sources => Array.Empty<IOutline3DSource>();
        internal uint Revision { get; private set; }
        internal event Action Released;
        internal bool HasInput {
            get {
                if (members.Configured.Count > 0) return true;
                foreach (var source in Sources) return true;
                return false;
            }
        }
        public Color Color { get => color; set => color = value; }
        public float Alpha { get => color.a; set => color.a = value; }
        public float Width { get => width; set => width = Mathf.Max(0, value); }
        public OutlineWidthUnit WidthUnit { get => widthUnit; set => widthUnit = value; }
        public float ReferenceHeight { get => referenceHeight; set => referenceHeight = Mathf.Max(1, value); }
        public float DepthBias { get => depthBias; set => depthBias = Mathf.Max(0, value); }
        public OutlineVisibility Visibility { get => visibility; set => visibility = value; }
        public Camera Camera { get => targetCamera; set => targetCamera = value; }
        public int Priority { get => priority; set => priority = value; }
        [ShowInInspector, ReadOnly] public OutlineStatus Status { get; private set; } = OutlineStatus.Pending;
        private string reason = "Waiting for a camera render.";
        private OutlineFeature.RenderDiagnostics lastRender;
        [ShowInInspector, ReadOnly] public string Reason => reason ??= lastRender.ToString();
        /// <summary>Includes the first pending capture. Check Frame and DisplayedGeneration before interpreting it as visible.</summary>
        public bool TryGetRenderDiagnostics(out OutlineFeature.RenderDiagnostics diagnostics) {
            bool available = Status == OutlineStatus.Ready || (Status == OutlineStatus.Pending && lastRender.PendingJumpPasses > 0 && lastRender.Frame == Time.frameCount);
            diagnostics = available ? lastRender : default;
            return available;
        }
        [ShowInInspector, ReadOnly, HideInEditorMode, LabelText("Effective")] public IReadOnlyList<Renderer> EffectiveTargets => members.Effective;
        public virtual void Invalidate() { if (disposed) return; CollectTargets(); members.Scan(DefaultTargets); ++Revision; }
        private protected virtual void CollectTargets() { }
        protected virtual void OnEnable() {
            if (disposed) return;
            Invalidate(); heartbeat = Time.frameCount; Outline3DRegistry.Add(this);
        }
        protected virtual void OnDisable() { Outline3DRegistry.Remove(this); Released?.Invoke(); Report(OutlineStatus.Inactive, "The owner is disabled."); }
        protected virtual void OnDestroy() { Dispose(); }
        public virtual void Dispose() {
            if (disposed) return;
            disposed = true; members.Clear(); snapshotScratch.Clear(); Outline3DRegistry.Remove(this); Released?.Invoke(); enabled = false;
        }
        protected virtual void LateUpdate() {
            if (members.Scan(DefaultTargets)) ++Revision;
            if (!ResolveInputs()) return;
            if (UnityEngine.Camera.allCamerasCount == 0 || targetCamera != null && !targetCamera.isActiveAndEnabled) { Report(OutlineStatus.NotVisible,"No active bound camera."); return; }
            if (Time.frameCount - heartbeat > 2) Report(OutlineStatus.MissingSetup, "No OutlineFeature has served this group. Check Graphics/Quality Renderer Data and camera selection.");
        }
#if UNITY_EDITOR
        private void Reset() { Invalidate(); }
#endif

        private HashSet<Renderer> CollectRepresented(SnapshotScratch scratch, bool captureInputs) {
            // Represents is only used to suppress direct renderer duplicates. Source-only
            // groups still collect every active source without walking its renderer roster.
            var collectRepresented = members.Configured.Count > 0;
            foreach (var source in Sources) {
                if (source is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;
                if (captureInputs) scratch.Sources.Add(source);
                if (!collectRepresented) continue;
                var renderers = source.Represents;
                if (renderers == null) continue;
                foreach (var renderer in renderers) {
                    if (OutlineTargets<Renderer>.IsLiveTarget(renderer)) scratch.Represented.Add(renderer);
                }
            }
            return collectRepresented ? scratch.Represented : null;
        }

        private bool IsRepresented(Renderer renderer, HashSet<Renderer> represented) {
            if (represented?.Contains(renderer) is not true) return false;
            if (reported.Add("represented")) Debug.LogWarning("Outline: a source Represents a renderer in this group; the renderer is skipped.", this);
            return true;
        }

        private bool ResolveInputs() {
            var scratch = RentSnapshotScratch();
            try { return ResolveInputs(scratch, false); }
            finally { ReturnSnapshotScratch(scratch); }
        }

        private bool ResolveInputs(SnapshotScratch scratch, bool captureInputs) {
            if (!HasInput) {
                Report(OutlineStatus.NoTargets, "The member set is empty.");
                return false;
            }

            var represented = CollectRepresented(scratch, captureInputs);
            var hasMesh = false;
            var hasUnsupported = false;
            var hasInvalid = false;
            foreach (var target in members.Configured) {
                if (IsRepresented(target, represented)) continue;
                if (!OutlineTargets<Renderer>.IsLiveTarget(target)) {
                    hasInvalid = true;
                    continue;
                }

                if (!OutlineTargets<Renderer>.Active(target)) continue;
                if (target is MeshRenderer mesh) {
                    hasMesh = true;
                    if (captureInputs) scratch.Renderers.Add(mesh);
                } else hasUnsupported = true;
            }

            // Discovery reports a Skinned renderer when it cannot find an active mesh to draw.
            // An explicit group diagnoses every participating renderer without a proxy.
            if (hasInvalid || hasUnsupported && (!DiscoversTargets || !hasMesh)) {
                Report(OutlineStatus.Unsupported, "3D targets require a live MeshRenderer. Use an explicit mesh source for unsupported renderer types.");
                return false;
            }
            return true;
        }
        internal void ReportReady(OutlineFeature.RenderDiagnostics diagnostics) {
            heartbeat = Time.frameCount;
            Status = diagnostics.PendingJumpPasses > 0 && diagnostics.DisplayedGeneration == 0 ? OutlineStatus.Pending : OutlineStatus.Ready;
            lastRender = diagnostics; reason = null;
        }
        internal void Report(OutlineStatus status, string reason) {
            heartbeat = Time.frameCount; Status = status; this.reason = reason;
            if (status is OutlineStatus.MissingSetup or OutlineStatus.Unsupported && reported.Add(reason))
                Debug.LogWarning("Outline: " + reason, this);
        }

        internal bool Accepts(Camera camera) { return isActiveAndEnabled && (targetCamera == null || targetCamera == camera); }

        // Snapshot each draw; no renderer, provider or material belongs to another owner.
        internal List<Outline3DElement> Snapshot(Camera camera, out Bounds? bounds, out ulong sourceRevision, List<Outline3DElement> destination = null) {
            if (members.Scan(DefaultTargets)) ++Revision;
            Status = OutlineStatus.Pending;
            var result = destination ?? new List<Outline3DElement>();
            result.Clear();
            sourceRevision = 0;
            bounds = null;
            var scratch = RentSnapshotScratch();
            try {
                if (!ResolveInputs(scratch, true)) return result;
                var uncertain = false;
                var sourceElements = scratch.Elements;
                foreach (var source in scratch.Sources) {
                    sourceElements.Clear();
                    source.GetSnapshot(sourceElements, out var revision, out var sourceBounds);
                    foreach (var element in sourceElements) if (element.Layer >= 0 && element.Layer < 32 && (camera.cullingMask & (1 << element.Layer)) != 0) result.Add(element);
                    sourceRevision = unchecked(sourceRevision * 397 ^ (uint)RuntimeHelpers.GetHashCode(source));
                    sourceRevision = unchecked(sourceRevision * 397 ^ revision);
                    if (sourceElements.Count > 0) {
                        if (sourceBounds.HasValue) Encapsulate(ref bounds, sourceBounds.Value); else uncertain = true;
                    }
                }
                foreach (var target in scratch.Renderers) {
                    if ((camera.cullingMask & (1 << target.gameObject.layer)) == 0 || target.shadowCastingMode is ShadowCastingMode.ShadowsOnly) continue;
                    if (target.isPartOfStaticBatch || target.GetComponentInParent<LODGroup>() != null) {
                        Report(OutlineStatus.Unsupported,"Static batches and LODGroup targets require an explicit mesh source in v1."); continue;
                    }
                    var mesh = target.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh == null) continue;
                    var materials = target.sharedMaterials;
                    for (var i = 0; i < mesh.subMeshCount; ++i) {
                        var material = i < materials.Length ? materials[i] : null;
                        if (material != null && material.renderQueue > 2500) {
                            Report(OutlineStatus.Unsupported, "Alpha-blended 3D targets are unsupported; use opaque or alpha-clip."); continue;
                        }
                        OutlineCoverage.Read(target, material, i, .5f, false, out var texture, out var st, out var cutoff, out var alpha, out var cull);
                        result.Add(new Outline3DElement(mesh, i, target.localToWorldMatrix, texture, cutoff, st, alpha, cull, target.gameObject.layer));
                    }
                    Encapsulate(ref bounds, target.bounds);
                }
                result.RemoveAll(element => element.Mesh == null || element.SubmeshIndex < 0 || element.SubmeshIndex >= element.Mesh.subMeshCount);
                if (uncertain) bounds = null;
                return result;
            } finally { ReturnSnapshotScratch(scratch); }
        }

        private static void Encapsulate(ref Bounds? current, Bounds next) {
            if (!current.HasValue) { current = next; return; }
            var value = current.Value; value.Encapsulate(next); current = value;
        }
    }
}