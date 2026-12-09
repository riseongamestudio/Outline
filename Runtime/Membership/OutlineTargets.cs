using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Outline {
    // Each owner has its own snapshot and participation flags.
    internal sealed class OutlineTargets<T> where T : Component {
        private readonly List<T> runtime = new();
        private readonly HashSet<T> disabled = new();
        private readonly HashSet<T> warned = new();
        private readonly List<(T target, bool active, int shape)> states = new();
        private readonly List<T> effective = new();
        private readonly List<T> configured = new();
        private readonly HashSet<T> seen = new();
        private readonly Func<Component, bool> supports;
        private bool overridden;
        internal bool HasUnsupportedTargets => configured.Count != effective.Count;
        internal IReadOnlyList<T> Configured => configured;

        internal OutlineTargets(Func<Component, bool> supports = null) { this.supports = supports ?? Supported; }
        internal uint Generation { get; private set; }
        internal IReadOnlyList<T> Effective => effective;

        internal void Set(IEnumerable<T> values) {
            runtime.Clear(); disabled.Clear(); overridden = true;
            if (values != null) foreach (var value in values) if (value != null && !runtime.Contains(value)) runtime.Add(value);
            ++Generation;
        }

        internal void UseDefaults() {
            runtime.Clear(); disabled.Clear(); overridden = false; ++Generation;
        }

        internal bool Add(T value, IEnumerable<T> defaults) {
            Materialize(defaults);
            if (value == null || runtime.Contains(value)) return false;
            runtime.Add(value); ++Generation; return true;
        }

        internal bool Remove(T value, IEnumerable<T> defaults) {
            Materialize(defaults);
            if (ReferenceEquals(value, null) || !runtime.Remove(value)) return false;
            disabled.Remove(value); ++Generation; return true;
        }

        internal bool SetEnabled(T value, bool enabled, IEnumerable<T> defaults, UnityEngine.Object owner) {
            Materialize(defaults);
            if (value == null || !runtime.Contains(value)) {
                if (value != null && warned.Add(value) && (Application.isEditor || Debug.isDebugBuild))
                    Debug.LogWarning("Outline: SetEnabled ignored a target outside this group.", owner);
                return false;
            }
            var changed = enabled ? disabled.Remove(value) : disabled.Add(value);
            if (changed) ++Generation;
            return changed;
        }

        internal bool Scan(IEnumerable<T> defaults) {
            if (overridden) runtime.RemoveAll(value => value == null);
            disabled.RemoveWhere(value => value == null);
            warned.RemoveWhere(value => value == null);
            var hadUnsupported = HasUnsupportedTargets;
            configured.Clear(); effective.Clear(); seen.Clear();
            var values = overridden ? runtime : defaults;
            if (values != null) foreach (var value in values) {
                if (value == null || disabled.Contains(value) || !seen.Add(value)) continue;
                configured.Add(value);
                if (IsLiveTarget(value) && supports(value)) effective.Add(value);
            }
            var changed = states.Count != effective.Count || hadUnsupported != HasUnsupportedTargets;
            for (var i = 0; i < effective.Count; ++i) {
                var value = effective[i];
                var state = (value, Active(value), Shape(value));
                if (i >= states.Count || !states[i].Equals(state)) changed = true;
                if (i < states.Count) states[i] = state; else states.Add(state);
            }
            if (states.Count > effective.Count) states.RemoveRange(effective.Count, states.Count - effective.Count);
            if (changed) ++Generation;
            return changed;
        }

        internal static bool IsLiveTarget(Component value) =>
            value != null && value.gameObject.scene.IsValid() && value.GetComponent<OutlineOutput>() == null;

        internal static bool Supported(Component value) =>
            value is SpriteRenderer sprite ? sprite.sprite != null : value is MeshRenderer or Graphic;

        internal static bool Active(Component value) {
            return value != null && value.gameObject.activeInHierarchy && (value switch {
                Renderer renderer => renderer.enabled && !renderer.forceRenderingOff,
                Graphic graphic => graphic.isActiveAndEnabled,
                _ => false
            });
        }

        private static int Shape(Component value) {
            if (value is not SpriteRenderer sprite) return 0;
            return HashCode.Combine(sprite.sprite, sprite.flipX, sprite.flipY);
        }

        internal void Clear() {
            runtime.Clear(); disabled.Clear(); warned.Clear(); states.Clear(); effective.Clear(); seen.Clear();
            configured.Clear();
            overridden = true; ++Generation;
        }

        internal void Materialize(IEnumerable<T> defaults) {
            if (!overridden) Set(defaults);
        }
    }
}