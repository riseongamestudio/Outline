# Membership

Each owner has its own OutlineTargets. Defaults live in the scene/prefab; runtime snapshots and participation flags are not serialized. Each scan checks Unity-null, active/enabled state and sprite/flip changes. It does not hash a Mesh's vertex data; callers use FrameInterval, `Invalidate()` or a source revision as appropriate.

Output markers retain ownership so cloning and multiple components on one GameObject do not delete each other's output. Disposing a group does not dispose a provider or change caller-owned materials or enabled state.
