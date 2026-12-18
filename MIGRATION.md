# Outline 1.0.7 migration

This release targets Unity 6000.7 and Universal Render Pipeline 17.3 or newer in the RiseOn 6.7 package line. It depends on `com.riseon.core` 8.0.0 and uses `UnityEngine.EntityId` for stable owner ordering.

Project integrations update package manifests, assembly references and serialized component references to `com.riseon.outline` and `RiseOn.Outline` before opening the migrated project. The package does not contain compatibility aliases, shims or runtime conversion code. User save data remains owned by the Data package and is migrated there independently.

Odin Inspector 4 is required. All assemblies use the `ODIN_INSPECTOR_4_1` define. The package keeps its existing asset GUIDs and rendering behavior while the project performs the breaking reference update.
