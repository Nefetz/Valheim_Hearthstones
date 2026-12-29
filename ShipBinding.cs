using System;
using HarmonyLib;
using Jotunn.Entities;
using UnityEngine;

namespace Hearthstone
{
    /// <summary>
    /// Links a stone to a ship. The game gives ships new network ids every time the world loads,
    /// so a bound ship carries its own permanent id, and the stone remembers that.
    /// </summary>
    internal static class ShipBinding
    {
        private const string BoundToken = "$msg_hs_shipbound";
        private const string SameToken = "$msg_hs_shipsame";
        private const string RebindToken = "$msg_hs_shiprebind";
        private const string UnboundToken = "$msg_hs_shipunbound";
        private const string DrakkarOnlyToken = "$msg_hs_drakkaronly";
        private const string TooltipToken = "$item_hs_shipbound";
        private const string TooltipUnboundToken = "$item_hs_shipunbound";

        // The Ashlands ship
        private static readonly int DrakkarPrefab = "VikingShip_Ashlands".GetStableHashCode();

        // On the stone
        private const string ItemIdKey = "mods.hearthstone.ship";
        private const string ItemNameKey = "mods.hearthstone.shipname";

        // On the ship
        internal static readonly int ShipIdKey = "mods.hearthstone.shipid".GetStableHashCode();
        private const string SetIdRpc = "mods.hearthstone.setshipid";

        private const float RebindSeconds = 5f;

        private static Ship s_rebindShip;
        private static float s_rebindUntil;

        // Waiting for the ship's owner to store the id.
        private static ItemDrop.ItemData s_pendingStone;
        private static Ship s_pendingShip;
        private static float s_pendingUntil;

        internal static void AddTranslations(CustomLocalization localization)
        {
            localization.AddTranslation(BoundToken, "The stone is now bound to this ship:");
            localization.AddTranslation(SameToken, "The stone is already bound to this ship");
            localization.AddTranslation(RebindToken, "The stone belongs to another ship. Use it again to bind it to this one");
            localization.AddTranslation(UnboundToken, "Look at a ship and use the stone to bind it");
            localization.AddTranslation(DrakkarOnlyToken, "This stone can only be bound to a Drakkar");
            localization.AddTranslation(TooltipToken, "Bound to");
            localization.AddTranslation(TooltipUnboundToken, "Not bound to a ship");
        }

        internal static string GetShipId(ItemDrop.ItemData stone) =>
            stone.m_customData.TryGetValue(ItemIdKey, out var id) ? id : "";

        internal static string GetShipName(ItemDrop.ItemData stone) =>
            stone.m_customData.TryGetValue(ItemNameKey, out var name) ? name : "";

        /// <summary>Returns false if the stone should be used to travel.</summary>
        internal static bool HandleUse(Player player, ItemDrop.ItemData stone)
        {
            var hovered = player.GetHoverObject();
            var ship = hovered ? hovered.GetComponentInParent<Ship>() : null;
            var boundId = GetShipId(stone);

            if (!ship)
            {
                if (boundId != "")
                    return false;

                HearthstoneUse.Show(player, UnboundToken);
                return true;
            }

            var nview = ship.GetComponent<ZNetView>();
            if (!nview || !nview.IsValid())
                return true;

            if (boundId != "" && nview.GetZDO().GetString(ShipIdKey) == boundId)
            {
                // Looking up at the own ship from the water or the shore: go on board.
                if (!ship.IsPlayerInBoat(player))
                    return false;

                HearthstoneUse.Show(player, SameToken);
                return true;
            }

            if (!CanBind(stone, nview.GetZDO()))
            {
                // Nothing to bind here, so a bound stone takes the player to its own ship.
                if (boundId != "")
                    return false;

                HearthstoneUse.Show(player, DrakkarOnlyToken);
                return true;
            }

            // Don't lose the link to another ship by accident.
            if (boundId != "" && !(s_rebindShip == ship && Time.time < s_rebindUntil))
            {
                s_rebindShip = ship;
                s_rebindUntil = Time.time + RebindSeconds;
                HearthstoneUse.Show(player, RebindToken);
                return true;
            }

            s_rebindShip = null;
            StartBinding(stone, ship, nview);
            return true;
        }

        private static bool CanBind(ItemDrop.ItemData stone, ZDO ship) =>
            stone.m_shared.m_name != Plugin.MoltenShipToken || ship.GetPrefab() == DrakkarPrefab;

        private static void StartBinding(ItemDrop.ItemData stone, Ship ship, ZNetView nview)
        {
            if (nview.GetZDO().GetString(ShipIdKey) == "")
            {
                if (!nview.HasOwner())
                    nview.ClaimOwnership();

                // Only the owner's changes are kept. This also reaches ourselves.
                nview.InvokeRPC(SetIdRpc, Guid.NewGuid().ToString("N"));
            }

            s_pendingStone = stone;
            s_pendingShip = ship;
            s_pendingUntil = Time.time + 5f;
        }

        /// <summary>Finishes the binding once the ship has its id.</summary>
        internal static void Update()
        {
            if (s_pendingStone == null)
                return;

            var player = Player.m_localPlayer;
            var nview = s_pendingShip ? s_pendingShip.GetComponent<ZNetView>() : null;
            if (!player || !nview || !nview.IsValid() || Time.time > s_pendingUntil
                || !player.GetInventory().ContainsItem(s_pendingStone))
            {
                s_pendingStone = null;
                return;
            }

            var id = nview.GetZDO().GetString(ShipIdKey);
            if (id == "")
                return;

            var piece = s_pendingShip.GetComponent<Piece>();
            var name = piece ? piece.m_name : "";
            s_pendingStone.m_customData[ItemIdKey] = id;
            s_pendingStone.m_customData[ItemNameKey] = name;
            s_pendingStone = null;
            HearthstoneUse.Show(player, $"{BoundToken} {name}");
        }

        [HarmonyPatch(typeof(Ship), "Awake")]
        private static class ShipAwakePatch
        {
            private static void Postfix(Ship __instance)
            {
                var nview = __instance.GetComponent<ZNetView>();
                if (!nview || nview.GetZDO() == null)
                    return;

                nview.Register<string>(SetIdRpc, (sender, id) =>
                {
                    // The first id wins if two players bind the same ship at once.
                    if (nview.IsOwner() && nview.GetZDO().GetString(ShipIdKey) == "")
                        nview.GetZDO().Set(ShipIdKey, id);
                });
            }
        }

        [HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetTooltip),
            typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool))]
        private static class TooltipPatch
        {
            private static void Postfix(ItemDrop.ItemData item, bool crafting, ref string __result)
            {
                if (crafting || !HearthstoneUse.IsShipStone(item))
                    return;

                __result += item.m_customData.TryGetValue(ItemNameKey, out var name)
                    ? $"\n\n{TooltipToken}: <color=orange>{name}</color>"
                    : $"\n\n<color=orange>{TooltipUnboundToken}</color>";
            }
        }
    }
}
