using HarmonyLib;
using UnityEngine;

namespace AesirLineage.ragnarok {
    // The risen world boss's area on the map and the minimap, marked as vanilla marks a raid: a red circle, with the
    // boss's icon and name pulsing at its centre. The server moves the circle to the boss when it strays out of it.
    public class RagnarokBossMap : MonoBehaviour {
        internal const float AreaRadius = 100f;
        private const float UpdateInterval = 1f;

        private Minimap minimap;
        private Minimap.PinData area;
        private Minimap.PinData icon;
        private RagnarokWorldBosses.WorldBoss shown;
        private float nextUpdate;

        [HarmonyPatch(typeof(Minimap), nameof(Minimap.Start))]
        private static class Minimap_Start_Patch {
            private static void Postfix(Minimap __instance) {
                __instance.gameObject.AddComponent<RagnarokBossMap>();
            }
        }

        private void Start() {
            minimap = GetComponent<Minimap>();
        }

        private void Update() {
            if (minimap == null || Time.time < nextUpdate) { return; }
            nextUpdate = Time.time + UpdateInterval;
            RagnarokSnapshot snapshot = Ragnarok.Current;
            RagnarokWorldBosses.WorldBoss boss = Ragnarok.InRagnarok ? RagnarokWorldBosses.Find(snapshot.WorldBossPrefab) : null;
            // Loading the player's map data clears every pin, these with them.
            if (boss != shown || (area != null && !minimap.m_pins.Contains(area))) { Clear(); }
            if (boss == null) { return; }

            Vector3 center = new Vector3(snapshot.WorldBossArea.x, 0f, snapshot.WorldBossArea.y);
            if (area == null) {
                shown = boss;
                area = minimap.AddPin(center, Minimap.PinType.EventArea, "", save: false, isChecked: false);
                area.m_worldSize = AreaRadius * 2f;
                icon = minimap.AddPin(center, Minimap.PinType.Boss, Localization.instance.Localize(boss.NameToken), save: false, isChecked: false);
                icon.m_animate = true;
                icon.m_doubleSize = true;
            }
            area.m_pos = center;
            icon.m_pos = center;
        }

        private void Clear() {
            if (area != null) { minimap.RemovePin(area); }
            if (icon != null) { minimap.RemovePin(icon); }
            area = null;
            icon = null;
            shown = null;
        }
    }
}
