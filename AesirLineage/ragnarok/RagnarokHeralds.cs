using Jotunn.Entities;
using Jotunn.Managers;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using AesirLineage.common;

namespace AesirLineage.ragnarok {
    // Heralds of Ragnarok: one miniboss per biome, each a larger, tougher copy of a vanilla creature with
    // its own name and a boss health bar. In the last part of a cycle the server raises them one by one in remote
    // parts of the main world (RagnarokPlacement), up to MaxHeralds alive. Killing one gives star points to the
    // deity the RagnarokHeralds setting names for it (Deeds).
    //
    // The prefabs are fixed in code rather than read from config, because every machine has to register
    // the same prefabs at startup, before any server config arrives. What a herald is worth (stars and
    // health) is read from the synced config when it appears.
    internal static class RagnarokHeralds {
        internal class Herald {
            internal Heightmap.Biome Biome;
            internal string BasePrefab;
            internal float Scale;
            internal string Prefab => $"AL_Herald_{Biome}";
            internal string NameToken => $"$al_herald_{Biome.ToString().ToLowerInvariant()}";
            // The trophy of the creature it is drawn from, for the map. Null when it has none.
            internal Sprite Icon;
        }

        internal static readonly List<Herald> All = new List<Herald>() {
            new Herald() { Biome = Heightmap.Biome.Meadows, BasePrefab = "Greydwarf_Elite", Scale = 1.4f },
            new Herald() { Biome = Heightmap.Biome.BlackForest, BasePrefab = "Troll", Scale = 1.3f },
            new Herald() { Biome = Heightmap.Biome.Swamp, BasePrefab = "Draugr_Elite", Scale = 1.4f },
            new Herald() { Biome = Heightmap.Biome.Mountain, BasePrefab = "Fenring", Scale = 1.4f },
            new Herald() { Biome = Heightmap.Biome.Plains, BasePrefab = "GoblinBrute", Scale = 1.3f },
            new Herald() { Biome = Heightmap.Biome.Mistlands, BasePrefab = "SeekerBrute", Scale = 1.3f },
            new Herald() { Biome = Heightmap.Biome.AshLands, BasePrefab = "Morgen", Scale = 1.25f },
            new Herald() { Biome = Heightmap.Biome.DeepNorth, BasePrefab = "StoneGolem", Scale = 1.2f },
            new Herald() { Biome = Heightmap.Biome.Ocean, BasePrefab = "Serpent", Scale = 1.3f },
        };

        // How far from an admin the one they place appears.
        private const float MinDistance = 70f;
        private const float MaxDistance = 160f;

        private static float nextSpawnTime;

        internal static Herald ForBiome(Heightmap.Biome biome) {
            return All.FirstOrDefault(h => h.Biome == biome);
        }

        internal static Herald Find(string name) {
            return All.FirstOrDefault(h => string.Equals(h.Biome.ToString(), name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(h.Prefab, name, StringComparison.OrdinalIgnoreCase));
        }

        internal static void ResetTimer() {
            nextSpawnTime = 0f;
        }

        // ---------------------------------------------------------------------------------------
        // Prefabs (every machine)
        // ---------------------------------------------------------------------------------------

        internal static void Init() {
            CreatureManager.OnVanillaCreaturesAvailable += CreatePrefabs;
        }

        private static void CreatePrefabs() {
            CreatureManager.OnVanillaCreaturesAvailable -= CreatePrefabs;
            foreach (Herald herald in All) {
                GameObject prefab = RagnarokCreatures.CloneAsBoss(herald.Prefab, herald.BasePrefab, herald.NameToken, herald.Scale);
                if (prefab == null) { continue; }
                prefab.AddComponent<RagnarokHerald>();
                herald.Icon = TrophyIcon(prefab);
                CreatureManager.Instance.AddCreature(new CustomCreature(prefab, false));
            }
        }

        private static Sprite TrophyIcon(GameObject prefab) {
            CharacterDrop drops = prefab.GetComponent<CharacterDrop>();
            if (drops == null) { return null; }
            ItemDrop trophy = drops.m_drops.Select(d => d.m_prefab != null ? d.m_prefab.GetComponent<ItemDrop>() : null)
                .FirstOrDefault(item => item != null && item.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trophy);
            return trophy != null ? trophy.m_itemData.GetIcon() : null;
        }

        // ---------------------------------------------------------------------------------------
        // Spawning (server)
        // ---------------------------------------------------------------------------------------

        // Called every server tick while a cycle runs.
        internal static void Tick() {
            if (!Ragnarok.InHeraldPhase || Time.realtimeSinceStartup < nextSpawnTime) { return; }
            nextSpawnTime = Time.realtimeSinceStartup + ValConfig.HeraldSpawnMinutes.Value * 60f;
            if (RagnarokTracker.Heralds.Count() >= ValConfig.MaxHeralds.Value) { return; }

            // The biomes with the fewest heralds first, so they spread over the world.
            foreach (Herald herald in All.OrderBy(h => RagnarokTracker.Heralds.Count(t => t.Prefab == h.Prefab)).ThenBy(_ => UnityEngine.Random.value)) {
                if (!RagnarokPlacement.TryFindInBiome(herald.Biome, ValConfig.RagnarokSpawnDistance.Value, out Vector3 point)) { continue; }
                if (RagnarokPlacement.Create(herald.Prefab, point, ValConfig.HeraldStars.Value + 1) == null) { continue; }
                RagnarokNetwork.BroadcastHerald(herald.Biome);
                return;
            }
            Logger.LogInfo("Ragnarok: no place for a herald is far enough from players and their buildings.");
        }

        // Places a herald a short way from a point. A null choice takes the herald of the biome it lands in. Serpents
        // are only placed for a player at sea.
        internal static bool TryPlaceNear(Vector3 near, Herald choice, out Herald herald, out Vector3 position) {
            herald = null;
            position = Vector3.zero;
            bool atSea = choice != null ? choice.Biome == Heightmap.Biome.Ocean : RagnarokPlacement.IsDeepWater(near);
            foreach (Vector3 point in RagnarokPlacement.PointsNear(near, atSea, MinDistance, MaxDistance)) {
                Herald candidate = choice ?? ForBiome(atSea ? Heightmap.Biome.Ocean : WorldGenerator.instance.GetBiome(point));
                if (candidate == null || RagnarokPlacement.Create(candidate.Prefab, point, ValConfig.HeraldStars.Value + 1) == null) { continue; }
                herald = candidate;
                position = point;
                return true;
            }
            return false;
        }
    }
}
