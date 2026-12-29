# Hearthstone

Stones that teleport you. Two lead to your claimed bed, or to the starting stones if you have none. The other two lead to a ship. Right-click one or press its hotbar key. All are crafted by hand and have a 30-minute real-time cooldown, saved on the character. The two home stones share one cooldown, the two ship stones another.

| Stone | Cost | Ores and metals |
|---|---|---|
| Hearthstone | 5 Stone, 2 Flint | Only if the world's portal modifier allows them |
| Molten Hearthstone | 5 Molten Core | Always, like a stone portal |
| Seafarer's Hearthstone | 5 Stone, 2 Flint, 5 Bronze Nails | Only if the world's portal modifier allows them |
| Molten Seafarer's Hearthstone | 5 Molten Core, 5 Iron Nails | Always, but it only binds to a Drakkar |

Look at a ship and use a ship stone to bind it. Use it anywhere else to return on board, even while the ship is sailing. While you carry the stone, its ship is marked on the map. It also works while swimming, and drowning doesn't interrupt it.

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
- `ShipCooldownMinutes` (30)
- `CastSeconds` (3)
- `ShowShipOnMap` (true): personal setting, not synced
- `IgnorePortalRestrictions` (false): let the Hearthstone and the Seafarer's Hearthstone carry ores and metals too

## Test

Start the game with the `-console` launch option, press F5, and enter `devcommands`, then `spawn HS_Hearthstone` `spawn HS_MoltenHearthstone`, `spawn HS_ShipHearthstone` or `spawn HS_MoltenShipHearthstone`. `hearthstone_reset` clears the cooldown; it needs no `devcommands`, but only works in singleplayer or for the host.
