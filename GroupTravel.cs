using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Jotunn.Entities;
using UnityEngine;

namespace Hearthstone
{
    /// <summary>
    /// Takes everyone near a hub along. The caster's game invites the players in range; each guest's own
    /// game checks its inventory and does the teleport, because only it is allowed to move that player.
    /// </summary>
    internal static class GroupTravel
    {
        internal const string CalledOffToken = "$msg_hs_calledoff";
        private const string InvitedToken = "$msg_hs_invited";
        private const string StayToken = "$msg_hs_stay";
        private const string BlockedToken = "$msg_hs_guestblocked";
        private const string WithToken = "$msg_hs_with";

        private const string InviteRpc = "mods.hearthstone.invite";
        private const string AnswerRpc = "mods.hearthstone.answer";
        private const string CancelRpc = "mods.hearthstone.cancel";
        private const string GoRpc = "mods.hearthstone.go";

        // Positions of other players lag a little, so don't be strict about someone standing on the edge.
        private const float EdgeTolerance = 0.5f;
        private const float AnswerSeconds = 2f;

        private class Guest
        {
            internal string Name;
            internal bool Answered;
            internal bool Blocked;
        }

        private class Invite
        {
            internal int CastId;
            internal string Caster;
            internal bool AllowAllItems;
            internal float Start;
            internal float Duration;
            internal bool Blocked;
        }

        // The caster's side. No hub means nobody is travelling along.
        private static HearthHub s_hub;
        private static int s_castId;
        private static bool s_allowAllItems;
        private static float s_castEnd;
        private static readonly Dictionary<long, Guest> Guests = new Dictionary<long, Guest>();

        // The guest's side, by caster. Two players may cast at the same time; the first to finish wins.
        private static readonly Dictionary<long, Invite> Invites = new Dictionary<long, Invite>();

        internal static void AddTranslations(CustomLocalization localization)
        {
            localization.AddTranslation(InvitedToken, "is taking you along. Step out of the circle to stay.");
            localization.AddTranslation(StayToken, "You stay behind");
            localization.AddTranslation(CalledOffToken, "The journey was called off");
            localization.AddTranslation(BlockedToken, "carries items that can't be teleported");
            localization.AddTranslation(WithToken, "Travelling with");
        }

        // ---- Caster ----

        internal static void Begin(Player caster, bool allowAllItems)
        {
            Guests.Clear();
            s_hub = HearthHub.Find(caster.transform.position);
            s_castId++;
            s_allowAllItems = allowAllItems;
            s_castEnd = Time.time + Plugin.CastSeconds.Value;
        }

        /// <summary>Called every frame of the cast: people may walk in or out.</summary>
        internal static void UpdateCaster(Player caster)
        {
            if (!s_hub)
            {
                Cancel(CalledOffToken);
                return;
            }

            s_hub.Highlight();

            var present = new HashSet<long>();
            foreach (var player in Player.GetAllPlayers())
            {
                var peer = player.GetOwner();
                if (player == caster || peer == 0L || player.IsDead())
                    continue;

                var invited = Guests.ContainsKey(peer);
                if (!s_hub.Covers(player.transform.position, invited ? EdgeTolerance : 0f))
                    continue;

                present.Add(peer);
                if (invited)
                    continue;

                Guests[peer] = new Guest { Name = player.GetPlayerName() };
                Send(peer, InviteRpc, s_castId, caster.GetPlayerName(), s_allowAllItems,
                    Mathf.Max(0f, s_castEnd - Time.time));
            }

            foreach (var peer in Guests.Keys.Where(peer => !present.Contains(peer)).ToList())
            {
                Guests.Remove(peer);
                Send(peer, CancelRpc, s_castId, StayToken);
            }
        }

        /// <summary>True while an answer is still on its way. Whoever doesn't answer in time stays behind.</summary>
        internal static bool IsWaiting =>
            Time.time < s_castEnd + AnswerSeconds && Guests.Values.Any(guest => !guest.Answered);

        /// <summary>Says who can't travel with the stone, or null.</summary>
        internal static string GetBlockedText()
        {
            var blocked = Guests.Values.FirstOrDefault(guest => guest.Blocked);
            return blocked != null ? $"{blocked.Name} {BlockedToken}" : null;
        }

        /// <summary>The caster is on the way: send everyone else to the same place.</summary>
        internal static void Depart(string shipId, ZDOID ship, Vector3 position)
        {
            var index = 0;
            foreach (var guest in Guests)
            {
                if (guest.Value.Answered)
                    Send(guest.Key, GoRpc, s_castId, shipId, ship, position, ++index);
                else
                    Send(guest.Key, CancelRpc, s_castId, StayToken);
            }

            Clear();
        }

        internal static void Cancel(string reason)
        {
            foreach (var peer in Guests.Keys)
                Send(peer, CancelRpc, s_castId, reason);
            Clear();
        }

        private static void Clear()
        {
            Guests.Clear();
            s_hub = null;
        }

