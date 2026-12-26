# Phantom Limbs

Two RimWorld mods. Supports RimWorld 1.6 and 1.7.

| Mod | Contents | Requires |
| --- | --- | --- |
| [Phantom Limbs: Projectors](https://steamcommunity.com/sharedfiles/filedetails/?id=3801721179) | Brain implant that replaces missing body parts using psyfocus. Gauntlets that create weapons. | Harmony, Royalty |
| [Phantom Limbs: Phantoms](https://steamcommunity.com/sharedfiles/filedetails/?id=3843793038) | Expansion for Projectors. Adds the Phantom condition, new organs and leaving the body. | Projectors, Harmony, Biotech |

Combat Extended is supported by Projectors. Both mods are incompatible with the original Phantom Limbs mod.

## Install

Subscribe on the Steam Workshop, or copy both mod folders into `RimWorld/Mods`. Load Projectors before Phantoms.

## Source

C# is in each mod's `Source` folder. Compiled DLLs are in `1.6` and `1.7`.

To build, set the paths in each `.csproj`, then run `dotnet build`. Build Projectors first. The Combat Extended project requires Combat Extended.

## Usage rights

Projectors: [LICENSE.md](Phantom%20Limbs%20Projectors/LICENSE.md).
