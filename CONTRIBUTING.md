# Đóng góp cho Outline

Tác giả và reviewer đọc [quy trình RiseOn](https://github.com/riseongamestudio/upm/blob/5c0001772db4b8fa07e51893418aa6e69e7e14b4/CONTRIBUTING.md).
Tooling và CI pin cùng SHA `5c0001772db4b8fa07e51893418aa6e69e7e14b4`; bootstrap kiểm digest trước khi chạy.

```text
python tools/riseon.py bootstrap
python tools/riseon.py check --all --worktree --repository riseongamestudio/Outline
python tools/riseon.py check --all --ref HEAD --repository riseongamestudio/Outline
```

Tác giả stage file mới trước khi kiểm. Reviewer chạy sandbox mới có Odin và không Odin, compile Editor/Android/iOS, test membership và ảnh render. Compile không thay nghiệm thu hình hoặc thiết bị. Render chạy batchmode trên hidden desktop với timeout. Không sửa project game gốc.
