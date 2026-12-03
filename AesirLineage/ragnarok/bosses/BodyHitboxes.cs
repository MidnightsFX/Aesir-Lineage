using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // A creature collides by one upright capsule, which on a long body (a serpent, a wolf from snout to tail) covers only
    // its middle and leaves the head, hindquarters and tail out of reach of every blow. This puts a capsule round each
    // part of the skin that a bone moves, fitted to the mesh: on the hitbox layer, which every attack, projectile and
    // area effect looks for and characters and terrain pass through, and the game finds the creature among a struck
    // collider's parents. Each has a kinematic body of its own, so the animation carries it without the creature's own
    // body taking it as part of its shape.
    internal class BodyHitboxes : MonoBehaviour {
        // Parts that move fewer vertices than this (a claw tip, a toe) are left to their neighbours.
        public int m_minVertices = 40;
        // The share of a part's vertices its capsule's radius takes in: spikes and fur stand out past it.
        public float m_fit = 0.75f;

        private struct Part {
            internal string Bone;
            internal Vector3 Center;
            internal Quaternion Turn;
            internal float Radius;
            internal float Height;
        }

        // Fitted once per creature, in each bone's own space, from the first of it to wake (in its rest pose).
        private static readonly Dictionary<string, List<Part>> fitted = new Dictionary<string, List<Part>>();

        private void Awake() {
            string key = Utils.GetPrefabName(gameObject);
            if (!fitted.TryGetValue(key, out List<Part> parts)) {
                parts = Fit();
                fitted[key] = parts;
            }
            int layer = LayerMask.NameToLayer("hitbox");
            Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) { bones[t.name] = t; }
            foreach (Part part in parts) {
                if (!bones.TryGetValue(part.Bone, out Transform bone)) { continue; }
                GameObject box = new GameObject("Hitbox") { layer = layer };
                box.transform.SetParent(bone, false);
                box.transform.localPosition = part.Center;
                box.transform.localRotation = part.Turn;
                Rigidbody body = box.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                CapsuleCollider capsule = box.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.radius = part.Radius;
                capsule.height = part.Height;
            }
        }

        private List<Part> Fit() {
            List<Part> parts = new List<Part>();
            SkinnedMeshRenderer skin = GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(r => r.sharedMesh != null ? r.sharedMesh.vertexCount : 0).FirstOrDefault();
            Mesh mesh = skin != null ? skin.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) {
                Logger.LogWarning($"{name} has no readable skin to fit hitboxes to.");
                return parts;
            }
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] bindposes = mesh.bindposes;
            Transform[] bones = skin.bones;
            // Each vertex goes with the bone that moves it most, placed as that bone places it.
            List<Vector3>[] byBone = bones.Select(_ => new List<Vector3>()).ToArray();
            for (int v = 0; v < vertices.Length && v < weights.Length; v++) {
                int b = weights[v].boneIndex0;
                if (b < 0 || b >= bones.Length || bones[b] == null) { continue; }
                byBone[b].Add((bones[b].localToWorldMatrix * bindposes[b]).MultiplyPoint3x4(vertices[v]));
            }
            HashSet<Transform> skeleton = new HashSet<Transform>(bones);
            for (int b = 0; b < bones.Length; b++) {
                List<Vector3> points = byBone[b];
                if (points.Count < m_minVertices) { continue; }
                Transform bone = bones[b];
                Vector3 centroid = points.Aggregate(Vector3.zero, (sum, p) => sum + p) / points.Count;
                // Along the bone to its child; a bone at the end of a chain (a jaw, a tail tip), or whose child starts
                // where it does, points into its part.
                Transform child = bone.Cast<Transform>().Where(skeleton.Contains).FirstOrDefault(c => (c.position - bone.position).sqrMagnitude > 1e-6f);
                Vector3 axis = child != null ? child.position - bone.position : centroid - bone.position;
                if (axis.sqrMagnitude < 1e-8f) { axis = bone.up; }
                axis.Normalize();
                float[] along = points.Select(p => Vector3.Dot(p - centroid, axis)).OrderBy(t => t).ToArray();
                float[] apart = points.Select(p => Vector3.ProjectOnPlane(p - centroid, axis).magnitude).OrderBy(d => d).ToArray();
                float from = along[(int)(along.Length * 0.05f)];
                float to = along[(int)(along.Length * 0.95f)];
                float radius = apart[Mathf.Min(apart.Length - 1, (int)(apart.Length * m_fit))];
                float scale = Mathf.Max(bone.lossyScale.x, 1e-4f);
                parts.Add(new Part() {
                    Bone = bone.name,
                    Center = bone.InverseTransformPoint(centroid + axis * ((from + to) * 0.5f)),
                    Turn = Quaternion.Inverse(bone.rotation) * Quaternion.FromToRotation(Vector3.up, axis),
                    Radius = radius / scale,
                    Height = Mathf.Max(to - from + radius, radius * 2f) / scale,
                });
            }
            return parts;
        }
    }
}
