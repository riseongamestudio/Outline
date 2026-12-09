# Performance

Dev dùng OutlinePerformanceProfile (struct): Resolution là ngân sách texel, Frequency chọn OnDemand/FrameInterval/TimeInterval, Quality chọn Exact/Fast, Latency chọn Async/Immediate. Mặc định 256/OnDemand/Exact/Async. Exact Immediate có readback đồng bộ; Fast thiếu capability dùng Exact như Outline2D. Async không bảo đảm field mới mỗi frame.
