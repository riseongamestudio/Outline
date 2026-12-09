using System;
using System.Collections.Generic;
using UnityEngine;
namespace RiseOn.Outline {
    public enum OutlineVisibility { Visible, AlwaysVisible }
    public enum OutlineWidthUnit { OutputPixels, ReferenceHeight }
    public enum OutlineCacheMode { EveryRender, Static, ExplicitRevision }
    public interface IOutline3D : IOutline {
        float Width { get; set; }
        OutlineWidthUnit WidthUnit { get; set; }
        float ReferenceHeight { get; set; }
        float DepthBias { get; set; }
        OutlineVisibility Visibility { get; set; }
        Camera Camera { get; set; }
        OutlineStatus Status { get; }
        string Reason { get; }
        bool ConservativeRoi { get; set; }
        OutlineCacheMode CacheMode { get; set; }
        ulong ExplicitRevision { get; set; }
        void Invalidate();
    }
    public interface IOutline3DGroup : IOutline3D, IDisposable {
        void SetTargets(IEnumerable<Renderer> targets);
        void Add(Renderer target);
        void Remove(Renderer target);
        void SetEnabled(Renderer target, bool enabled);
        void SetSources(IEnumerable<IOutline3DSource> sources);
        void Add(IOutline3DSource source);
        void Remove(IOutline3DSource source);
        void SetEnabled(IOutline3DSource source, bool enabled);
        void UseDefaultTargets();
    }
}