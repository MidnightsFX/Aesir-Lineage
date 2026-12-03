using System.Linq;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // Gleipnir's lash: a ribbon of light from Fenrir's collar to the fetter's end as it flies, rippling along its
    // length. The flying end is a projectile every client sees, but only the thrower's client knows who threw it, so
    // each client ties it to the nearest Fenrir.
    internal class GleipnirTether : MonoBehaviour {
        public string m_thrower = "";
        public string m_bone = "";
        public float m_width = 0.2f;
        public float m_ripple = 0.25f;
        public Color m_color = Color.white;

        private const int Points = 16;
        private LineRenderer line;
        private Transform from;

        private void Start() {
            Character thrower = Character.GetAllCharacters()
                .Where(c => Utils.GetPrefabName(c.gameObject) == m_thrower && Vector3.Distance(c.transform.position, transform.position) < 50f)
                .OrderBy(c => Vector3.Distance(c.transform.position, transform.position)).FirstOrDefault();
            from = thrower == null ? null : thrower.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == m_bone) ?? thrower.transform;
            Material material = GetComponentsInChildren<ParticleSystemRenderer>(true).Select(r => r.sharedMaterial).FirstOrDefault(m => m != null);
            if (from == null || material == null) { return; }
            // A renderer of its own: the projectile's object already has one.
            GameObject ribbon = new GameObject("gleipnir_ribbon");
            ribbon.transform.SetParent(transform, false);
            line = ribbon.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = Points;
            line.useWorldSpace = true;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, m_width * 0.6f), new Keyframe(0.5f, m_width), new Keyframe(1f, m_width * 1.4f));
            line.startColor = m_color;
            line.endColor = m_color;
            LateUpdate();
        }

        private void LateUpdate() {
            if (line == null) { return; }
            if (from == null) {
                line.enabled = false;
                return;
            }
            Vector3 start = from.position;
            Vector3 end = transform.position;
            Vector3 across = Vector3.Cross(end - start, Vector3.up).normalized;
            for (int i = 0; i < Points; i++) {
                float t = i / (Points - 1f);
                // Still at both ends, rippling most in between.
                float wave = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * 3f * Mathf.PI * 2f - Time.time * 18f) * m_ripple;
                line.SetPosition(i, Vector3.Lerp(start, end, t) + across * wave);
            }
        }
    }
}
