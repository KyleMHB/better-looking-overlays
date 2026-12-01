# Better Looking Overlays

A RimWorld mod that outlines every zone in its own colour. Vanilla draws zone edges as soft strips along each cell. This mod draws one merged border per zone, with a glow that fades inward, and gives radius rings, placement previews, pens and room highlights the same outline.

It only changes how things look, so you can add it to or remove it from an existing save.

## Features

- One border per zone in the zone's own colour, with an inward glow and a faint fill. The selected zone gets a lighter border with a bright glow.
- The same outline on radius rings, placement previews, animal pens and room highlights.
- Borders on home, allowed, roof and clearing areas.
- Solid, dashed, long dash or dotted lines, and rounded corners.
- 11 fill patterns, chosen per zone and area type.
- Zone names written on the floor.
- The vanilla look for any zone type you prefer it on.

## Installation

Subscribe on the Steam Workshop, or build it from source as below. It needs [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) and runs on RimWorld 1.6 and 1.7.

## Usage

Zones and overlays use the new look as soon as the game loads. To change it, open Options > Mod Settings > Better Looking Overlays. The settings window shows a live preview.

### Auto Mod Config

A modlist curator can ship Better Looking Overlays settings through [Auto Mod Config (Continued)](https://steamcommunity.com/sharedfiles/filedetails/?id=3586136174). This is optional, and the mod works without it. An example preset is in `Extras/Better-Looking-Overlays-AutoConfig`. Copy that folder into `RimWorld/Mods` as a separate mod and edit its settings files. There are two with the same content: `Mod_BetterLookingOverlays_BetterLookingOverlaysMod.xml` for a local install and `Mod_3848789276_BetterLookingOverlaysMod.xml` for a Workshop subscription. The comment in each file lists every key and its values. The first import of a preset replaces the player's saved settings. When you raise the preset's version, Auto Mod Config merges the changed settings into the player's and keeps the player's own edits.

## Building from source

The project builds with the .NET SDK against RimWorld reference assemblies from NuGet.

```bash
dotnet build Source/BetterLookingOverlays.csproj -c Release
dotnet build Source/BetterLookingOverlays.csproj -c Release -p:RimWorldVersion=1.6
```

The builds go to `1.7/Assemblies` and `1.6/Assemblies`. `deploy.ps1` copies the mod into the game's `Mods` folder.

## Contributing

Contributions, issues, and feature requests are welcome.

## License

Released under the **GNU General Public License v3.0**. See [`LICENSE`](LICENSE) for the complete terms.

Commercial use is allowed. Distributed modified versions must remain under GPLv3 and make corresponding source available as required by the license.

## Links

Support me on Ko-fi.

[![Support me on Ko-fi](https://img.shields.io/badge/Support_me_on_Ko--fi-72a4f2?style=for-the-badge&logo=kofi&logoColor=white)](https://ko-fi.com/I7L525WMJ6)
[![GitHub Repository](https://img.shields.io/badge/GitHub-Repository-181717?style=for-the-badge&logo=github&logoColor=white)](https://github.com/KyleMHB/better-looking-overlays)
