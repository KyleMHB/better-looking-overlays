# Project instructions

Read and follow `E:\Coding\Templates\AGENTS.md`. For RimWorld game knowledge read `E:\Coding\Rimworld\AGENTS.md` and its `GAME.md`.

Better Looking Overlays (packageId `kylemhb.betterlookingoverlays`) replaces vanilla's soft per-cell edge strips with one merged outline. Zones get a border in their own colour with an inward glow. Every other overlay drawn through `GenDraw.DrawFieldEdges` gets the same outline, including radius rings, placement previews and pens. It targets RimWorld 1.6 and 1.7, and Harmony is the only dependency. The spec is `specs/zone-borders.md` in `KyleMHB/mod-ideas` (idea issue #6, wayfinder map #7). Its research files are on that repo's `research/*` branches.

## Rules

- Written from scratch. TD Enhancement Pack and Labels on Floor are prior art only: no code is copied from either (Labels on Floor is GPL-3.0, and TD Pack's approach is per-cell textures).
- Visual only. No defs, no save data, and no change to how zones, areas or placement work, so the mod can be added to or removed from a save.
- Take over the drawing at the one common point: a `Priority.First` prefix on the 5-argument `GenDraw.DrawFieldEdges`, plus `DrawRadiusRing`. Debug overlays stay vanilla.
- Read `zone.color` live; never cache a zone's colour outside the mesh build.
- Player-facing text goes through `Translate()` with keys starting `BetterLookingOverlays_` (see the Templates RimWorld guide, "Translatable by default").
- Before publishing, use the `rimworld-translate` skill to bring Simplified Chinese and Russian to zero untranslated and zero outdated strings. Verify with `python ../RimWorldTranslate/rwtranslate.py --mod . status` and the translation check.

## Layout

- `Source/`: the mod's C#. Intermediates go to `work/obj/<version>/`.
- `1.6/Assemblies`, `1.7/Assemblies`: build output, selected by `LoadFolders.xml`. There is no root `Assemblies/`.
- `Languages/English/Keyed/BetterLookingOverlays.xml`: English text.
- `Extras/Better-Looking-Overlays-AutoConfig/`: an example Auto Mod Config preset, a separate mod a modlist curator copies into `RimWorld/Mods`. It is deployed inside the main mod and `LoadFolders.xml` does not name it, so the game never loads it from there. Its two settings files, one named for the local folder `BetterLookingOverlays` and one for the Workshop id 3848789276, have the same content and list every saved key; change them together when a setting is added. Keep its `Defs/Preset.xml` `<version>` at the mod version the preset was written for, and change it only when the preset's content changes. `About.xml` loads after `Garethp.ModlistConfigurator` so an import lands before the constructor reads settings.

## Commands

- Build 1.7: `dotnet build Source/BetterLookingOverlays.csproj -c Release`
- Build 1.6: `dotnet build Source/BetterLookingOverlays.csproj -c Release -p:RimWorldVersion=1.6` (net472 against `Krafs.Rimworld.Ref` 1.6.4871. The installed game is 1.7, so the 1.6 build is only compile-checked.)
- Translation check: runs after every build; by hand, `python ../RimWorldTranslate/rwtranslate.py --mod . check`
- Deploy both builds to `RimWorld/Mods/BetterLookingOverlays`: `powershell -ExecutionPolicy Bypass -File deploy.ps1`
- Enable the commit hook once per clone: `git config core.hooksPath .githooks`
