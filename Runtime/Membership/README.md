# Membership

Người bảo trì dùng một OutlineTargets cho mỗi owner. Defaults giữ trong scene/prefab; runtime snapshot và cờ participation không serialize. Mỗi scan kiểm Unity-null, active/enabled, sprite/flip; không hash geometry của Mesh vì caller có FrameInterval/Invalidate/revision.

Output marker giữ owner để clone và nhiều drawer cùng GameObject không xóa output của nhau. Dispose của group không dispose provider hoặc thay material/enable state do game sở hữu.
