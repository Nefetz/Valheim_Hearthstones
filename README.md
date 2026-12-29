# Hearthstone

Two stones that teleport you to your claimed bed, or to the starting stones if you have none. Right-click one or press its hotbar key. Both are crafted by hand and share a 30-minute real-time cooldown, saved on the character.

The teleport takes 3 seconds to cast. Moving or losing health interrupts it, without using up the cooldown.

While on cooldown, the stones are greyed out in the inventory and hotbar and show the time left.

| Stone | Cost | Ores and metals |
|---|---|---|
| Hearthstone | 5 Stone, 2 Flint | Only if the world's portal modifier allows them |
| Molten Hearthstone | 5 Molten Core | Always, like a stone portal |

## Requirements

- BepInExPack Valheim
- Jötunn, 2.30.3 or newer recommended

In multiplayer, the server and every player need this mod and both requirements.

## Build

Needs the .NET SDK (8 or newer).

    dotnet build -c Release

`ValheimPath` and `BepInExPath` in `Hearthstone.csproj` point to the game and to the mod manager's "Development" profile. The profile needs BepInExPack Valheim and Jötunn installed before you build. To use another profile:

    dotnet build -c Release -p:BepInExPath="C:\path\to\profile\BepInEx"

Copy `bin\Release\Hearthstone.dll` to `BepInEx\plugins\Hearthstone` in the profile.

## Settings

`BepInEx\config\mods.hearthstone.cfg`, created on first start. The server's values apply to everyone.

- `CooldownMinutes` (30)
- `CastSeconds` (3)
- `IgnorePortalRestrictions` (false): let the basic Hearthstone carry ores and metals too

## Test

Start the game with the `-console` launch option, press F5, and enter `devcommands`, then `spawn HS_Hearthstone` or `spawn HS_MoltenHearthstone`. `hearthstone_reset` clears the cooldown; it needs no `devcommands`, but only works in singleplayer or for the host.
