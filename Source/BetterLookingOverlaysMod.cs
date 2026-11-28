using HarmonyLib;
using Verse;

namespace BetterLookingOverlays;

public class BetterLookingOverlaysMod : Mod
{
    public const string HarmonyId = "kylemhb.betterlookingoverlays";

    public static BetterLookingOverlaysSettings Settings { get; private set; }

    public BetterLookingOverlaysMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<BetterLookingOverlaysSettings>();
        new Harmony(HarmonyId).PatchAll(typeof(BetterLookingOverlaysMod).Assembly);
    }

    // The settings window arrives with the first look settings (border width, glow, fill), so there is no SettingsCategory yet.
}
