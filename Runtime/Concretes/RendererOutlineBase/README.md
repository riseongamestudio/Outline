# RendererOutlineBase

Use `RendererOutline` or `RendererOutlineGroup`. The base shares capture and style behavior. Output is a hidden child using the owner's SortingLayer/Order context. LocalPlane needs an anchor that follows the group; ViewCamera needs an explicit orthographic camera. Untextured meshes still contribute to the silhouette.
