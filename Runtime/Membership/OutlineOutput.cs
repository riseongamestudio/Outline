using UnityEngine;
namespace RiseOn.Outline {
    [AddComponentMenu("")]
    internal sealed class OutlineOutput : MonoBehaviour {
        [SerializeField] private CapturedOutline owner;
        internal CapturedOutline Owner => owner;
        internal void Bind(CapturedOutline value) { owner = value; }
    }
}