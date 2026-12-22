using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

namespace AesirLineage.ragnarok {
    // The areas of the living heralds and world bosses on the map and the minimap, marked as vanilla marks a raid: a red
    // circle with an icon at its centre, a herald's the trophy of the creature it is drawn from, a world boss's the boss
    // icon, pulsing. The server moves a circle to its creature when it strays out of it.
    public class RagnarokMap : MonoBehaviour {
        internal const float AreaRadius = 100f;
        private const float UpdateInterval = 1f;

        private readonly List<Minimap.PinData> pins = new List<Minimap.PinData>();
        private Minimap minimap;
        private RagnarokSpawn[] shown = RagnarokSnapshot.None.Spawns;
        private float nextUpdate;

        [HarmonyPatch(typeof(Minimap), nameof(Minimap.Start))]
        private static class Minimap_Start_Patch {
            private static void Postfix(Minimap __instance) {
                __instance.gameObject.AddComponent<RagnarokMap>();
            }
        }

        private void Start() {
            minimap = GetComponent<Minimap>();
        }

        private void Update() {
            if (minimap == null || Time.time < nextUpdate) { return; }
            nextUpdate = Time.time + UpdateInterval;
            RagnarokSnapshot snapshot = Ragnarok.Current;
            RagnarokSpawn[] spawns = snapshot.Active ? snapshot.Spawns : RagnarokSnapshot.None.Spawns;
            // Loading the player's map data clears every pin, these with them.
            if (ReferenceEquals(spawns, shown) && pins.TrueForAll(minimap.m_pins.Contains)) { return; }
            foreach (Minimap.PinData pin in pins) { minimap.RemovePin(pin); }
            pins.Clear();
            foreach (RagnarokSpawn spawn in spawns) { Mark(spawn); }
            shown = spawns;
        }

        private void Mark(RagnarokSpawn spawn) {
            Vector3 center = new Vector3(spawn.Area.x, 0f, spawn.Area.y);
            Minimap.PinData area = minimap.AddPin(center, Minimap.PinType.EventArea, "", save: false, isChecked: false);
            area.m_worldSize = AreaRadius * 2f;
            pins.Add(area);

            RagnarokHeralds.Herald herald = RagnarokHeralds.Find(spawn.Prefab);
            string name = Localization.instance.Localize(herald?.NameToken ?? RagnarokWorldBosses.Find(spawn.Prefab)?.NameToken ?? spawn.Prefab);
            Sprite trophy = herald?.Icon;
            Minimap.PinData icon = minimap.AddPin(center, trophy != null ? Minimap.PinType.None : Minimap.PinType.Boss, name, save: false, isChecked: false);
            if (trophy != null) { icon.m_icon = trophy; }
            icon.m_doubleSize = true;
            icon.m_animate = herald == null;
            pins.Add(icon);
        }
    }
}
