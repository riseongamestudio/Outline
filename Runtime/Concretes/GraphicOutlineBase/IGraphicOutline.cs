using System.Collections.Generic;
using RiseOn.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Outline {
    /// <summary>
    /// An outline around the merged silhouette of a group of UI Graphics, sorted by hierarchy and clipped like a Graphic, over a soft shadow, moved one way or spread all around.<br/>
    /// Lengths are in units of the root canvas.
    /// </summary>
    public interface IGraphicOutline : IOutline, IOutlineCapture {
        /// <summary>Whether Masks and RectMask2D above the outline clip it, as a Graphic's maskable.</summary>
        bool Maskable { get; set; }

        /// <summary>
        /// Width of the outline.<br/>
        /// Shows at once; it is the capture's padding, so changing it also takes a new capture.
        /// </summary>
        float Width { get; set; }

        /// <summary>Whether the shadow shows. Turning it on or off takes a new capture.</summary>
        bool ShadowEnabled { get; set; }

        /// <summary>Color of the shadow; its alpha is the shadow's opacity. Applies at once.</summary>
        Color ShadowColor { get; set; }

        /// <summary>Moved one way or spread all around. Changing it takes a new capture.</summary>
        OutlineShadowType ShadowType { get; set; }

        /// <summary>
        /// The way a directional shadow falls along the root canvas's axes, the screen's when the canvas is not rotated, whatever the outline's rotation.<br/>
        /// Applies at once.
        /// </summary>
        DirectionExt ShadowDirection { get; set; }

        /// <summary>
        /// Distance a directional shadow falls.<br/>
        /// Shows at once; it is part of the capture's padding while the shadow shows, so changing it also takes a new capture.
        /// </summary>
        float ShadowDistance { get; set; }

        /// <summary>
        /// Distance a directional shadow's edge fades out over.<br/>
        /// Baked into the capture, so it takes a new one.
        /// </summary>
        float ShadowSoftness { get; set; }

        /// <summary>
        /// Distance a spread shadow reaches past the outline.<br/>
        /// Shows at once; it is part of the capture's padding while the shadow shows, so changing it also takes a new capture.
        /// </summary>
        float ShadowSpread { get; set; }

        float AlphaCutoff { get; set; }
        OutlineBackend Backend { get; set; }
        OutlineEffectiveBackend EffectiveBackend { get; }
        string Reason { get; }
    }
}