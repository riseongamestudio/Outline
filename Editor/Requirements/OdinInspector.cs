// Odin Inspector comes from the Asset Store, so package.json cannot pull it in.
// Without it the assemblies that use Odin are left out, and this one line says why.
#if !ODIN_INSPECTOR_4_1
#error RiseOn.Outline needs Odin Inspector 4. Install it from the Asset Store and enable the ODIN_INSPECTOR_4_1 scripting define.
#endif
