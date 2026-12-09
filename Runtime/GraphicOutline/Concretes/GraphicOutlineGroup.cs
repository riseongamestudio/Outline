using System.Collections.Generic;
using UnityEngine;
using Sirenix.OdinInspector;
using UnityEngine.UI;
namespace RiseOn.Outline {
    [AddComponentMenu("RiseOn/Outline/Graphic Outline Group")]
    public class GraphicOutlineGroup : GraphicOutlineBase, IGraphicOutlineGroup {
        [SerializeField, LabelText("Defaults")]
        protected Graphic[] targets = System.Array.Empty<Graphic>();
        private protected override IEnumerable<Graphic> DefaultTargets => targets;
        public virtual void SetTargets(IEnumerable<Graphic> values) { Membership.Set(values); RefreshMembership(); }
        public virtual void Add(Graphic target) { if (Membership.Add(target, targets)) RefreshMembership(); }
        public virtual void Remove(Graphic target) { if (Membership.Remove(target, targets)) RefreshMembership(); }
        public virtual void SetEnabled(Graphic target, bool enabled) { if (Membership.SetEnabled(target, enabled, targets, this)) RefreshMembership(); }
        public virtual void UseDefaultTargets() { Membership.UseDefaults(); RefreshMembership(); }
    }
}