using HarmonyLib;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // Sæhrímnir is butchered every night in Valhalla and whole again by morning. The first time it falls it lies still
    // for a while and gets up again, half healed (its Reborn clip: the fall, the stillness and the rise in one), and
    // nothing can hurt it until it stands. Only the second fall kills it, so the soul, the deeds and the drops come
    // then. Whether it has risen is kept on its ZDO, so neither a reload nor another machine taking it over lets it
    // rise twice.
    internal class SaehrimnirReborn : MonoBehaviour {
        public string m_trigger = "saehrimnir_reborn";
        // The Reborn clip's length, and how far into it the boar starts to get up (animate_saehrimnir.py's report).
        public float m_seconds = 5.6f;
        public float m_risesAt = 3.7f;
        public float m_health = 0.5f;
        public EffectList m_fallEffects = new EffectList();
        public EffectList m_riseEffects = new EffectList();
        // Players this near hear that it fell and that it rose.
        public float m_announceRange = 60f;

        private const string RisenKey = "al_saehrimnir_risen";
        private Character character;
        private ZNetView nview;
        private float fellAt = -1f;
        private bool healed;
        private bool seenRisen;

        private void Awake() {
            character = GetComponent<Character>();
            nview = GetComponent<ZNetView>();
            seenRisen = nview != null && nview.IsValid() && nview.GetZDO().GetBool(RisenKey);
        }

        // Until it stands again, on the machine that owns it.
        private bool Helpless => fellAt >= 0f && Time.time < fellAt + m_seconds;

        // On the owner, in place of its first death: true when it falls to rise again instead.
        private bool TryFall() {
            if (nview == null || !nview.IsValid() || !nview.IsOwner() || nview.GetZDO().GetBool(RisenKey)) { return false; }
            nview.GetZDO().Set(RisenKey, true);
            character.SetHealth(1f);
            fellAt = Time.time;
            healed = false;
            character.m_zanim.SetTrigger(m_trigger);
            m_fallEffects.Create(transform.position, transform.rotation, transform);
            return true;
        }

        private void Update() {
            if (nview == null || !nview.IsValid()) { return; }
            // Every machine tells its own player, when the owner marks the fall on the ZDO.
            if (!seenRisen && nview.GetZDO().GetBool(RisenKey)) {
                seenRisen = true;
                Announce("$al_saehrimnir_falls");
            }
            if (!nview.IsOwner() || fellAt < 0f) { return; }
            if (Helpless) { character.GetBaseAI()?.StopMoving(); }
            if (!healed && Time.time >= fellAt + m_risesAt) {
                healed = true;
                character.SetHealth(character.GetMaxHealth() * m_health);
                m_riseEffects.Create(transform.position, transform.rotation, transform);
                nview.InvokeRPC(ZNetView.Everybody, RiseRpc);
            }
        }

        private const string RiseRpc = "AL_SaehrimnirRises";

        private void Start() {
            if (nview != null) { nview.Register(RiseRpc, _ => Announce("$al_saehrimnir_rises")); }
        }

        private void Announce(string message) {
            Player player = Player.m_localPlayer;
            if (player == null || Vector3.Distance(player.transform.position, transform.position) > m_announceRange) { return; }
            player.Message(MessageHud.MessageType.Center, Localization.instance.Localize(message));
        }

        [HarmonyPatch(typeof(Character), nameof(Character.CheckDeath))]
        private static class Character_CheckDeath_Patch {
            // Before the game marks it dead, so nothing that waits on a death (its soul, the deeds, its drops) hears of
            // the first fall.
            private static bool Prefix(Character __instance) {
                if (__instance.IsDead() || __instance.GetHealth() > 0f) { return true; }
                SaehrimnirReborn reborn = __instance.GetComponent<SaehrimnirReborn>();
                return reborn == null || !reborn.TryFall();
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.RPC_Damage))]
        private static class Character_RPC_Damage_Patch {
            private static bool Prefix(Character __instance) {
                SaehrimnirReborn reborn = __instance.GetComponent<SaehrimnirReborn>();
                return reborn == null || !reborn.Helpless;
            }
        }
    }
}
