using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using AesirLineage.common;

namespace AesirLineage.ragnarok {
    // The heralds and world bosses alive in the world, kept by the server.
    //
    // The world itself is the record of them. The game gives every object a new ZDO id each time it loads a world, so an
    // id saved beside the world points at nothing after a restart; they are found again by their prefabs instead. That
    // also keeps the two in step when a server goes down between saves.
    internal static class RagnarokTracker {
        internal sealed class Tracked {
            internal ZDOID Id;
            internal string Prefab;
            internal bool IsWorldBoss;
            // The centre of its area on the map, moved to it whenever it strays out (RagnarokMap).
            internal Vector2 Area;
        }

        private static readonly List<Tracked> alive = new List<Tracked>();

        internal static IEnumerable<Tracked> Heralds => alive.Where(t => !t.IsWorldBoss);
        internal static IEnumerable<Tracked> WorldBosses => alive.Where(t => t.IsWorldBoss);

        internal static void Reset() {
            alive.Clear();
        }

        // Every herald and world boss in the world just loaded.
        internal static void FindInWorld() {
            alive.Clear();
            Dictionary<int, string> prefabs = RagnarokHeralds.All.Select(h => h.Prefab).Concat(RagnarokWorldBosses.All.Select(b => b.Prefab))
                .ToDictionary(name => name.GetStableHashCode());
            foreach (ZDO zdo in ZDOMan.instance.m_objectsByID.Values) {
                if (prefabs.TryGetValue(zdo.GetPrefab(), out string prefab)) { Add(zdo, prefab); }
            }
            if (alive.Count > 0) {
                Logger.LogInfo($"Ragnarok: found {Heralds.Count()} herald(s) and {WorldBosses.Count()} world boss(es) in the world.");
            }
        }

        internal static void Add(ZDO zdo, string prefab) {
            Vector3 position = zdo.GetPosition();
            alive.Add(new Tracked() {
                Id = zdo.m_uid,
                Prefab = prefab,
                IsWorldBoss = RagnarokWorldBosses.Find(prefab) != null,
                Area = new Vector2(position.x, position.z),
            });
        }

        // Moves the areas of those that strayed, and forgets the dead: a creature's owner destroys it on death, and the
        // server hears of it wherever that happened. Returns the world bosses that died.
        internal static List<RagnarokWorldBosses.WorldBoss> Update() {
            List<RagnarokWorldBosses.WorldBoss> slain = new List<RagnarokWorldBosses.WorldBoss>();
            for (int i = alive.Count - 1; i >= 0; i--) {
                Tracked tracked = alive[i];
                ZDO zdo = ZDOMan.instance.GetZDO(tracked.Id);
                if (zdo == null) {
                    alive.RemoveAt(i);
                    if (tracked.IsWorldBoss) { slain.Add(RagnarokWorldBosses.Find(tracked.Prefab)); }
                    Logger.LogInfo($"Ragnarok: {tracked.Prefab} is dead.");
                    continue;
                }
                Vector3 position = zdo.GetPosition();
                Vector2 at = new Vector2(position.x, position.z);
                if (Vector2.Distance(at, tracked.Area) > RagnarokMap.AreaRadius) { tracked.Area = at; }
            }
            return slain;
        }

        // What the clients are told, for their maps and HUDs.
        internal static RagnarokSpawn[] Snapshot() {
            return alive.Select(t => new RagnarokSpawn(t.Prefab, t.Area)).ToArray();
        }
    }
}
