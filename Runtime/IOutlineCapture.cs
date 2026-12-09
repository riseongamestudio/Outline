namespace RiseOn.Outline {
    public interface IOutlineCapture {
        OutlinePerformanceProfile Performance { get; set; }
        void Invalidate();
    }
}