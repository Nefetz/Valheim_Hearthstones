using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Hearthstone
{
    /// <summary>Asks the server where bound ships are. Clients only know about ships near them.</summary>
    internal static class ShipLocator
    {
        internal class Entry
        {
            internal ZDOID Ship = ZDOID.None;
            internal Vector3 Position;
            internal float RequestedAt = float.MinValue;
            internal float AnsweredAt = float.MinValue;

            internal bool Answered => AnsweredAt > float.MinValue;
            internal bool Missing => Answered && Ship.IsNone();
        }

        private const string FindRpc = "mods.hearthstone.findship";
        private const string ResultRpc = "mods.hearthstone.shipresult";
        private const float ServerMissSeconds = 5f;

        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();

        // Server only: a full search goes through the whole world, so remember results, also "not found" for a moment.
        private static readonly Dictionary<string, ZDOID> KnownShips = new Dictionary<string, ZDOID>();
        private static readonly Dictionary<string, float> MissedUntil = new Dictionary<string, float>();

        internal static Entry Get(string shipId)
        {
            if (!Entries.TryGetValue(shipId, out var entry))
                Entries[shipId] = entry = new Entry();
            return entry;
        }

        /// <summary>Asks again if the last request is older than the interval.</summary>
        internal static void Refresh(string shipId, float interval)
        {
            var entry = Get(shipId);
            if (Time.time - entry.RequestedAt < interval || ZRoutedRpc.instance == null)
                return;

            entry.RequestedAt = Time.time;
            ZRoutedRpc.instance.InvokeRoutedRPC(FindRpc, shipId);
        }

        /// <summary>The ship itself if it is loaded here, otherwise null.</summary>
        internal static Ship FindLoaded(Entry entry)
        {
            if (entry.Ship.IsNone())
                return null;

            var instance = ZNetScene.instance.FindInstance(entry.Ship);
            return instance ? instance.GetComponent<Ship>() : null;
        }

        private static void Client_Result(long sender, string shipId, ZDOID ship, Vector3 position)
        {
            var entry = Get(shipId);
            entry.AnsweredAt = Time.time;
            entry.Ship = ship;
            entry.Position = position;
        }

        private static void Server_Find(long sender, string shipId)
        {
            if (!ZNet.instance.IsServer() || string.IsNullOrEmpty(shipId))
                return;

            var zdo = Server_GetShip(shipId);
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, ResultRpc, shipId,
                zdo != null ? zdo.m_uid : ZDOID.None, zdo != null ? zdo.GetPosition() : Vector3.zero);
        }

        private static ZDO Server_GetShip(string shipId)
        {
            if (KnownShips.TryGetValue(shipId, out var known) && IsShip(ZDOMan.instance.GetZDO(known), shipId))
                return ZDOMan.instance.GetZDO(known);

            if (MissedUntil.TryGetValue(shipId, out var until) && Time.time < until)
                return null;

            KnownShips.Remove(shipId);
            foreach (var id in ZDOExtraData.GetAllZDOIDsWithHash(ZDOExtraData.Type.String, ShipBinding.ShipIdKey))
            {
                var zdo = ZDOMan.instance.GetZDO(id);
                if (!IsShip(zdo, shipId))
                    continue;

                KnownShips[shipId] = id;
                return zdo;
            }

            MissedUntil[shipId] = Time.time + ServerMissSeconds;
            return null;
        }

        private static bool IsShip(ZDO zdo, string shipId) =>
            zdo != null && zdo.IsValid() && zdo.GetString(ShipBinding.ShipIdKey) == shipId;

        [HarmonyPatch(typeof(Game), "Start")]
        private static class RegisterPatch
        {
            private static void Postfix()
            {
                Entries.Clear();
                KnownShips.Clear();
                MissedUntil.Clear();
                ZRoutedRpc.instance.Register<string>(FindRpc, Server_Find);
                ZRoutedRpc.instance.Register<string, ZDOID, Vector3>(ResultRpc, Client_Result);
            }
        }
    }
}
