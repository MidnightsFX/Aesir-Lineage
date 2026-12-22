using Jotunn.Entities;
using Jotunn.Managers;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using AesirLineage.common;
using static AesirLineage.common.Deities;

namespace AesirLineage.ragnarok {
    // The world bosses that end a Ragnarok cycle, chosen at random each time. Each is a creature prefab of its own
    // from the mod's asset bundle (built in AesirLineageUnity, Aesir Lineage > Build world boss prefabs), given attacks
    // built from vanilla ones (see bosses/). Like the heralds they are fixed in code, because every machine has to
    // register the same prefabs at startup, before any server config arrives.
    internal static class RagnarokWorldBosses {
        // How far from an admin the one they place appears: in the area they have loaded, so it comes for them at once.
        private const float MinDistance = 35f;
        private const float MaxDistance = 70f;
        // Below this a world boss would rise in someone's yard.
        private const float LeastDistance = 50f;

        internal class WorldBoss {
            internal string Key;
            internal Action<GameObject> Build;
            internal Deity Deity;
            // False when the bundle has no prefab for it; it is then never raised.
            internal bool Registered;
            internal string Prefab => $"AL_WorldBoss_{Key}";
            internal string NameToken => $"$al_worldboss_{Key.ToLowerInvariant()}";
        }

        // Each soul goes to the deity its myth touches: Hermodr passed Modgud's bridge to bring Baldur back from Hel,
        // Sinmara keeps the fire of Hel's Ashlands, Hraesvelgr sits at the world's northern edge, Nidhogg gnaws the
        // world tree whose roots run through Freya's Mistlands, Skadi hung a serpent over Loki, Jormungandr's father, and
        // Vor, goddess of oaths, keeps the one the gods broke when they bound Fenrir with Gleipnir. Syn keeps Valhalla's
        // doors, and Saehrimnir is the boar butchered in its hall every night. Fjalarr crows to wake the giants, and
        // Gefjun bore her sons to one.
        internal static readonly List<WorldBoss> All = new List<WorldBoss>() {
            new WorldBoss() { Key = "Modgud", Build = bosses.Modgud.Build, Deity = Deity.Baldur },
            new WorldBoss() { Key = "Sinmara", Build = bosses.Sinmara.Build, Deity = Deity.Hel },
            new WorldBoss() { Key = "Hraesvelgr", Build = bosses.Hraesvelgr.Build, Deity = Deity.Vidarr },
            new WorldBoss() { Key = "Nidhogg", Build = bosses.Nidhogg.Build, Deity = Deity.Freya },
            new WorldBoss() { Key = "Jormungandr", Build = bosses.Jormungandr.Build, Deity = Deity.Skaldi },
            new WorldBoss() { Key = "Fenrir", Build = bosses.Fenrir.Build, Deity = Deity.Vor },
            new WorldBoss() { Key = "Saehrimnir", Build = bosses.Saehrimnir.Build, Deity = Deity.Syn },
            new WorldBoss() { Key = "Fjalarr", Build = bosses.Fjalarr.Build, Deity = Deity.Gefjun },
        };

