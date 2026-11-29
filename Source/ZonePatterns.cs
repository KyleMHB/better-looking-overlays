using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BetterLookingOverlays;

// Which fill pattern each zone and area type gets. Choices live in the mod settings under the class's full name;
// the dumping stockpile preset has a key of its own because it is a plain Zone_Stockpile with a different filter.
public static class ZonePatterns
{
    public const string StockpileKey = "RimWorld.Zone_Stockpile";
    public const string DumpingKey = "RimWorld.Zone_Stockpile.Dumping";
    public const string GrowingKey = "RimWorld.Zone_Growing";
    public const string FishingKey = "RimWorld.Zone_Fishing";

    // Alpha of the pattern lines.
    public const float Alpha = 0.18f;
    // Alpha of the selected zone's highlighted pattern, drawn in the selected line's colour.
    public const float SelectedAlpha = 0.45f;

    public class TypeEntry
    {
        public string key;
        public string label;
        // Null for vanilla types, else the owning mod's name.
        public string modName;
        public bool isArea;
    }

    // Vanilla area types and their labels. Allowed areas are named by the player in each save and settings span
    // saves, so they share one entry by type.
    private static readonly (Type type, string labelKey)[] vanillaAreas =
    {
        (typeof(Area_Home), "BetterLookingOverlays_AreaType_Home"),
        (typeof(Area_Allowed), "BetterLookingOverlays_AreaType_Allowed"),
        (typeof(Area_BuildRoof), "BetterLookingOverlays_AreaType_BuildRoof"),
        (typeof(Area_NoRoof), "BetterLookingOverlays_AreaType_NoRoof"),
        (typeof(Area_SnowOrSandClear), "BetterLookingOverlays_AreaType_SnowOrSandClear"),
        (typeof(Area_PollutionClear), "BetterLookingOverlays_AreaType_PollutionClear"),
    };

    private static readonly QuickSearchWidget search = new QuickSearchWidget();

    private static readonly Dictionary<string, FillPattern> defaults = new Dictionary<string, FillPattern>
    {
        { GrowingKey, FillPattern.Dots },
        { StockpileKey, FillPattern.Crosshatch },
        { DumpingKey, FillPattern.Diagonal },
        { FishingKey, FillPattern.Waves },
    };

    private static List<TypeEntry> types;

    public static FillPattern Default(string key) => defaults.TryGetValue(key, out FillPattern p) ? p : FillPattern.None;

    public static FillPattern PatternFor(string key)
    {
        Dictionary<string, string> chosen = BetterLookingOverlaysMod.Settings.zonePatterns;
        if (chosen != null && chosen.TryGetValue(key, out string name) && Enum.TryParse(name, out FillPattern p))
        {
            return p;
        }
        return Default(key);
    }

    // The pattern to highlight on a selected zone, or None when patterns or the highlight are off.
    public static FillPattern SelectedPatternFor(Zone zone)
    {
        BetterLookingOverlaysSettings settings = BetterLookingOverlaysMod.Settings;
        return settings.fillPatterns && settings.highlightSelectedPattern ? PatternFor(KeyFor(zone)) : FillPattern.None;
    }

    // An area's pattern, or None while patterns are off.
    public static FillPattern PatternFor(Area area) =>
        BetterLookingOverlaysMod.Settings.fillPatterns ? PatternFor(area.GetType().FullName) : FillPattern.None;

    public static void SetPattern(string key, FillPattern pattern)
    {
        BetterLookingOverlaysSettings settings = BetterLookingOverlaysMod.Settings;
        if (settings.zonePatterns == null)
        {
            settings.zonePatterns = new Dictionary<string, string>();
        }
        settings.zonePatterns[key] = pattern.ToString();
        ZoneFill.NoteSettingsChanged();
    }

    public static string KeyFor(Zone zone)
    {
        if (zone.GetType() == typeof(Zone_Stockpile) && IsDumping((Zone_Stockpile)zone))
        {
            return DumpingKey;
        }
        return zone.GetType().FullName;
    }

    // Stockpile presets are not saved, but only the dumping one allows chunks, so the filter tells them apart.
    private static bool IsDumping(Zone_Stockpile stockpile)
    {
        ThingCategoryDef chunks = ThingCategoryDefOf.Chunks;
        ThingFilter filter = stockpile.settings?.filter;
        return filter != null && filter.AllowedThingDefs.Any(d => d.IsWithinCategory(chunks));
    }

    // Vanilla types first, then every other Zone subclass found in loaded assemblies, tagged with its mod.
    public static List<TypeEntry> Types
    {
        get
        {
            if (types == null)
            {
                types = FindTypes();
            }
            return types;
        }
    }

