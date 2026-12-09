using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RiseOn.Outline {
    /// <summary>
    /// The GPU half: draws the targets' silhouettes into the bottom-left corner of a square single-channel target, one draw each, then reads that corner back.<br/>
    /// The target is allocated once at the largest size a frame can take, so a capture never allocates GPU memory.
    /// </summary>
    internal sealed class OutlineMask {
        private static readonly int cutoffId = Shader.PropertyToID("_Cutoff");

        private readonly RenderTexture texture;
        private readonly Material material;
        private readonly CommandBuffer cmd = new() { name = "Outline Capture" };
        private readonly int bytesPerPixel;

        // Only for devices without asynchronous readback: a blocking copy that stalls once per capture.
        private Texture2D syncCopy;

        /// <summary>Receives the captured bytes, rows bottom-first; data is not created when the readback failed.</summary>
        public delegate void DataHandler(NativeArray<byte> data, int rowBytes, int pixelBytes);

        public int Size { get; }

        public OutlineMask(int size) {
            Size = size;
            texture = CreateTexture(size, out bytesPerPixel);
            material = new Material(OutlineResources.Mask) { hideFlags = HideFlags.HideAndDontSave };

            // R8 wherever the device can render to it.
            static RenderTexture CreateTexture(int size, out int bytesPerPixel) {
                var format = SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Render)
                    ? GraphicsFormat.R8_UNorm
                    : GraphicsFormat.R8G8B8A8_UNorm;

                bytesPerPixel = format is GraphicsFormat.R8_UNorm ? 1 : 4;

                var texture = new RenderTexture(new RenderTextureDescriptor(size, size, format, 0)) {
                    name = "OutlineMask"
                  , filterMode = FilterMode.Point
                  , wrapMode = TextureWrapMode.Clamp
                  , hideFlags = HideFlags.HideAndDontSave
                };
                texture.Create();

                return texture;
            }
        }

        /// <summary>The silhouette, in the bottom-left frame.Width x frame.Height texels, once a recorded draw has run.</summary>
        public RenderTexture Texture => texture;

        /// <summary>
        /// Captures the source into frame.Width x frame.Height texels and hands the bytes to onData; when immediate, or without asynchronous readback, before returning, at the cost of a stall.
        /// </summary>
        public void Capture(IMaskSource source, Matrix4x4 worldToLocal, in OutlineFrame frame, float cutoff, bool immediate, DataHandler onData) {
            cmd.Clear();
            Record(cmd, source, worldToLocal, frame, cutoff);

            if (immediate || !SystemInfo.supportsAsyncGPUReadback) {
                Graphics.ExecuteCommandBuffer(cmd);
                ReadSync(this, frame, onData);
                return;
            }

            var rowBytes = frame.Width * bytesPerPixel;
            var pixelBytes = bytesPerPixel;

            cmd.RequestAsyncReadback(texture, 0, 0, frame.Width, 0, frame.Height, 0, 1, request => onData(request.hasError ? default : request.GetData<byte>(), rowBytes, pixelBytes));
            Graphics.ExecuteCommandBuffer(cmd);

            static void ReadSync(OutlineMask context, in OutlineFrame frame, DataHandler onData) {
                if (context.syncCopy == null) {
                    context.syncCopy = new Texture2D(context.Size, context.Size, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave };
                }

                var active = RenderTexture.active;

                RenderTexture.active = context.texture;
                context.syncCopy.ReadPixels(new Rect(0, 0, frame.Width, frame.Height), 0, 0, false);
                RenderTexture.active = active;

                onData(context.syncCopy.GetPixelData<byte>(0), context.Size * 4, 4);
            }
        }

        /// <summary>Records the source's silhouette into the texture, for a caller that goes on from it on the GPU.</summary>
        public void Record(CommandBuffer target, IMaskSource source, Matrix4x4 worldToLocal, in OutlineFrame frame, float cutoff) {
            material.SetFloat(cutoffId, cutoff);

            target.SetRenderTarget(texture);
            target.ClearRenderTarget(false, true, Color.clear);
            target.SetViewport(new Rect(0, 0, frame.Width, frame.Height));
            target.SetViewProjectionMatrices(worldToLocal, frame.Projection);

            source.Draw(target, material);
        }

        /// <summary>
        /// Draws once with the mask shader and with each outline material and reads a texel back, so the GPU programs and the readback path exist before the first capture needs them.
        /// </summary>
        public void Warm(params Material[] outlines) {
            // A degenerate triangle: enough to build each program, with nothing rasterized.
            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };

            mesh.SetVertices(new Vector3[3]);
            mesh.SetUVs(0, new Vector2[3]);
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0);

            cmd.Clear();
            cmd.SetRenderTarget(texture);
            cmd.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);

            foreach (var outline in outlines) cmd.DrawMesh(mesh, Matrix4x4.identity, outline, 0, 0);

            if (SystemInfo.supportsAsyncGPUReadback) cmd.RequestAsyncReadback(texture, 0, 0, 1, 0, 1, 0, 1, _ => { });

            Graphics.ExecuteCommandBuffer(cmd);
            SafeDestroy(mesh);
        }

        public void Release() {
            cmd.Release();
            texture.Release();

            SafeDestroy(texture);
            SafeDestroy(material);
            SafeDestroy(syncCopy);
        }

        internal static void SafeDestroy(Object target) {
            if (target == null) return;

            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }
    }
}