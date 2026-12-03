using System.Linq;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // A serpent's clips lay its whole length along flat ground at the height of its middle, so on a slope or over a rise
    // half of a body many metres long floats in the air or sinks into the hill. After the animator has posed it each
    // frame, this lifts the spine where the ground under it is higher than where the creature's middle stands and
    // lowers it where it is lower, bending each bone towards where the next one should be, so the body keeps its length
    // and its clip's rises (a strike, a coil) stay on top. Over water a part lies level with its middle, or on the
    // bottom where that is higher, so a serpent lying along a shore or swimming keeps to the water.
    internal class SerpentGround : MonoBehaviour {
        // From the bone nearest the chain's start (the head, for the forge's serpent) to its tip.
        public string[] m_spine = new string[0];
        // Bones hung from the chain that keep the turn their clip gives them rather than bending with it (the head on
        // the first spine bone).
        public string[] m_keepTurn = new string[0];
        public float m_maxRise = 4f;
        public float m_maxDrop = 4f;
        // How quickly the body settles onto ground it moves over, per second.
        public float m_settle = 10f;

        private static int groundMask;

        private Transform[] spine;
        private Transform[] kept;
        private Renderer[] skins;
        private float[] lift;
        private Vector3[] posed;
        private Quaternion[] keptTurns;

        private void Awake() {
            if (groundMask == 0) { groundMask = LayerMask.GetMask("terrain"); }
            Transform[] all = GetComponentsInChildren<Transform>(true);
            spine = m_spine.Select(n => all.FirstOrDefault(t => t.name == n)).Where(t => t != null).ToArray();
            kept = m_keepTurn.Select(n => all.FirstOrDefault(t => t.name == n)).Where(t => t != null).ToArray();
            skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            lift = new float[spine.Length];
            posed = new Vector3[spine.Length];
            keptTurns = new Quaternion[kept.Length];
        }

        private void LateUpdate() {
            // Out of sight the animator stops posing the bones, and bending them again each frame would wind them up.
            if (spine.Length < 2 || !skins.Any(s => s.isVisible)) { return; }
            float under = transform.position.y;
            float settle = 1f - Mathf.Exp(-m_settle * Time.deltaTime);
            for (int i = 0; i < spine.Length; i++) {
                posed[i] = spine[i].position;
                float target = Mathf.Clamp(Floor(posed[i], under) - under, -m_maxDrop, m_maxRise);
                lift[i] = Mathf.Lerp(lift[i], target, settle);
            }
            for (int k = 0; k < kept.Length; k++) { keptTurns[k] = kept[k].rotation; }
            spine[0].position = posed[0] + Vector3.up * lift[0];
            for (int i = 0; i < spine.Length - 1; i++) {
                Vector3 now = spine[i + 1].position - spine[i].position;
                Vector3 wanted = posed[i + 1] + Vector3.up * lift[i + 1] - spine[i].position;
                spine[i].rotation = Quaternion.FromToRotation(now, wanted) * spine[i].rotation;
            }
            for (int k = 0; k < kept.Length; k++) { kept[k].rotation = keptTurns[k]; }
        }

        // Where nothing is found within reach (a cliff's foot, deep water) the part lies level with its middle.
        private float Floor(Vector3 at, float under) {
            if (!Physics.Raycast(at + Vector3.up * (m_maxRise + 1f), Vector3.down, out RaycastHit hit, m_maxRise + m_maxDrop + 2f, groundMask)) { return under; }
            bool underwater = ZoneSystem.instance != null && hit.point.y < ZoneSystem.instance.m_waterLevel;
            return underwater ? Mathf.Max(hit.point.y, under) : hit.point.y;
        }
    }
}
