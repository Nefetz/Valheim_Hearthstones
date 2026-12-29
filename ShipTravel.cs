using HarmonyLib;
using Jotunn.Entities;
using UnityEngine;

namespace Hearthstone
{
    /// <summary>
    /// Lands the player on the bound ship. Someone may be sailing it, so the destination is updated
    /// until the player has arrived.
    /// </summary>
    internal static class ShipTravel
    {
        internal const string MissingToken = "$msg_hs_shipmissing";

        // The game itself waits at least 8 seconds before it ends a long teleport.
        private const float GameWaitSeconds = 8f;
        private const float GiveUpSeconds = 40f;

        private static string s_shipId = "";
        private static float s_searchStart;
        private static bool s_travelling;
        private static float s_travelStart;

        private static ShipLocator.Entry Location => ShipLocator.Get(s_shipId);

        // Only an answer since the cast began counts.
        internal static bool HasAnswer => Location.AnsweredAt >= s_searchStart;
        internal static bool IsMissing => HasAnswer && Location.Missing;

        internal static void AddTranslations(CustomLocalization localization) =>
            localization.AddTranslation(MissingToken, "The stone can't find your ship");

        internal static void StartSearch(string shipId)
        {
            s_shipId = shipId;
            s_searchStart = Time.time;
            s_travelling = false;
            ShipLocator.Refresh(shipId, 0f);
        }

        /// <summary>Called every frame: keeps the ship's position fresh during the cast and the trip.</summary>
        internal static void UpdateSearch()
        {
            if (s_travelling || (HearthstoneUse.Casting && s_shipId != ""))
                ShipLocator.Refresh(s_shipId, 1f);
        }

        internal static bool TryStart(Player player)
        {
            if (!HasAnswer || Location.Missing)
            {
                HearthstoneUse.Show(player, MissingToken);
                return false;
            }

            if (!player.TeleportTo(Location.Position + Vector3.up * 2f, player.transform.rotation, true))
                return false;

            s_travelling = true;
            s_travelStart = Time.time;
            return true;
        }

        private static Ship FindLoadedShip() => ShipLocator.FindLoaded(Location);

        /// <summary>A free spot in front of the helmsman, or the helmsman's own place.</summary>
        private static Vector3 GetDeckPosition(Ship ship)
        {
            var helm = ship.m_shipControlls.m_attachPoint.position;
            var up = ship.transform.up;
            var mask = LayerMask.GetMask("vehicle");

            foreach (var distance in new[] { 1.2f, 0.8f })
            {
                var above = helm + ship.transform.forward * distance + up * 1.5f;
                if (Physics.Raycast(above, -up, out var hit, 2.5f, mask) && Vector3.Dot(hit.normal, up) > 0.7f)
                    return hit.point + up * 0.1f;
            }

            return helm + up * 0.1f;
        }

        [HarmonyPatch(typeof(Game), "Start")]
        private static class ResetPatch
        {
            private static void Postfix()
            {
                s_shipId = "";
                s_travelling = false;
            }
        }

        [HarmonyPatch(typeof(Player), "UpdateTeleport")]
        private static class ArrivalPatch
        {
            private static void Prefix(Player __instance, bool ___m_teleporting, ref float ___m_teleportTimer,
                ref Vector3 ___m_teleportTargetPos, ref Quaternion ___m_teleportTargetRot,
                Vector3 ___m_teleportFromPos, Quaternion ___m_teleportFromRot)
            {
                if (!s_travelling || !___m_teleporting || __instance != Player.m_localPlayer)
                    return;

                var ship = FindLoadedShip();
                if (ship)
                {
                    ___m_teleportTargetPos = GetDeckPosition(ship);
                    var forward = ship.transform.forward;
                    forward.y = 0f;
                    ___m_teleportTargetRot = Quaternion.LookRotation(forward);
                    return;
                }

                // Sunk on the way, or it never loads: go back to where the trip started.
                if (IsMissing || Time.time - s_travelStart > GiveUpSeconds)
                {
                    s_travelling = false;
                    ___m_teleportTargetPos = ___m_teleportFromPos;
                    ___m_teleportTargetRot = ___m_teleportFromRot;
                    HearthstoneUse.RefundShipCooldown(__instance);
                    HearthstoneUse.Show(__instance, MissingToken);
                    return;
                }

                // Without the ship there is only water, so don't let the game end the teleport yet.
                ___m_teleportTargetPos = Location.Position + Vector3.up * 2f;
                ___m_teleportTimer = Mathf.Min(___m_teleportTimer, GameWaitSeconds - 1f);
            }

            private static void Postfix(Player __instance, bool ___m_teleporting, Rigidbody ___m_body)
            {
                if (!s_travelling || ___m_teleporting || __instance != Player.m_localPlayer)
                    return;

                s_travelling = false;

                // Move along with a ship under way instead of being swept off the deck.
                var ship = FindLoadedShip();
                var shipBody = ship ? ship.GetComponent<Rigidbody>() : null;
                if (shipBody)
                    ___m_body.linearVelocity = shipBody.linearVelocity;
            }
        }
    }
}
