using HarmonyLib;
using UnityEngine;

namespace Hearthstone
{
    // Only runs when health is actually lost, so a fully blocked or dodged hit doesn't interrupt.
    [HarmonyPatch(typeof(Player), "OnDamaged")]
    internal static class InterruptPatch
    {
        private static void Postfix(Player __instance, HitData hit)
        {
            // Drowning is exactly when you need to get back on board.
            if (HearthstoneUse.CastingShipStone && hit.m_hitType == HitData.HitType.Drowning)
                return;

            HearthstoneUse.Interrupt(__instance);
        }
    }

    // Looks at the controls instead of the position, so standing on a sailing ship is fine.
    [HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
    internal static class MovePatch
    {
        private static void Postfix(Player __instance, bool jump, bool dodge)
        {
            // Someone who fell overboard has to keep swimming.
            if (HearthstoneUse.CastingShipStone && __instance.IsSwimming())
                return;

            // The move direction also covers auto-run.
            if (HearthstoneUse.Casting && (jump || dodge || __instance.GetMoveDir() != Vector3.zero))
                HearthstoneUse.Interrupt(__instance);
        }
    }

    // Shows the cast in the game's own action bar.
    [HarmonyPatch(typeof(Player), nameof(Player.GetActionProgress),
        new[] { typeof(string), typeof(float), typeof(Player.MinorActionData) },
        new[] { ArgumentType.Out, ArgumentType.Out, ArgumentType.Out })]
    internal static class CastBarPatch
    {
        // The HUD only shows actions longer than half a second.
        private static readonly Player.MinorActionData Shown = new Player.MinorActionData { m_duration = 1f };

        private static void Postfix(Player __instance, ref string name, ref float progress, ref Player.MinorActionData data)
        {
            if (__instance != Player.m_localPlayer)
                return;

            if (HearthstoneUse.Casting)
            {
                name = HearthstoneUse.CastingToken;
                progress = HearthstoneUse.CastProgress;
                data = Shown;
            }
            else if (GroupTravel.TryGetInvite(out var text, out var invited))
            {
                name = text;
                progress = invited;
                data = Shown;
            }
        }
    }
}
