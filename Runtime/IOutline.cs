using UnityEngine;
namespace RiseOn.Outline {
    public interface IOutline {
        Color Color { get; set; }
        float Alpha { get; set; }
        bool enabled { get; set; }
    }
}