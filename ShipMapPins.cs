using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Hearthstone
{
    /// <summary>Shows the ships of all ship stones the player carries, on the minimap and the large map.</summary>
    [HarmonyPatch(typeof(Minimap), "UpdateDynamicPins")]
    internal static class ShipMapPins
    {
        private const float RequestSeconds = 2f;
        private const float MissingRequestSeconds = 10f;

        private static readonly Dictionary<string, Minimap.PinData> Pins = new Dictionary<string, Minimap.PinData>();
        private static readonly Dictionary<string, string> Carried = new Dictionary<string, string>();
        private static readonly List<string> Obsolete = new List<string>();
        private static Minimap s_minimap;
        private static float s_nextInventoryCheck;

        private static void Postfix(Minimap __instance, float dt, List<Minimap.PinData> ___m_pins, ref bool ___m_pinUpdateRequired)
        {
            // Every world has its own map object.
            if (s_minimap != __instance)
            {
                s_minimap = __instance;
                s_nextInventoryCheck = 0f;
                Pins.Clear();
            }

            if (Time.time >= s_nextInventoryCheck)
            {
                s_nextInventoryCheck = Time.time + 1f;
                FindCarriedStones();
                RemoveObsolete(__instance, ___m_pins);
            }

            foreach (var ship in Carried)
                UpdatePin(__instance, ship.Key, ship.Value, dt, ref ___m_pinUpdateRequired);
        }

        private static void FindCarriedStones()
        {
            Carried.Clear();
            if (!Plugin.ShowShipOnMap.Value || !Player.m_localPlayer)
                return;

            foreach (var item in Player.m_localPlayer.GetInventory().GetAllItems())
            {
                if (HearthstoneUse.IsShipStone(item) && ShipBinding.GetShipId(item) != "")
                    Carried[ShipBinding.GetShipId(item)] = ShipBinding.GetShipName(item);
            }
        }

        private static void RemoveObsolete(Minimap minimap, List<Minimap.PinData> allPins)
        {
            Obsolete.Clear();
            foreach (var pin in Pins)
            {
                // The game can also clear the whole map by itself.
                if (!Carried.ContainsKey(pin.Key) || ShipLocator.Get(pin.Key).Missing || !allPins.Contains(pin.Value))
                    Obsolete.Add(pin.Key);
            }

            foreach (var shipId in Obsolete)
            {
                minimap.RemovePin(Pins[shipId]);
                Pins.Remove(shipId);
            }
        }

        private static void UpdatePin(Minimap minimap, string shipId, string name, float dt, ref bool updateRequired)
        {
            var entry = ShipLocator.Get(shipId);
            ShipLocator.Refresh(shipId, entry.Missing ? MissingRequestSeconds : RequestSeconds);
            if (!entry.Answered || entry.Missing)
                return;

            var ship = ShipLocator.FindLoaded(entry);
            var target = ship ? ship.transform.position : entry.Position;

            if (!Pins.TryGetValue(shipId, out var pin))
            {
                // Not saved: the pin belongs to the stone, not to the map.
                pin = minimap.AddPin(target, Minimap.PinType.None, Localization.instance.Localize(name), false, false);
                pin.m_icon = Plugin.ShipPinIcon;
                Pins[shipId] = pin;
                return;
            }

            // Glide between two answers from the server, like the game does for other players.
            var position = Vector3.MoveTowards(pin.m_pos, target, 200f * dt);
            if (position == pin.m_pos)
                return;

            pin.m_pos = position;
            updateRequired = true;
        }
    }
}