        private static void Caster_Answer(long sender, int castId, bool blocked)
        {
            if (castId != s_castId || !Guests.TryGetValue(sender, out var guest))
                return;

            guest.Answered = true;
            guest.Blocked = blocked;

            // Warn right away: there may be enough time left to step out of the circle.
            if (blocked && Player.m_localPlayer)
                HearthstoneUse.Show(Player.m_localPlayer, GetBlockedText());
        }

        // ---- Guest ----

        /// <summary>For the action bar.</summary>
        internal static bool TryGetInvite(out string text, out float progress)
        {
            var invite = Invites.Values.OrderBy(i => i.Start + i.Duration).FirstOrDefault();
            text = invite != null ? $"{WithToken} {invite.Caster}" : null;
            progress = invite != null ? Mathf.Clamp01((Time.time - invite.Start) / Mathf.Max(0.01f, invite.Duration)) : 0f;
            return invite != null;
        }

        /// <summary>Called every frame: keeps the casters informed about our inventory.</summary>
        internal static void UpdateGuest()
        {
            if (Invites.Count == 0)
                return;

            var player = Player.m_localPlayer;
            if (!player)
            {
                Invites.Clear();
                return;
            }

            var hub = HearthHub.Find(player.transform.position, EdgeTolerance);
            if (hub)
                hub.Highlight();

            foreach (var pair in Invites.ToList())
            {
                // The caster disconnected or never finished.
                if (Time.time > pair.Value.Start + pair.Value.Duration + 10f)
                {
                    Invites.Remove(pair.Key);
                    continue;
                }

                var blocked = !player.IsTeleportable(pair.Value.AllowAllItems);
                if (blocked != pair.Value.Blocked)
                    Answer(player, pair.Key, pair.Value, blocked);
            }
        }

        private static void Answer(Player player, long caster, Invite invite, bool blocked)
        {
            invite.Blocked = blocked;
            Send(caster, AnswerRpc, invite.CastId, blocked);
            HearthstoneUse.Show(player, blocked ? "$msg_noteleport" : $"{invite.Caster} {InvitedToken}");
        }

        private static void Guest_Invite(long sender, int castId, string caster, bool allowAllItems, float duration)
        {
            var player = Player.m_localPlayer;
            if (!player)
                return;

            var invite = new Invite
            {
                CastId = castId, Caster = caster, AllowAllItems = allowAllItems, Start = Time.time, Duration = duration
            };
            Invites[sender] = invite;
            Answer(player, sender, invite, !player.IsTeleportable(allowAllItems));
        }

        private static void Guest_Cancel(long sender, int castId, string reason)
        {
            if (TakeInvite(sender, castId) != null && Player.m_localPlayer)
                HearthstoneUse.Show(Player.m_localPlayer, reason);
        }

        private static void Guest_Go(long sender, int castId, string shipId, ZDOID ship, Vector3 position, int index)
        {
            var player = Player.m_localPlayer;
            var invite = TakeInvite(sender, castId);
            if (invite == null || !player || player.IsDead() || player.IsTeleporting())
                return;

            // Check everything again here: nobody gets moved who isn't at a hub or carries forbidden items.
            if (player.IsSleeping() || !HearthHub.Find(player.transform.position, EdgeTolerance * 2f)
                || !player.IsTeleportable(invite.AllowAllItems))
            {
                HearthstoneUse.Show(player, StayToken);
                return;
            }

            // Seats and ship controls would pull the player straight back.
            player.StopDoodadControl();
            player.AttachStop();

            var started = shipId != ""
                ? ShipTravel.TryStartAsGuest(player, shipId, ship, position, index)
                : player.TeleportTo(position + SpreadOut(index), player.transform.rotation, true);

            if (!started)
                HearthstoneUse.Show(player, StayToken);
        }

        private static Invite TakeInvite(long caster, int castId)
        {
            if (!Invites.TryGetValue(caster, out var invite) || invite.CastId != castId)
                return null;

            Invites.Remove(caster);
            return invite;
        }

        // Just enough that nobody arrives inside someone else, and small enough for a tiny bedroom.
        private static Vector3 SpreadOut(int index) => Quaternion.Euler(0f, index * 137f, 0f) * Vector3.forward * 0.35f;

        private static void Send(long peer, string rpc, params object[] parameters) =>
            ZRoutedRpc.instance.InvokeRoutedRPC(peer, rpc, parameters);

        [HarmonyPatch(typeof(Game), "Start")]
        private static class RegisterPatch
        {
            private static void Postfix()
            {
                Clear();
                Invites.Clear();
                ZRoutedRpc.instance.Register<int, string, bool, float>(InviteRpc, Guest_Invite);
                ZRoutedRpc.instance.Register<int, bool>(AnswerRpc, Caster_Answer);
                ZRoutedRpc.instance.Register<int, string>(CancelRpc, Guest_Cancel);
                ZRoutedRpc.instance.Register<int, string, ZDOID, Vector3, int>(GoRpc, Guest_Go);
            }
        }
    }
}
