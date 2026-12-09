# Outline3D

Dev đọc hợp đồng depth, width, camera và cache trong [README](../../README.md#3d-và-setup). Renderer thường dùng MeshRenderer; provider nộp snapshot mesh/submesh/matrix với texture alpha/cutoff tùy chọn, revision và bounds. Bounds không đáng tin phải để null để dùng viewport đầy đủ.

Người bảo trì giữ nearest target depth bằng attachment riêng và ZWrite/ZTest, so eye depth sau resolve. Dilation mỏng kiểm mọi seed; JFA rộng có giới hạn nearest seed đã công bố. Các TextureHandle chỉ sống trong graph/frame; cache giữ RTHandle và import lại.
