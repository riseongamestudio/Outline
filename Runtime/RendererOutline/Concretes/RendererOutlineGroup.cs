using System.Collections.Generic;
using UnityEngine;
using Sirenix.OdinInspector;
namespace RiseOn.Outline {
    [AddComponentMenu("RiseOn/Outline/Renderer Outline Group")]
    public class RendererOutlineGroup : RendererOutlineBase, IRendererOutlineGroup {
        [SerializeField, LabelText("Defaults")]
        protected Renderer[] targets = System.Array.Empty<Renderer>();
        private protected override IEnumerable<Renderer> DefaultTargets => targets;
        public virtual void SetTargets(IEnumerable<Renderer> values) { Membership.Set(values); RefreshMembership(); }
        public virtual void Add(Renderer target) { if (Membership.Add(target, targets)) RefreshMembership(); }
        public virtual void Remove(Renderer target) { if (Membership.Remove(target, targets)) RefreshMembership(); }
        public virtual void SetEnabled(Renderer target, bool enabled) { if (Membership.SetEnabled(target, enabled, targets, this)) RefreshMembership(); }
        public virtual void UseDefaultTargets() { Membership.UseDefaults(); RefreshMembership(); }
    }
}