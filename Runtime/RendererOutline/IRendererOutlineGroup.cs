using System;
using System.Collections.Generic;
using UnityEngine;
namespace RiseOn.Outline {
    public interface IRendererOutlineGroup : IRendererOutline, IDisposable {
        void SetTargets(IEnumerable<Renderer> targets);
        void Add(Renderer target);
        void Remove(Renderer target);
        void SetEnabled(Renderer target, bool enabled);
        void UseDefaultTargets();
    }
}