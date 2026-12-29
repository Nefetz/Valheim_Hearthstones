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

        // Stored on the character, shared by both stones, so relogging or crafting another doesn't reset it.
        private const string LastUseKey = "mods.hearthstone.lastuse";

        // The running cast; no stone means not casting.
        private static ItemDrop.ItemData s_stone;
        private static Player s_caster;
        private static float s_castStart;

        internal static bool Casting => s_stone != null;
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
                StartCast(player, item);

            return false;
        }

        internal static bool IsHearthstone(ItemDrop.ItemData item) =>
            item.m_shared.m_name == Plugin.BasicToken || item.m_shared.m_name == Plugin.MoltenToken;

        /// <summary>The time left as text, or null if the stones are ready.</summary>
        internal static string GetCooldownText(Player player)
        {
            var remaining = RemainingCooldown(player);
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
            if (player.IsTeleporting() || !CanTeleportHome(player, stone, out _))
                return;

            s_stone = stone;
            s_caster = player;
            s_castStart = Time.time;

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

            if (CastProgress < 1f)
                return;

            StopCast();

            // Check again: the player may have picked up ore or sat down in the meantime.
            if (CanTeleportHome(player, stone, out var target) && player.TeleportTo(target, player.transform.rotation, true))
                player.m_customData[LastUseKey] = DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
        }

        internal static void Interrupt(Player player)
        {
            if (!Casting || player != s_caster)
                return;

            StopCast();
            Show(player, InterruptedToken);
        }

        private static void StopCast()
        {
            s_stone = null;
            s_caster = null;
        }

        /// <summary>Tells the player why, if the answer is no.</summary>
        private static bool CanTeleportHome(Player player, ItemDrop.ItemData stone, out Vector3 target)
        {
            target = Vector3.zero;

            var cooldown = GetCooldownText(player);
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
            var allowAllItems = stone.m_shared.m_name == Plugin.MoltenToken || Plugin.IgnorePortalRestrictions.Value;
            if (!player.IsTeleportable(allowAllItems))
            {
                Show(player, "$msg_noteleport");
                return false;
            }

            if (!TryGetSpawnPoint(out target))
            {
                Show(player, NoSpawnToken);
                return false;
            }

            return true;
        }

        internal static void ResetCooldown(Player player) => player.m_customData.Remove(LastUseKey);

        private static TimeSpan RemainingCooldown(Player player)
        {
            if (!player.m_customData.TryGetValue(LastUseKey, out var raw)
                || !long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks))
                return TimeSpan.Zero;

            var elapsed = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - ticks);

            // The system clock was set back: ignore the old timestamp instead of locking the stone.
            if (elapsed < TimeSpan.Zero)
                return TimeSpan.Zero;

            return TimeSpan.FromMinutes(Plugin.CooldownMinutes.Value) - elapsed;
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

        private static void Show(Player player, string text) =>
            player.Message(MessageHud.MessageType.Center, text);
    }
}
