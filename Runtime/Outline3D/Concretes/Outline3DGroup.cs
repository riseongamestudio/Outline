using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
namespace RiseOn.Outline {
    [AddComponentMenu("RiseOn/Outline/Outline 3D Group")]
    public class Outline3DGroup : Outline3DBase, IOutline3DGroup {
        [SerializeField, LabelText("Defaults")] protected Renderer[] targets = Array.Empty<Renderer>();
        private readonly List<IOutline3DSource> sources = new();
        private readonly HashSet<IOutline3DSource> disabled = new();
        private readonly HashSet<IOutline3DSource> warned = new();
        private protected override IEnumerable<Renderer> DefaultTargets => targets;
        private protected override IEnumerable<IOutline3DSource> Sources {
            get {
                sources.RemoveAll(value => value == null || value is UnityEngine.Object obj && obj == null);
                disabled.RemoveWhere(value => value == null || value is UnityEngine.Object obj && obj == null);
                warned.RemoveWhere(value => value == null || value is UnityEngine.Object obj && obj == null);
                foreach (var source in sources) if (!disabled.Contains(source)) yield return source;
            }
        }
        public virtual void SetTargets(IEnumerable<Renderer> values) { sources.Clear(); disabled.Clear(); Members.Set(values); Invalidate(); }
        public virtual void Add(Renderer target) { if (Members.Add(target, targets)) Invalidate(); }
        public virtual void Remove(Renderer target) { if (Members.Remove(target, targets)) Invalidate(); }
        public virtual void SetEnabled(Renderer target, bool enabled) { if (Members.SetEnabled(target, enabled, targets, this)) Invalidate(); }
        public virtual void UseDefaultTargets() { sources.Clear(); disabled.Clear(); Members.UseDefaults(); Invalidate(); }
        public virtual void SetSources(IEnumerable<IOutline3DSource> values) {
            Members.Materialize(targets); sources.Clear(); disabled.Clear();
            if (values != null) foreach (var value in values) if (value != null && !sources.Contains(value)) sources.Add(value);
            Invalidate();
        }
        public virtual void Add(IOutline3DSource source) { Members.Materialize(targets); if (source != null && !sources.Contains(source)) { sources.Add(source); Invalidate(); } }
        public virtual void Remove(IOutline3DSource source) { Members.Materialize(targets); if (source != null && sources.Remove(source)) { disabled.Remove(source); Invalidate(); } }
        public virtual void SetEnabled(IOutline3DSource source, bool enabled) {
            Members.Materialize(targets);
            if (source == null || !sources.Contains(source)) {
                if (source != null && warned.Add(source) && (Application.isEditor || Debug.isDebugBuild)) Debug.LogWarning("Outline: SetEnabled ignored a source outside this group.", this);
                return;
            }
            if (enabled ? disabled.Remove(source) : disabled.Add(source)) Invalidate();
        }
        public override void Dispose() { sources.Clear(); disabled.Clear(); warned.Clear(); base.Dispose(); }
    }
}