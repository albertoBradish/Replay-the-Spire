using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Modding;

namespace SpireReplay;

public static class GameEnvironment
{
    public static string Build => ReleaseInfoManager.Instance.ReleaseInfo is { } r ? $"{r.Version}/{r.Commit}" : "unknown";
    // Keep load order: two mods may patch the same rule. The MVID identifies the loaded assembly build.
    public static string Mods => string.Join("\n", ModManager.GetLoadedMods()
        .Where(m => m.manifest != null && m.manifest.id != "SpireReplay")
        .Select(m => $"{m.manifest!.id}@{m.manifest.version} {string.Join(",", Assemblies(m).Select(a => a.ManifestModule.ModuleVersionId))}"));

    private static IEnumerable<System.Reflection.Assembly> Assemblies(Mod mod) =>
        AccessTools.Field(typeof(Mod), "assemblies")?.GetValue(mod) as IEnumerable<System.Reflection.Assembly> ??
        (AccessTools.Field(typeof(Mod), "assembly")?.GetValue(mod) is System.Reflection.Assembly one ? [one] : []);

}

[ModInitializer(nameof(Initialize))]
public static class Bootstrap
{
    public static void Initialize()
    {
        if (GameEnvironment.Build is not ("v0.107.1/59260271" or "v0.111.0/41cef1ea" or "v0.111.1/cc1f9462" or
            "v0.113.0/16ac0fe3" or "v0.113.1/d09d48e5" or "v0.114.0/a7b9a9c0"))
        {
            GD.PushWarning($"[SpireReplay] Unsupported game build {GameEnvironment.Build}.");
            return;
        }
        ReplayStore.Configure(Path.Combine(OS.GetUserDataDir(), "ReplayTheSpire"),
            () => GameEnvironment.Build, () => GameEnvironment.Mods, ex => GD.PushWarning($"[SpireReplay] {ex.Message}"));
        var harmony = new Harmony("io.github.albertobradish.replaythespire");
        Playback.ReplayPlayer.Install(harmony);
        Interface.GalleryHit.Install(harmony);
        Capture.CaptureHooks.Install(harmony);
        Interface.ReplayUi.Install(harmony);
        GD.Print("[SpireReplay] Ready");
    }
}
