using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AesirLineage.ragnarok {
    // Server -> client traffic for the Ragnarok cycle, on each client's own connection, so a client only takes cycle
    // updates from its server.
    //
    //   State      the cycle, its ring, and the living heralds and world bosses (on joining, and whenever it changes)
    //   Herald     a herald appeared, by biome, for the message
    //   WorldBoss  world bosses rose or were slain, by prefab, for the message
    internal enum WorldBossNews {
        Risen = 0,
        Slain = 1,
        // The last one, which ends Ragnarok.
        LastSlain = 2,
    }

    internal static class RagnarokNetwork {
        private const string StateRpc = "AL_RagnarokState";
        private const string HeraldRpc = "AL_RagnarokHerald";
        private const string WorldBossRpc = "AL_RagnarokWorldBoss";

        private const int StateFormat = 5;

        [HarmonyPatch(typeof(ZNet), nameof(ZNet.OnNewConnection))]
        private static class ZNet_OnNewConnection_Patch {
            private static void Postfix(ZNet __instance, ZNetPeer peer) {
                if (__instance.IsServer()) { return; }
                peer.m_rpc.Register<ZPackage>(StateRpc, OnClientState);
                peer.m_rpc.Register<int>(HeraldRpc, OnClientHerald);
                peer.m_rpc.Register<int, string, int>(WorldBossRpc, OnClientWorldBoss);
            }
        }

        // Before the client spawns, so its HUD and spawns have the cycle from the start.
        [HarmonyPatch(typeof(ZNet), nameof(ZNet.RPC_PeerInfo))]
        private static class ZNet_RPC_PeerInfo_Patch {
            private static void Postfix(ZNet __instance, ZRpc rpc) {
                if (!__instance.IsServer() || RagnarokSave.State == null) { return; }
                ZNetPeer peer = __instance.GetPeer(rpc);
                if (peer == null || !peer.IsReady()) { return; }
                peer.m_rpc.Invoke(StateRpc, WriteState(Ragnarok.Current));
            }
        }

        // ---------------------------------------------------------------------------------------
        // State
        // ---------------------------------------------------------------------------------------

        // Server: makes the snapshot live here and sends it to every client.
        internal static void BroadcastState(RagnarokSnapshot snapshot) {
            Ragnarok.Publish(snapshot);
            if (ZNet.instance == null || !ZNet.instance.IsServer()) { return; }
            foreach (ZNetPeer peer in ZNet.instance.GetPeers()) {
                if (peer.IsReady()) { peer.m_rpc.Invoke(StateRpc, WriteState(snapshot)); }
            }
        }

        private static ZPackage WriteState(RagnarokSnapshot snapshot) {
            ZPackage package = new ZPackage();
            package.Write(StateFormat);
            package.Write(snapshot.Active);
            package.Write((int)snapshot.Phase);
            package.Write(snapshot.Cycle);
            package.Write(snapshot.StartSeconds);
            package.Write(snapshot.EndSeconds);
            package.Write(snapshot.Spawns.Length);
            foreach (RagnarokSpawn spawn in snapshot.Spawns) {
                package.Write(spawn.Prefab);
                package.Write(spawn.Area.x);
                package.Write(spawn.Area.y);
            }
            package.Write(snapshot.RingCenter.x);
            package.Write(snapshot.RingCenter.y);
            package.Write(snapshot.RingRadius);
            return package;
        }

        private static void OnClientState(ZRpc rpc, ZPackage package) {
            int format = package.ReadInt();
            if (format != StateFormat) {
                Logger.LogError($"The server sent the Ragnarok cycle in format {format}, this client understands {StateFormat}. Update Aesir Lineage on both.");
                return;
            }
            Ragnarok.Publish(new RagnarokSnapshot(package.ReadBool(), (RagnarokPhase)package.ReadInt(), package.ReadInt(),
                package.ReadDouble(), package.ReadDouble(), ReadSpawns(package),
                new Vector2(package.ReadSingle(), package.ReadSingle()), package.ReadSingle()));
        }

        private static RagnarokSpawn[] ReadSpawns(ZPackage package) {
            RagnarokSpawn[] spawns = new RagnarokSpawn[package.ReadInt()];
            for (int i = 0; i < spawns.Length; i++) {
                spawns[i] = new RagnarokSpawn(package.ReadString(), new Vector2(package.ReadSingle(), package.ReadSingle()));
            }
            return spawns;
        }

        // ---------------------------------------------------------------------------------------
        // Heralds and world bosses
        // ---------------------------------------------------------------------------------------

        internal static void BroadcastHerald(Heightmap.Biome biome) {
            foreach (ZNetPeer peer in ZNet.instance.GetPeers()) {
                if (peer.IsReady()) { peer.m_rpc.Invoke(HeraldRpc, (int)biome); }
            }
            if (!ZNet.instance.IsDedicated()) { ShowHerald(biome); }
        }

        private static void OnClientHerald(ZRpc rpc, int biome) {
            ShowHerald((Heightmap.Biome)biome);
        }

        private static void ShowHerald(Heightmap.Biome biome) {
            string name = Localization.instance.Localize(RagnarokHeralds.ForBiome(biome)?.NameToken ?? "");
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center,
                Localization.instance.Localize("$al_herald_appeared", name, Ragnarok.BiomeName(biome)));
        }

        internal static void BroadcastWorldBosses(WorldBossNews news, List<RagnarokWorldBosses.WorldBoss> bosses, Heightmap.Biome biome = Heightmap.Biome.None) {
            string prefabs = string.Join(",", bosses.Select(b => b.Prefab));
            foreach (ZNetPeer peer in ZNet.instance.GetPeers()) {
                if (peer.IsReady()) { peer.m_rpc.Invoke(WorldBossRpc, (int)news, prefabs, (int)biome); }
            }
            if (!ZNet.instance.IsDedicated()) { ShowWorldBosses(news, prefabs, biome); }
        }

        private static void OnClientWorldBoss(ZRpc rpc, int news, string prefabs, int biome) {
            ShowWorldBosses((WorldBossNews)news, prefabs, (Heightmap.Biome)biome);
        }

        private static void ShowWorldBosses(WorldBossNews news, string prefabs, Heightmap.Biome biome) {
            List<RagnarokWorldBosses.WorldBoss> bosses = prefabs.Split(',').Select(RagnarokWorldBosses.Find).Where(b => b != null).ToList();
            string names = RagnarokWorldBosses.Names(bosses);
            Localization loc = Localization.instance;
            string text = news == WorldBossNews.LastSlain ? loc.Localize("$al_worldboss_slain", names)
                : news == WorldBossNews.Slain ? loc.Localize("$al_worldboss_fallen", names)
                : bosses.Count > 1 ? loc.Localize("$al_worldbosses_rise", names)
                : loc.Localize("$al_worldboss_rises", names, Ragnarok.BiomeName(biome));
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, text);
        }
    }
}
