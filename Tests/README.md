# Kiểm Outline

Tác giả chạy EditMode assembly `RiseOn.Outline.Tests` để kiểm snapshot/defaults, participation, generation, ownership, alpha-clip mapping và ROI. Suite cần Odin và Unity Test Framework. Unit test không xác nhận GPU.

Reviewer cài thêm Outline2D 3.x để bật `RiseOn.Outline.RenderTests`; version define chỉ bật reference fixture khi package đó hiện diện. PlayMode suite so pixel cùng settings với reference, kiểm visible pixels, pending clear/enable, ViewCamera/owner, Auto fallback cùng số liệu candidate C1 sprite/UI mask contexts, depth/R2/MSAA/renderScale, ROI/cache và empty provider. Fixture C1 chọn đúng một tổ hợp mỗi lượt. Báo cáo `c1-gates.txt` ghi số pixel mất/thừa của riêng viền, sai số tối đa từng kênh RGBA trên nền sáng/tối và kết quả theo các mức zoom. Các ca UI xác nhận Mask/RectMask2D thực sự cắt footprint C2. Trên D3D11 Linear, suite yêu cầu chính Auto chọn InObject cho Sprite FullRect có padding và Image Simple không mask, rồi so với Separate ở cả Exact và Fast. Fixture Sprite kiểm cả vị trí lệch dưới một pixel. EditMode kiểm vòng tắt, bật lại và proxy của renderer 3D qua `enabled`, hierarchy và `forceRenderingOff`.

Reviewer có art được phép dùng chép Cat/Box vào `Assets/Resources/Cat` và `BoxArt`, Puffer vào `Assets/Resources/Fish`, cùng Spine runtime 3.8.x vào project tạm. `RiseOn.Outline.GameFixtures.Tests` chỉ compile khi Spine 3.8.x và Outline2D hiện diện; không đưa SDK/art vào package. Suite đọc SkeletonDataAsset và mesh hiện hành, không phụ thuộc code gameplay của OrganiCat/FishSort.

Reviewer đặt biến process `RISEON_OUTLINE_ARTIFACTS` tới thư mục artifact ngoài project; `RISEON_OUTLINE_RENDERER=2D` chọn các ca hợp lệ Renderer2D. `OutlineRenderSetup.Prepare` chỉ là harness chạy tường minh trong project tạm, không InitializeOnLoad và không ghi EditorPrefs.

Reviewer gọi test qua pinned `riseon.unity_process.run_unity`, có timeout và guard trạng thái tài khoản. Render dùng `-batchmode -force-d3d11` trên HiddenDesk; không mở Editor game gốc. Giữ XML, ảnh lossless/pixel report, raw log, UPM log và receipt cho cả lượt hỏng.

Người tích hợp phân biệt CompilePlayerScripts, native/linker/stripping, hình GPU, thiết bị và FPS. Gate code hoặc test đạt không thay cho các loại chứng cứ còn thiếu.
