# Hearthstone

Stones that teleport you. Two lead to your claimed bed, or to the starting stones if you have none. The other two lead to a ship. Right-click one or press its hotbar key. All are crafted by hand and have a 30-minute real-time cooldown, saved on the character. The two home stones share one cooldown, the two ship stones another.

| Stone | Cost | Ores and metals |
|---|---|---|
| Hearthstone | 5 Stone, 2 Flint | Only if the world's portal modifier allows them |
| Molten Hearthstone | 1 Hearthstone, 5 Molten Core | Always, like a stone portal |
| Seafarer's Hearthstone | 5 Stone, 2 Flint, 5 Bronze Nails | Only if the world's portal modifier allows them |
| Molten Seafarer's Hearthstone | 1 Seafarer's Hearthstone, 5 Molten Core, 5 Iron Nails | Always, but it only binds to a Drakkar |

A stone can't be crafted while the player carries one of the same kind (`CraftLimit.cs`).

Look at a ship and use a ship stone to bind it. Any number of players can bind their own stone to the same ship. Use it anywhere else to return on board, even while the ship is sailing. While you carry the stone, its ship is marked on the map. It also works while swimming, and drowning doesn't interrupt it.

The Hearthstone Hub is a building piece (hammer, near a stonecutter, 30 Grausten and 5 Molten Cores). When someone uses a stone within its range, all players in range travel to the same place. Only the caster's cooldown starts. If a player in range carries items the stone doesn't allow, nobody travels.

`HearthHub.cs` is the piece itself and `HubRing.cs` its glowing circle. `GroupTravel.cs` handles the messages between the caster's and the guests' games.

![A Hearthstone Hub at night, inside its glowing circle](images/hub.jpg)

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
- `HubRange` (4): radius of the hub in meters
- `ShowShipOnMap` (true): personal setting, not synced
- `IgnorePortalRestrictions` (false): let the Hearthstone and the Seafarer's Hearthstone carry ores and metals too

## Test

Start the game with the `-console` launch option, press F5, and enter `devcommands`, then `spawn HS_Hearthstone`, `spawn HS_MoltenHearthstone`, `spawn HS_ShipHearthstone` or `spawn HS_MoltenShipHearthstone`. `hearthstone_reset` clears the cooldown; it needs no `devcommands`, but only works in singleplayer or for the host.
