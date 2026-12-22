using EternalHall;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using AesirLineage.common;
using Random = UnityEngine.Random;

namespace AesirLineage.ragnarok {
    // Where heralds and world bosses appear: somewhere remote in the main world, away from players and what they have
    // built. Each is placed as a world object that comes to life when a player is near, because a dedicated server
    // cannot run a creature in an area nobody has loaded. The same goes for choosing the place: nothing is loaded there,
    // so it is judged from the world generator and the saved objects rather than from the ground itself.
    internal static class RagnarokPlacement {
        private const int NearAttempts = 30;
        private const int RemoteAttempts = 600;
        // A place among buildings costs a search of every object around it, so a crowded region is given up on sooner.
        private const int BuiltUpAttempts = 40;
        // Below this a point counts as sea deep enough for the serpent, and above the next as dry land.
        private const float DeepWater = 24f;
        internal const float DryLand = 31f;
        private const float ZoneSize = 64f;
        // Kept clear around the world's locations, so nothing appears inside a ruin or at a boss's altar.
        private const float LocationMargin = 20f;
        // The ground may rise or fall this much over SlopeReach metres before it counts as a cliff.
        private const float SlopeReach = 4f;
        private const float MaxRise = 3f;
        // Heightmap.IsLava's threshold is 0.6; lower, to stay off its edge.
        private const float MaxLava = 0.2f;

        // Part of the main world, from one distance from its centre to another, as fractions of its radius.
        internal readonly struct Band {
            private readonly float inner;
            private readonly float outer;

            internal Band(float inner, float outer) {
                this.inner = inner * WorldGenerator.worldSize;
                this.outer = outer * WorldGenerator.worldSize;
            }

            // Spread evenly over the band's area.
            internal Vector2 RandomPoint() {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float distance = Mathf.Sqrt(Random.Range(inner * inner, outer * outer));
                return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            }
        }

        // Roughly where each biome is found, harder ones further out.
        internal static readonly Dictionary<Heightmap.Biome, Band> Bands = new Dictionary<Heightmap.Biome, Band>() {
            { Heightmap.Biome.Meadows, new Band(0f, 0.25f) },
            { Heightmap.Biome.BlackForest, new Band(0.15f, 0.45f) },
            { Heightmap.Biome.Swamp, new Band(0.25f, 0.6f) },
            { Heightmap.Biome.Mountain, new Band(0.3f, 0.7f) },
            { Heightmap.Biome.Ocean, new Band(0.3f, 0.8f) },
            { Heightmap.Biome.Plains, new Band(0.45f, 0.8f) },
            { Heightmap.Biome.Mistlands, new Band(0.6f, 0.9f) },
            { Heightmap.Biome.AshLands, new Band(0.8f, 1f) },
            { Heightmap.Biome.DeepNorth, new Band(0.8f, 1f) },
        };

        // Eternal Hall's islands, their surrounding sea included, are not part of the main world: Ragnarok leaves
        // them be.
        internal static bool OnIsland(Vector3 position) {
            return IslandAPI.IsAvailable && IslandAPI.GetIslandAt(position) != null;
        }

        // Points a short way from `near`, for an admin placing one by hand.
        internal static IEnumerable<Vector3> PointsNear(Vector3 near, bool atSea, float minDistance, float maxDistance) {
            for (int attempt = 0; attempt < NearAttempts; attempt++) {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float distance = Random.Range(minDistance, maxDistance);
                Vector3 point = near + new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                if (!OnIsland(point) && TryStand(ref point, atSea)) { yield return point; }
            }
        }

        // A random place in the biome's band, at least `distance` from every player, building, herald and world boss and
        // from the middle of the world, where new players arrive.
        internal static bool TryFindInBiome(Heightmap.Biome biome, float distance, out Vector3 point) {
            Band band = Bands[biome];
            return TryFindRemote(band.RandomPoint, biome, distance, out point);
        }

        // The same within a circle, on dry land in any biome.
        internal static bool TryFindInCircle(Vector2 center, float radius, float distance, out Vector3 point) {
            return TryFindRemote(() => center + Random.insideUnitCircle * radius, null, distance, out point);
        }

        private static bool TryFindRemote(Func<Vector2> pick, Heightmap.Biome? biome, float distance, out Vector3 point) {
            WorldGenerator generator = WorldGenerator.instance;
            List<Vector3> keepAway = PlayerPositions();
            keepAway.AddRange(RagnarokTracker.Snapshot().Select(s => new Vector3(s.Area.x, 0f, s.Area.y)));
            keepAway.Add(Vector3.zero);
            bool atSea = biome == Heightmap.Biome.Ocean;
            int builtUp = 0;
            for (int attempt = 0; attempt < RemoteAttempts && builtUp < BuiltUpAttempts; attempt++) {
                Vector2 at = pick();
                point = new Vector3(at.x, 0f, at.y);
                Vector3 candidate = point;
                if (biome.HasValue && generator.GetBiome(point) != biome.Value) { continue; }
                if (keepAway.Any(p => Utils.DistanceXZ(p, candidate) < distance) || OnIsland(point)) { continue; }
                if (!TryStand(ref point, atSea) || (!atSea && !IsLevel(point)) || InLocation(point)) { continue; }
                if (BuildingWithin(point, distance)) {
                    builtUp++;
                    continue;
                }
                return true;
            }
            point = Vector3.zero;
            return false;
        }

