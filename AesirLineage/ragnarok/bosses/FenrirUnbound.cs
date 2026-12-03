using System.Linq;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // Fenrir's last bonds. Brought low he strains at them until they break (his break attack, which fires FetterBreak),
    // and from then on he is unbound for good: faster and harder-hitting (m_effect), his eyes burning (m_eyes). The
    // break is kept on the creature, so a new owner, or the area loading again, keeps him unbound and never has him
    // break them twice. Each client turns his eyes and tells its player when it sees the break happen.
    //
    // His attacks' wait times count from when the game started, so a break kept to once by a long wait would be held
    // back for that long into every session; the owner takes the attack away from him instead once it is done.
    internal class FenrirUnbound : MonoBehaviour {
        public string m_breakAttack = "";
        public string m_effect = "";
        public Color m_eyes = Color.white;
        public float m_eyeIntensity = 1.5f;
        // The body's glow (its eyes, through its glow mask) once unbound.
        public Color m_eyeGlow = Color.white;
        public string m_message = "";
        public float m_messageRange = 60f;

        private const string Key = "al_fenrir_unbound";

        private ZNetView nview;
        private Humanoid character;
        private bool? seen;
        private float nextCheck;

        private void Awake() {
            nview = GetComponent<ZNetView>();
            character = GetComponent<Humanoid>();
        }

        private void Update() {
            if (Time.time < nextCheck || nview == null || !nview.IsValid()) { return; }
            nextCheck = Time.time + 0.25f;
            bool broken = nview.GetZDO().GetBool(Key);
            if (broken && seen != true) { ShowBroken(announce: seen == false); }
            seen = broken;
            if (broken && nview.IsOwner() && !character.IsDead()) { StayUnbound(); }
        }

        // On the owner, where the attack's projectile runs.
        internal void Break() {
            if (!nview.IsValid() || !nview.IsOwner()) { return; }
            nview.GetZDO().Set(Key, true);
            StayUnbound();
        }

        private void StayUnbound() {
            int effect = m_effect.GetStableHashCode();
            if (!character.GetSEMan().HaveStatusEffect(effect)) { character.GetSEMan().AddStatusEffect(effect); }
            if (character.InAttack()) { return; }
            ItemDrop.ItemData attack = character.GetInventory().GetAllItems().FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == m_breakAttack);
            if (attack == null) { return; }
            if (character.GetCurrentWeapon() == attack) { character.UnequipItem(attack, triggerEquipEffects: false); }
            character.GetInventory().RemoveItem(attack);
        }

        private void ShowBroken(bool announce) {
            foreach (Light light in GetComponentsInChildren<Light>(true)) {
                light.color = m_eyes;
                light.intensity *= m_eyeIntensity;
            }
            // Every Fenrir shares the body's material, so the colour goes on this one's renderers alone.
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                skin.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", m_eyeGlow);
                skin.SetPropertyBlock(block);
            }
            Player player = Player.m_localPlayer;
            if (announce && player != null && MessageHud.instance != null && m_message != ""
                && Vector3.Distance(player.transform.position, transform.position) < m_messageRange) {
                MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, Localization.instance.Localize(m_message));
            }
        }
    }

    // The break of Fenrir's bonds, fired by his break attack as its projectile where the strain gives way: he is
    // unbound, and the burst of it throws back everyone round him.
    public class FetterBreak : MonoBehaviour, IProjectile {
        public GameObject m_aoe;

        public void Setup(Character owner, Vector3 velocity, float hitNoise, HitData hitData, ItemDrop.ItemData item, ItemDrop.ItemData ammo) {
            try {
                if (owner == null || owner.m_nview == null || !owner.m_nview.IsOwner()) { return; }
                if (owner.TryGetComponent(out FenrirUnbound fetters)) { fetters.Break(); }
                if (m_aoe != null && Instantiate(m_aoe, owner.transform.position, owner.transform.rotation).GetComponent<Aoe>() is Aoe aoe) {
                    aoe.Setup(owner, Vector3.zero, hitNoise, hitData, item, ammo);
                }
            } finally {
                Destroy(gameObject);
            }
        }

        public string GetTooltipString(int itemQuality) => "";
    }
}
