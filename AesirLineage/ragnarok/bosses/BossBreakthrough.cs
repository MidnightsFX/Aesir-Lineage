using System.Linq;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // A boss too big to find its way round the trees between it and its prey would stand behind one for good. When it
    // has made no headway for a few seconds with its target near, it turns and uses m_attack straight at it, whose chop
    // damage fells the trees in its way.
    internal class BossBreakthrough : MonoBehaviour {
        public string m_attack = "";
        public float m_stuckSeconds = 4f;
        public float m_range = 30f;

        private Humanoid boss;
        private BaseAI ai;
        private ZNetView nview;
        private Vector3 lastAt;
        private float since;
        private float nextCheck;

        private void Awake() {
            boss = GetComponent<Humanoid>();
            ai = GetComponent<BaseAI>();
            nview = GetComponent<ZNetView>();
            Restart();
        }

        private void Update() {
            if (nview == null || !nview.IsValid() || !nview.IsOwner() || Time.time < nextCheck) { return; }
            nextCheck = Time.time + 0.5f;
            Character target = ai.GetTargetCreature();
            if (target == null || boss.IsDead() || boss.InAttack() || !ai.IsAlerted()
                || Vector3.Distance(target.transform.position, transform.position) > m_range
                || Vector3.Distance(transform.position, lastAt) > 1f) {
                Restart();
                return;
            }
            if (Time.time - since < m_stuckSeconds) { return; }
            Strike(target);
            Restart();
        }

        private void Restart() {
            lastAt = transform.position;
            since = Time.time;
        }

        private void Strike(Character target) {
            ItemDrop.ItemData attack = boss.GetInventory().GetAllItems().FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == m_attack);
            if (attack == null) { return; }
            Logger.LogInfo($"{Utils.GetPrefabName(gameObject)} is stuck near its target and breaks through with {m_attack}.");
            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) { transform.rotation = Quaternion.LookRotation(to); }
            boss.EquipItem(attack);
            boss.StartAttack(target, false);
        }
    }
}
