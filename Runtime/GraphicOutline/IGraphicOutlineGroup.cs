using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace RiseOn.Outline {
    public interface IGraphicOutlineGroup : IGraphicOutline, IDisposable {
        void SetTargets(IEnumerable<Graphic> targets);
        void Add(Graphic target);
        void Remove(Graphic target);
        void SetEnabled(Graphic target, bool enabled);
        void UseDefaultTargets();
    }
}