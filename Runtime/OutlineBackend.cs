namespace RiseOn.Outline {
    public enum OutlineBackend { Auto, Separate }
    public enum OutlineEffectiveBackend { Separate, InObject }
    public enum OutlineProjection { LocalPlane, ViewCamera }
    public enum OutlineStatus { Ready, MissingSetup, Inactive, Unsupported, NoTargets, NotVisible, Pending }
}