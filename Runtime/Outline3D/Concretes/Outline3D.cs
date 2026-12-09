using System.Collections.Generic;
using UnityEngine;
namespace RiseOn.Outline {
    [AddComponentMenu("RiseOn/Outline/Outline 3D")]
    public class Outline3D : Outline3DBase {
        [SerializeField] protected bool includeChildren;
        private readonly List<Renderer> targets = new();
        private protected override bool DiscoversTargets => true;
        private protected override IEnumerable<Renderer> DefaultTargets => targets;
        public bool IncludeChildren { get => includeChildren; set { includeChildren = value; Invalidate(); } }
        private protected override void CollectTargets() {
            targets.Clear();
            if (includeChildren) GetComponentsInChildren(true, targets); else GetComponents(targets);
            targets.RemoveAll(target => !OutlineTargets<Renderer>.IsLiveTarget(target) || target is not (MeshRenderer or SkinnedMeshRenderer));
        }
        protected virtual void OnTransformChildrenChanged() { Invalidate(); }
    }
}