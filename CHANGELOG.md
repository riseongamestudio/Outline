# Changelog

## [Unreleased]

## [1.0.0] - 2026-12-10

### Added
- Tạo pack Outline độc lập, có Sticker và UI theo hai cách gắn tại chỗ hoặc drawer nhóm.
- Tách interface màu, capture và membership; runtime override không sửa defaults và capture cũ không được hiện lại sau thay nhóm.
- Giữ profile, field, bóng và sorting của Sticker; thêm projection camera orthographic và geometry không có texture.
- Thêm nhóm 3D với mask/depth riêng, dilation/JFA, width theo output, nguồn mesh instance và chẩn đoán capability.
- Thêm trang kiểm setup Graphics/Quality theo từng họ; Fix chỉ chạy khi dev bấm.
- Có ROI conservative và cache mask opt-in, giữ scene depth hiện hành ở compositor.
- Auto có thể dùng C1 cho Sticker FullRect có padding và Image Simple không mask trên D3D11 Linear, với cùng độ phủ trong fixture ảnh của Separate.

### Fixed
- Sticker Auto giữ viền Separate khi game đặt MaterialPropertyBlock theo slot và xét lại C1 khi bỏ block.
- Sticker Auto xét lại geometry trên cùng Sprite và dùng Separate khi mesh thiếu vùng phủ. Khi khôi phục FullRect, Auto dùng lại kết quả kiểm alpha nếu texture giữ nguyên.
- Scale Sticker, resize Image và đổi width dùng lại kết quả kiểm alpha và padding cho đến khi art đổi hoặc được invalidate.
- Hai drawer nhóm ẩn điều khiển Backend trong Inspector và báo lý do luôn dùng Separate.
- Outline3D giải quyết nguồn proxy và trạng thái tham gia trước khi chẩn đoán kiểu renderer. Tắt một renderer ngoài phạm vi hỗ trợ giữ viền của mesh đang vẽ.