    private static List<TypeEntry> FindTypes()
    {
        List<TypeEntry> vanilla = new List<TypeEntry>
        {
            new TypeEntry { key = GrowingKey, label = "BetterLookingOverlays_ZoneType_Growing".Translate() },
            new TypeEntry { key = StockpileKey, label = "BetterLookingOverlays_ZoneType_Stockpile".Translate() },
            new TypeEntry { key = DumpingKey, label = "BetterLookingOverlays_ZoneType_Dumping".Translate() },
        };
        List<TypeEntry> others = new List<TypeEntry>();
        foreach (Type type in typeof(Zone).AllSubclassesNonAbstract())
        {
            string key = type.FullName;
            if (key == GrowingKey || key == StockpileKey)
            {
                continue;
            }
            if (key == FishingKey)
            {
                vanilla.Add(new TypeEntry { key = key, label = "BetterLookingOverlays_ZoneType_Fishing".Translate() });
                continue;
            }
            others.Add(new TypeEntry { key = key, label = type.Name, modName = ModNameOf(type) });
        }
        others.Sort(ByModThenLabel);
        vanilla.AddRange(others);

        List<TypeEntry> otherAreas = new List<TypeEntry>();
        foreach ((Type type, string labelKey) in vanillaAreas)
        {
            vanilla.Add(new TypeEntry { key = type.FullName, label = labelKey.Translate(), isArea = true });
        }
        foreach (Type type in typeof(Area).AllSubclassesNonAbstract())
        {
            if (!vanillaAreas.Any(a => a.type == type))
            {
                otherAreas.Add(new TypeEntry { key = type.FullName, label = type.Name, modName = ModNameOf(type), isArea = true });
            }
        }
        otherAreas.Sort(ByModThenLabel);
        vanilla.AddRange(otherAreas);
        return vanilla;
    }

    private static int ByModThenLabel(TypeEntry a, TypeEntry b) =>
        string.Compare(a.modName + a.label, b.modName + b.label, StringComparison.OrdinalIgnoreCase);

    private static string ModNameOf(Type type)
    {
        System.Reflection.Assembly assembly = type.Assembly;
        foreach (ModContentPack mod in LoadedModManager.RunningModsListForReading)
        {
            if (mod.assemblies.loadedAssemblies.Contains(assembly))
            {
                return mod.Name;
            }
        }
        return assembly.GetName().Name;
    }

    // Settings window block: the toggle, and while it is on the per-type choices.
    public static void DoSettings(Listing_Standard listing)
    {
        bool enabled = BetterLookingOverlaysMod.Settings.fillPatterns;
        bool before = enabled;
        listing.CheckboxLabeled("BetterLookingOverlays_FillPatterns".Translate(), ref enabled,
            "BetterLookingOverlays_FillPatternsTip".Translate());
        if (enabled != before)
        {
            BetterLookingOverlaysMod.Settings.fillPatterns = enabled;
            // Patterns are baked into the zone meshes, so a change needs them rebuilt.
            ZoneFill.RebuildZoneMeshes();
        }
        if (!enabled)
        {
            return;
        }
        // Drawn each frame with the selected line, so nothing needs rebuilding.
        listing.CheckboxLabeled("BetterLookingOverlays_HighlightSelectedPattern".Translate(), ref BetterLookingOverlaysMod.Settings.highlightSelectedPattern,
            "BetterLookingOverlays_HighlightSelectedPatternTip".Translate());

        listing.Gap(6f);
        search.OnGUI(listing.GetRect(24f));
        listing.Gap(6f);
        bool? group = null;
        foreach (TypeEntry entry in Types)
        {
            string text = entry.modName == null ? entry.label : "BetterLookingOverlays_ZoneTypeWithMod".Translate(entry.label, entry.modName).ToString();
            if (!search.filter.Matches(text))
            {
                continue;
            }
            if (group != entry.isArea)
            {
                group = entry.isArea;
                listing.Label((entry.isArea ? "BetterLookingOverlays_PatternGroupAreas" : "BetterLookingOverlays_PatternGroupZones").Translate());
            }
            Rect row = listing.GetRect(28f);
            Rect label = new Rect(row.x, row.y, row.width - 168f, row.height);
            Rect button = new Rect(row.xMax - 160f, row.y, 160f, row.height);
            Widgets.Label(label, text);
            if (Widgets.ButtonText(button, PatternLabel(PatternFor(entry.key))))
            {
                string key = entry.key;
                List<FloatMenuOption> options = new List<FloatMenuOption>();
                foreach (FillPattern pattern in Enum.GetValues(typeof(FillPattern)))
                {
                    FillPattern chosen = pattern;
                    options.Add(new FloatMenuOption(PatternLabel(chosen), () =>
                    {
                        SetPattern(key, chosen);
                        ZoneFill.RebuildZoneMeshes();
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
        }
    }

    public static string PatternLabel(FillPattern pattern) => ("BetterLookingOverlays_Pattern_" + pattern).Translate();
}
