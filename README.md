# RiseOn Outline

Dev dùng `com.riseon.outline` để vẽ silhouette gộp bằng Sticker, uGUI hoặc 3D có depth. Package có danh tính và GUID riêng, cài cùng Outline2D; không tự đổi component hoặc dữ liệu game.

## Mục lục

- [Tổng quan](#tổng-quan)
- [Cài đặt](#cài-đặt)
- [Thành phần](#thành-phần)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Yêu cầu](#yêu-cầu)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Tổng quan

Dev chọn Sticker cho sprite/mesh dùng như hình phẳng, Graphic cho Canvas, Outline3D cho viền theo depth. Style nằm trên từng owner, không có preset style toàn cục.

## Cài đặt

Dev cài Odin Inspector có license trước, thêm scoped registry RiseOn với scope `com.riseon`:

```json
{
  "scopedRegistries": [{"name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"]}],
  "dependencies": {"com.riseon.outline": "file:../LocalPackages/Outline"}
}
```

Dependency khi cài qua registry:

<!-- riseon:self-install -->
```json
{"com.riseon.outline": "1.0.0"}
```
<!-- /riseon:self-install -->

Dev dùng Git URL `https://github.com/riseongamestudio/Outline.git` khi cài trực tiếp từ Git. Khi clone nội bộ, dùng `git@github-riseon:riseongamestudio/Outline.git`. Dev cài từ source bằng cách đặt checkout vào `LocalPackages/Outline` ở thư mục gốc của project Unity. Đường dẫn `file:` trong ví dụ tính từ thư mục `Packages`.

## Thành phần

| Đầu ra | Tại chỗ | Drawer nhóm |
| --- | --- | --- |
| Sticker từ SpriteRenderer/MeshRenderer | `RendererOutline` | `RendererOutlineGroup` |
| uGUI | `GraphicOutline` | `GraphicOutlineGroup` |
| 3D depth | `Outline3D` | `Outline3DGroup` |

Dev gắn loại tại chỗ lên target; `IncludeChildren` cho phép root chỉ có Transform/SortingGroup. Pack gom lúc enable, `Invalidate()` và khi root nhận thay đổi con trực tiếp; thay đổi sâu hơn cần `Invalidate()`. Output ẩn, Particle, Line và Skinned không thuộc collector.

Dev dùng drawer nhóm khi cần silhouette chung và danh sách động. Defaults trong Inspector chỉ là tập mặc định; Effective chỉ hiện trong Play Mode để xem tập đang chạy. `SetTargets` chép enumerable ngay, khử trùng, thay toàn bộ; null/rỗng giữ tập rỗng. `Add/Remove/SetEnabled` lần đầu chép defaults sang runtime; `SetEnabled` không đổi `Renderer.enabled`, và target chưa thuộc nhóm không được tự thêm. `UseDefaultTargets` reset cờ participation. Mutation không ghi scene/prefab.

## Hướng dẫn nhanh

```csharp
outline.Performance = OutlinePerformanceProfile.Default;
outline.SetTargets(renderers);
outline.SetEnabled(renderer, false);
outline.UseDefaultTargets();
```

Dev chọn `LocalPlane` khi drawer bám nhóm. Output là con ẩn của drawer, dùng SortingGroup gần nhất của drawer. Tại chỗ dùng context target. Một output có một slot order; không thể xen qua nhiều SortingGroup bằng một số order. Pack không thêm SortingGroup, đổi SortAtRoot hoặc reparent drawer.

Dev chọn `ViewCamera` với Camera orthographic được gán rõ. Output vuông góc camera, tại tâm bounds; drawer là owner. Một component dùng một camera binding; camera phụ cần loại layer output nếu nhìn theo hướng khác. Shader đặt vertex và world bounds theo basis camera, nên transform của drawer chỉ giữ ownership/sorting context. Capture ViewCamera được kiểm lại trước camera render. Pan/zoom ortho giữ field hiện tại. Khi góc camera hoặc geometry đổi, Async hoàn tất capture đang chạy với basis của nó rồi chụp input mới nhất.

Dev chọn Exact/Fast, Async/Immediate và OnDemand/FrameInterval/TimeInterval theo [profile](Runtime/Performance/README.md). Mỗi LateUpdate kiểm O(n) membership; thay target/disable/destroy sẽ hủy generation cũ và ẩn field sai. Immediate có field cùng frame capture; Async có thể tạm trống. Đây là hợp đồng “không viền sai”, không hứa viền mới ngay cho Async. Disable/enable giữ override, không hồi sinh field cũ.

Với OnDemand, dev gọi `Invalidate()` khi sửa vertex trên cùng Mesh, gọi `Sprite.OverrideGeometry()` hoặc sửa material/texture. FrameInterval chụp geometry theo tần suất đã đặt. Sprite đổi sprite/flip tự invalidate. `Invalidate()` giữ field hiện tại trong khi chụp cùng tập target; `SetTargets` luôn ẩn rồi chụp lại, kể cả cùng tập. Transform cả nhóm LocalPlane không buộc chụp lại.

Trên `RendererOutline` và `GraphicOutline`, dev chọn `Backend = Separate` hoặc `Auto` trong Advanced. Drawer nhóm luôn dùng Separate. Trên D3D11 với Linear color space, Auto có thể dùng InObject cho một SpriteRenderer FullRect hoặc một Image Simple không mask, với Exact hoặc Fast. Gán shader `RiseOn/Outline/SpriteInObject` hoặc `RiseOn/Outline/GraphicInObject`, tắt Independent Order và dùng sprite unpacked, readable, alpha nhị phân có đủ biên trong suốt. Sticker cần slot nền liền trước art trong cùng sorting layer. Khi SpriteRenderer có MaterialPropertyBlock ở slot 0, Auto dùng Separate và giữ nguyên block của game. Với Image, viền trong cùng draw giữ thứ tự ghép của Canvas khi dùng output con. Tổ hợp khác dùng Separate và hiện lý do trong Reason. Khi game sửa pixel của sprite trong runtime, gọi `Invalidate()` trên drawer để chụp lại field và kiểm lại alpha, padding.

Sticker giữ texture-alpha cho sprite/Spine như Outline2D; mesh không có texture đóng góp opaque. Capture không mô phỏng dissolve, vertex deformation GPU, input SpriteMask hoặc shader tùy biến. MaskInteraction chỉ áp cho output. UI cần cùng Canvas/mask context. C2 là con ẩn, chạy theo thứ tự hierarchy của Canvas và vẽ vòng ngoài silhouette. Output không nhận raycast hay chiếm ô layout.

## 3D và setup

Dev thêm `OutlineFeature` vào Universal Renderer qua Project Settings > RiseOn > Outline. Trang kiểm shader theo từng họ có trong build scene hoặc prefab. Trang chỉ kiểm OutlineFeature khi có họ 3D và chỉ thay Renderer Data khi dev bấm Fix. Cấu hình MSAA và Graphics API của build target được hiển thị cùng các phép đo format trên GPU Editor. Phạm vi scan là Graphics/Quality và dependencies scene/prefab; camera runtime chưa biết trước. Renderer2D hợp lệ cho Sticker/UI; 3D báo Unsupported.

Dev dùng `Outline3D` cho self/IncludeChildren hoặc `Outline3DGroup` với list renderer và nguồn `IOutline3DSource`. Group là owner; một renderer/source có thể ở nhiều group. Remove/Dispose một owner không xóa owner khác. Group không dispose provider của caller. Provider cần trả snapshot rỗng sau Dispose và cung cấp revision khi mesh/submesh/matrix/pose đổi; snapshot rỗng xóa silhouette cũ ở render kế tiếp. `Represents` của nguồn đang tham gia thay renderer trùng trong cùng group và cảnh báo một lần. Nguồn trả snapshot rỗng vẫn thay renderer đó. `Outline3D` tại chỗ báo `Unsupported` nếu chỉ tìm thấy SkinnedMeshRenderer, và `NoTargets` nếu tập rỗng. Scene unload hủy đăng ký.

Dev đặt Width bằng OutputPixels hoặc ReferenceHeight; width render được đổi theo chiều cao target thực. DepthBias có đơn vị world/eye. Visible là mặc định; AlwaysVisible là x-ray opt-in. Mask/depth target-only single-sample giữ surface gần camera nhất; composite đọc depth URP đã resolve, không ghi depth camera. Dilation kiểm visibility tại seed và pixel đích. Nhóm không có đường viền nội bộ.

Dev dùng viền mỏng tới 4 render px để kiểm mọi seed bằng disk dilation. Độ phủ là hợp các seed qua phép thử depth ở điểm nguồn và điểm đích. Cách này giữ phần viền đặc trên bề mặt nghiêng. Viền rộng dùng JFA khi RG32 float render/sample được; JFA chỉ giữ seed gần nhất, nếu seed đó không qua depth thì pixel trống dù có thể còn seed khác hợp lệ. Thiếu seed format dùng disk tới 32 render px, rộng hơn báo Unsupported. Mask fallback R8 sang RGBA8 và Z-buffer chọn D32/D32S8/D24 theo capability render. MRT cần ít nhất hai color targets. Target depth gần nhất ghi sang R32 float đọc điểm, hoặc RGBA8 đóng gói khi thiếu R32. Kiểm GLES3/Metal trên build là gate riêng.

Feature mặc định AfterRenderingTransparents, trước post-process. Transparent không ghi depth có thể nằm dưới outline tại stage này; chọn AfterRenderingOpaques cần depth copy AfterOpaques để transparent blend lên viền. `ConfigureInput(Depth)` yêu cầu depth; thiếu cameraDepthTexture ở stage đã chọn báo Unsupported, không đọc attachment MSAA làm fallback. Camera overlay trong stack không composite thêm, HUD overlay ở trên. Game camera base tham gia; SceneView chỉ khi debug, Preview/Reflection không tham gia. XR, TAA, dynamic resolution chưa hỗ trợ.

Dev dùng opaque và alpha-clip MeshRenderer, mapping BaseMap/MainTex, ST, cutoff, BaseColor alpha và property block. Transparent target, custom GPU vertex deformation, Skinned, LODGroup và static-batched target chưa được công bố hỗ trợ; dùng mesh source tường minh cho proxy. Renderer thường vẫn đủ, không cần biết Render Graph hay texture nội bộ.

Các group vẽ theo Priority tăng dần, cùng priority theo instance ID trong phiên; group sau alpha-composite lên group trước. Không gộp style giữa các group. Chi phí nhân theo group và camera.

Dev bật ConservativeRoi hoặc cache Static/ExplicitRevision khi phù hợp. Mặc định EveryRender và full viewport. ROI pad width + 1 pixel, gộp bounds thành một vùng conservative; thiếu/không tin bounds hoặc cắt near plane dùng full viewport. Cache chỉ giữ mask/texture target depth theo camera/group/descriptor, compositor luôn kiểm scene depth hiện hành. Static yêu cầu caller giữ geometry tĩnh hoặc Invalidate; ExplicitRevision cần tăng revision khi đổi vertex trên cùng Mesh. Camera, matrix, mesh, source revision, coverage và descriptor đổi sẽ rebuild; không giữ TextureHandle qua frame.

## Yêu cầu

### Phụ thuộc

| Package | Version | Cách có và dùng cho |
| --- | --- | --- |
| Odin Inspector | — | Cài thủ công từ Unity Asset Store, cần giấy phép Odin. Cung cấp Inspector và define `ODIN_INSPECTOR` để bật các assembly của pack. |
| `com.riseon.utils` | 6.1.0 | Registry RiseOn; DirectionExt, Inspector và SettingsIssue |
| `com.unity.burst` | 1.8.29 | Unity Registry; EDT/blur jobs |
| `com.unity.mathematics` | 1.3.3 | Unity Registry; toán field |
| `com.unity.render-pipelines.universal` | 17.3.0 | Unity Registry; shader URP và Render Graph |
| `com.unity.ugui` | 2.0.0 | Unity Registry; Graphic/Canvas |
| `com.unity.modules.ui` | 1.0.0 | Unity Registry; CanvasRenderer |

Dev dùng Unity 6000.3. LitMotion 2.0+ hoặc DOTween là adapter tùy chọn cho `IOutline.Color`, dùng chung các họ. Thiếu Odin tạo diagnostic rõ ở Requirements; các asmdef còn lại không compile.

Reviewer đọc [Tests](Tests/README.md), [CONTRIBUTING](https://github.com/riseongamestudio/Outline/blob/main/CONTRIBUTING.md) và [CHANGELOG](CHANGELOG.md). Compile không thay ảnh/GPU/build stripping hoặc phép đo thiết bị.

## Lịch sử thay đổi

Người tích hợp đọc [CHANGELOG](CHANGELOG.md). Pack mới không cung cấp shim, MovedFrom hay chuyển dữ liệu của Outline2D; việc tích hợp game là bước riêng.

## Giấy phép

Dev đọc [MIT](LICENSE.md).
