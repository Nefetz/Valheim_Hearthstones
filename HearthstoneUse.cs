using System;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace Hearthstone
{
    // Handles both right-click in the inventory and the hotbar keys.
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UseItem))]
    internal static class HearthstoneUse
    {
        internal const string CooldownToken = "$msg_hs_cooldown";
        internal const string AttachedToken = "$msg_hs_attached";
        internal const string NoSpawnToken = "$msg_hs_nospawn";
        internal const string CastingToken = "$msg_hs_casting";
        internal const string InterruptedToken = "$msg_hs_interrupted";

        // Stored on the character, so relogging or crafting another stone doesn't reset it.
        // The two stones that lead home share one cooldown, and so do the two that lead to a ship.
        private const string LastUseKey = "mods.hearthstone.lastuse";
        private const string LastShipUseKey = "mods.hearthstone.lastuse.ship";

        // The running cast; no stone means not casting.
        private static ItemDrop.ItemData s_stone;
        private static Player s_caster;
        private static float s_castStart;

        internal static bool Casting => s_stone != null;
        internal static bool CastingShipStone => Casting && IsShipStone(s_stone);
        internal static float CastProgress =>
            Mathf.Clamp01((Time.time - s_castStart) / Mathf.Max(0.01f, Plugin.CastSeconds.Value));

        private static bool Prefix(Humanoid __instance, ItemDrop.ItemData item, bool __runOriginal)
        {
            // Another mod already blocked using items, for example because the player is downed.
            if (!__runOriginal)
                return false;

            if (item == null)
                return true;

            if (!IsHearthstone(item))
                return true;

            // The item may be in an open chest; it only works from the player's own inventory.
            if (!Casting && __instance is Player player && player == Player.m_localPlayer && player.GetInventory().ContainsItem(item))
            {
                // Looking at a ship binds the ship stone to it instead of travelling.
                if (!IsShipStone(item) || !ShipBinding.HandleUse(player, item))
                    StartCast(player, item);
            }

            return false;
        }

        internal static bool IsHearthstone(ItemDrop.ItemData item) =>
            item.m_shared.m_name == Plugin.BasicToken || item.m_shared.m_name == Plugin.MoltenToken || IsShipStone(item);

        internal static bool IsShipStone(ItemDrop.ItemData item) =>
            item.m_shared.m_name == Plugin.ShipToken || item.m_shared.m_name == Plugin.MoltenShipToken;

        private static bool IsMolten(ItemDrop.ItemData item) =>
            item.m_shared.m_name == Plugin.MoltenToken || item.m_shared.m_name == Plugin.MoltenShipToken;

        private static bool AllowsAllItems(ItemDrop.ItemData stone) =>
            IsMolten(stone) || Plugin.IgnorePortalRestrictions.Value;

        private static string CooldownKey(ItemDrop.ItemData stone) => IsShipStone(stone) ? LastShipUseKey : LastUseKey;

        /// <summary>The time left as text, or null if the stone is ready.</summary>
        internal static string GetCooldownText(Player player, ItemDrop.ItemData stone)
        {
            var remaining = RemainingCooldown(player, stone);
            if (remaining <= TimeSpan.Zero)
                return null;

            var seconds = (int)Math.Ceiling(remaining.TotalSeconds);
            return seconds >= 3600
                ? $"{seconds / 3600}h {seconds % 3600 / 60}m"
                : $"{seconds / 60}:{seconds % 60:00}";
        }

        private static void StartCast(Player player, ItemDrop.ItemData stone)
        {
            // Check up front, so nobody waits for a cast that can't work.
            if (player.IsTeleporting() || !CanTeleport(player, stone))
                return;

            s_stone = stone;
            s_caster = player;
            s_castStart = Time.time;

            if (IsShipStone(stone))
                ShipTravel.StartSearch(ShipBinding.GetShipId(stone));

            // Near a hub, everyone else in range comes along.
            GroupTravel.Begin(player, AllowsAllItems(stone));

            if (InventoryGui.IsVisible())
                InventoryGui.instance.Hide();
        }

        /// <summary>Called every frame by the plugin.</summary>
        internal static void UpdateCast()
        {
            if (!Casting)
                return;

            var player = s_caster;
            var stone = s_stone;

            // Logged out, died, dropped the stone or left through a portal.
            if (!player || player != Player.m_localPlayer || player.IsDead() || player.IsTeleporting()
                || !player.GetInventory().ContainsItem(stone))
            {
                StopCast();
                return;
            }

            // The server doesn't know this ship: it was destroyed or is in another world.
            if (IsShipStone(stone) && ShipTravel.IsMissing)
            {
                StopCast();
                Show(player, ShipTravel.MissingToken);
                return;
            }

            GroupTravel.UpdateCaster(player);

            if (CastProgress < 1f)
                return;

            // With a short cast time, the server's answer can take a little longer.
            if (IsShipStone(stone) && !ShipTravel.HasAnswer && Time.time - s_castStart < Plugin.CastSeconds.Value + 5f)
                return;

            if (GroupTravel.IsWaiting)
                return;

            // One guest with ore holds up everyone.
            var blocked = GroupTravel.GetBlockedText();
            if (blocked != null)
            {
                StopCast(blocked);
                Show(player, blocked);
                return;
            }

            // Check again: the player may have picked up ore or sat down in the meantime.
            if (CanTeleport(player, stone) && (IsShipStone(stone) ? ShipTravel.TryStart(player) : TryTeleportHome(player)))
                player.m_customData[CooldownKey(stone)] = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);

            // Guests who are already on their way aren't affected by this.
            StopCast();
        }

        private static bool TryTeleportHome(Player player)
        {
            if (TryGetSpawnPoint(out var target))
            {
                if (!player.TeleportTo(target, player.transform.rotation, true))
                    return false;

                GroupTravel.Depart("", ZDOID.None, target);
                return true;
            }

            Show(player, NoSpawnToken);
            return false;
        }

        internal static void Interrupt(Player player)
        {
            if (!Casting || player != s_caster)
                return;

            StopCast();
            Show(player, InterruptedToken);
        }

        /// <summary>For a trip that failed after it started.</summary>
        internal static void RefundShipCooldown(Player player) => player.m_customData.Remove(LastShipUseKey);

        private static void StopCast(string reasonForGuests = GroupTravel.CalledOffToken)
        {
            GroupTravel.Cancel(reasonForGuests);
            s_stone = null;
            s_caster = null;
        }

        /// <summary>Tells the player why, if the answer is no.</summary>
        private static bool CanTeleport(Player player, ItemDrop.ItemData stone)
        {
            var cooldown = GetCooldownText(player, stone);
            if (cooldown != null)
            {
                Show(player, $"{CooldownToken} ({cooldown})");
                return false;
            }

            // Seats, beds and ship controls would pull the player straight back.
            if (player.IsAttached())
            {
                Show(player, AttachedToken);
                return false;
            }

            // Same check portals use (true = stone portal). A few special items are blocked either way.
            if (!player.IsTeleportable(AllowsAllItems(stone)))
            {
                Show(player, "$msg_noteleport");
                return false;
            }

            return true;
        }

        internal static void ResetCooldowns(Player player)
        {
            player.m_customData.Remove(LastUseKey);
            player.m_customData.Remove(LastShipUseKey);
        }

        private static TimeSpan RemainingCooldown(Player player, ItemDrop.ItemData stone)
        {
            if (!player.m_customData.TryGetValue(CooldownKey(stone), out var raw)
                || !long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks))
                return TimeSpan.Zero;

            var elapsed = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - ticks);

            // The system clock was set back: ignore the old timestamp instead of locking the stone.
            if (elapsed < TimeSpan.Zero)
                return TimeSpan.Zero;

            var minutes = IsShipStone(stone) ? Plugin.ShipCooldownMinutes.Value : Plugin.CooldownMinutes.Value;
            return TimeSpan.FromMinutes(minutes) - elapsed;
        }

        // Same order as respawning: claimed bed first, otherwise the start temple.
        private static bool TryGetSpawnPoint(out Vector3 point)
        {
            var profile = Game.instance.GetPlayerProfile();
            if (profile.HaveCustomSpawnPoint())
            {
                point = profile.GetCustomSpawnPoint();
                return true;
            }

            if (ZoneSystem.instance.GetLocationIcon(Game.instance.m_StartLocation, out point))
            {
                point += Vector3.up * 2f;
                return true;
            }

            return false;
        }

        internal static void Show(Player player, string text) =>
            player.Message(MessageHud.MessageType.Center, text);
    }
}