        internal static WorldBoss Find(string name) {
            return All.FirstOrDefault(b => string.Equals(b.Key, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(b.Prefab, name, StringComparison.OrdinalIgnoreCase));
        }

        internal static string Names(IEnumerable<WorldBoss> bosses) {
            return string.Join(", ", bosses.Select(b => Localization.instance.Localize(b.NameToken)));
        }

        // The world boss this creature is, or null.
        internal static WorldBoss Of(Character character) {
            return character.TryGetComponent(out RagnarokWorldBoss _) ? Find(Utils.GetPrefabName(character.gameObject)) : null;
        }

        // ---------------------------------------------------------------------------------------
        // Prefabs (every machine)
        // ---------------------------------------------------------------------------------------

        internal static void Init() {
            CreatureManager.OnVanillaCreaturesAvailable += CreatePrefabs;
        }

        private static void CreatePrefabs() {
            CreatureManager.OnVanillaCreaturesAvailable -= CreatePrefabs;
            foreach (WorldBoss boss in All) {
                GameObject prefab = AesirLineage.EmbeddedResourceBundle?.LoadAsset<GameObject>(boss.Prefab);
                if (prefab == null) {
                    Logger.LogWarning($"The mod's asset bundle has no {boss.Prefab}; Ragnarok will not raise {boss.Key}.");
                    continue;
                }
                try {
                    boss.Build(prefab);
                } catch (Exception e) {
                    Logger.LogWarning($"Building the world boss {boss.Key} failed; it will lack some of its attacks or effects: {e}");
                }
                // Hunts the nearest player, as raiders do, rather than waiting to be found, and like vanilla's bosses
                // fights only players: any other faction would have it chasing seagulls and greydwarfs instead.
                prefab.GetComponent<MonsterAI>().m_enableHuntPlayer = true;
                prefab.GetComponent<Character>().m_faction = Character.Faction.Boss;
                prefab.AddComponent<RagnarokWorldBoss>();
                // The prefab's effects are Jotunn mocks of vanilla ones, resolved here.
                CreatureManager.Instance.AddCreature(new CustomCreature(prefab, true));
                boss.Registered = true;
            }
        }

        // ---------------------------------------------------------------------------------------
        // Raising (server)
        // ---------------------------------------------------------------------------------------

        // A random world boss, one not already in the world while there is a choice, in a remote place: inside the ring's
        // last circle with the ring on, or else in a random biome's part of the world.
        internal static bool TryRaise(out WorldBoss boss, out Vector3 position) {
            boss = All.Where(b => b.Registered).OrderBy(b => RagnarokTracker.WorldBosses.Count(t => t.Prefab == b.Prefab))
                .ThenBy(_ => UnityEngine.Random.value).FirstOrDefault();
            position = Vector3.zero;
            return boss != null && TryFindPlace(out position) && RagnarokPlacement.Create(boss.Prefab, position, 1) != null;
        }

        // Ragnarok cannot end without its boss, so where there is no place far enough from players and buildings it
        // settles for a nearer one.
        private static bool TryFindPlace(out Vector3 position) {
            List<Heightmap.Biome> biomes = RagnarokPlacement.Bands.Keys.Where(b => b != Heightmap.Biome.Ocean)
                .OrderBy(_ => UnityEngine.Random.value).ToList();
            RagnarokRing.Circle final = RagnarokRing.Final;
            for (float distance = ValConfig.RagnarokSpawnDistance.Value; distance >= LeastDistance; distance /= 2f) {
                if (RagnarokRing.Active) {
                    // Its whole area on the map inside the circle.
                    if (RagnarokPlacement.TryFindInCircle(final.Center, final.Radius - RagnarokMap.AreaRadius, distance, out position)) { return true; }
                    continue;
                }
                foreach (Heightmap.Biome biome in biomes) {
                    if (RagnarokPlacement.TryFindInBiome(biome, distance, out position)) { return true; }
                }
            }
            position = Vector3.zero;
            return false;
        }

        // The chosen world boss, or a random one, a short way from a point on dry land.
        internal static bool TryPlaceNear(Vector3 near, WorldBoss choice, out WorldBoss boss, out Vector3 position) {
            List<WorldBoss> ready = All.Where(b => b.Registered).ToList();
            boss = choice ?? (ready.Count > 0 ? ready[UnityEngine.Random.Range(0, ready.Count)] : null);
            position = Vector3.zero;
            if (boss == null || !boss.Registered) { return false; }
            foreach (Vector3 point in RagnarokPlacement.PointsNear(near, false, MinDistance, MaxDistance)) {
                if (RagnarokPlacement.Create(boss.Prefab, point, 1) == null) { continue; }
                position = point;
                return true;
            }
            return false;
        }
    }
}
