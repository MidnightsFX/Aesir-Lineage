using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // Unity plays a blend tree's clips at the average of their lengths, weighted as they are blended, so between Idle
    // (12 s long) and Walk (1.3 s) the walk's feet barely move while the body does, and they skate. This sets the
    // movement state's speed (its gait_speed parameter, from BossPrefabs) so that whatever the blend, the feet go back
    // over the ground as fast as the body goes forward. Each client works it out from the forward_speed it already
    // has, so nothing more is sent.
    internal class GaitSpeed : MonoBehaviour {
        // The gait clips' names in the controller and their ground speeds at the creature's scale; any other clip
        // (its idle) stands still.
        public string[] m_clips = new string[0];
        public float[] m_speeds = new float[0];

        private static readonly int ForwardSpeed = Animator.StringToHash("forward_speed");
        private static readonly int Gait = Animator.StringToHash("gait_speed");
        private readonly List<AnimatorClipInfo> playing = new List<AnimatorClipInfo>();
        private Animator animator;

        private void Awake() {
            animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.parameters.Any(p => p.nameHash == Gait) == false) { animator = null; }
        }

        private void Update() {
            if (animator == null || animator.isActiveAndEnabled == false) { return; }
            animator.GetCurrentAnimatorClipInfo(0, playing);
            float length = 0f;
            float stride = 0f;
            foreach (AnimatorClipInfo info in playing) {
                length += info.weight * info.clip.length;
                stride += info.weight * info.clip.length * GroundSpeed(info.clip.name);
            }
            float speed = animator.GetFloat(ForwardSpeed);
            float natural = length > 0f ? stride / length : 0f;
            animator.SetFloat(Gait, natural > 0.05f && speed > 0.05f ? Mathf.Clamp(speed / natural, 0.25f, 3f) : 1f);
        }

        private float GroundSpeed(string clip) {
            int i = System.Array.IndexOf(m_clips, clip);
            return i >= 0 && i < m_speeds.Length ? m_speeds[i] : 0f;
        }
    }
}