        private static List<Vector3> PlayerPositions() {
            List<Vector3> positions = new List<Vector3>();
            foreach (ZNetPeer peer in ZNet.instance.GetPeers()) {
                if (peer.IsReady()) { positions.Add(peer.GetRefPos()); }
            }
            if (Player.m_localPlayer != null) { positions.Add(Player.m_localPlayer.transform.position); }
            return positions;
        }

        // Sets the point's height: on dry land a little above the ground, or at sea just under the surface in water deep
        // enough for a serpent. False when it is neither.
        private static bool TryStand(ref Vector3 point, bool atSea) {
            float height = WorldGenerator.instance.GetHeight(point.x, point.z);
            if (atSea ? height > DeepWater : height < DryLand) { return false; }
            point.y = atSea ? ZoneSystem.instance.m_waterLevel - 1f : height + 1f;
            return true;
        }

        internal static bool IsDeepWater(Vector3 point) => WorldGenerator.instance.GetHeight(point.x, point.z) < DeepWater;

        // Neither a cliff nor lava.
        private static bool IsLevel(Vector3 point) {
            WorldGenerator generator = WorldGenerator.instance;
            float height = generator.GetHeight(point.x, point.z, out Color mask);
            // The mask's alpha is lava only in the Ashlands.
            if (mask.a > MaxLava && generator.GetBiome(point) == Heightmap.Biome.AshLands) { return false; }
            foreach (Vector2 side in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right }) {
                if (Mathf.Abs(generator.GetHeight(point.x + side.x * SlopeReach, point.z + side.y * SlopeReach) - height) > MaxRise) { return false; }
            }
            return true;
        }

        private static bool InLocation(Vector3 point) {
            Vector2s zone = ZoneSystem.GetZone(point);
            for (int y = zone.y - 1; y <= zone.y + 1; y++) {
                for (int x = zone.x - 1; x <= zone.x + 1; x++) {
                    if (ZoneSystem.instance.m_locationInstances.TryGetValue(new Vector2s(x, y), out ZoneSystem.LocationInstance location)
                        && Utils.DistanceXZ(location.m_position, point) < location.m_location.m_exteriorRadius + LocationMargin) { return true; }
                }
            }
            return false;
        }

        // Anything a player built, which the game marks with who built it: the world's own ruins have no creator.
        private static bool BuildingWithin(Vector3 point, float distance) {
            Vector2s middle = ZoneSystem.GetZone(point);
            int reach = Mathf.CeilToInt(distance / ZoneSize);
            List<ZDO> objects = new List<ZDO>();
            HashSet<ZoneSystem.SectorIndex> visited = new HashSet<ZoneSystem.SectorIndex>();
            for (int y = middle.y - reach; y <= middle.y + reach; y++) {
                for (int x = middle.x - reach; x <= middle.x + reach; x++) {
                    objects.Clear();
                    ZDOMan.instance.FindObjects(new Vector2s(x, y), objects, visited);
                    foreach (ZDO zdo in objects) {
                        if (zdo.GetLong(ZDOVars.s_creator, 0L) != 0L && Utils.DistanceXZ(zdo.GetPosition(), point) < distance) { return true; }
                    }
                }
            }
            return false;
        }

        // An unowned creature of this prefab at this point, tracked from now on: the first player to come near takes it,
        // as vanilla does for any unowned creature.
        internal static ZDO Create(string prefabName, Vector3 point, int level) {
            GameObject prefab = ZNetScene.instance?.GetPrefab(prefabName);
            ZNetView view = prefab != null ? prefab.GetComponent<ZNetView>() : null;
            Character character = prefab != null ? prefab.GetComponent<Character>() : null;
            if (view == null || character == null) { return null; }

            int hash = prefabName.GetStableHashCode();
            ZDO zdo = ZDOMan.instance.CreateNewZDO(point, hash);
            zdo.Persistent = view.m_persistent;
            zdo.Type = view.m_type;
            zdo.Distant = view.m_distant;
            zdo.SetPrefab(hash);
            zdo.SetRotation(Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            zdo.Set(ZDOVars.s_level, level);
            // Written here as well as by the creature's owner when it wakes, so a player who sees it before anyone owns
            // it reads its real health.
            zdo.Set(ZDOVars.s_maxHealth, character.GetMaxHealthBase() * level);
            zdo.SetOwner(0L);
            RagnarokTracker.Add(zdo, prefabName);
            Logger.LogInfo($"Ragnarok: {prefabName} appeared at {point.x:0}, {point.y:0}, {point.z:0}, {Utils.LengthXZ(point):0}m from the world's centre.");
            return zdo;
        }
    }
}
