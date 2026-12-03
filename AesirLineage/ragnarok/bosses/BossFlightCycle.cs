using System;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // A flying boss that comes down to fight on foot for a while and then takes to the air again, so those with only a
    // melee weapon get their turn at it. Which attacks it has in each phase is set on the attacks (m_aiWhenFlying,
    // m_aiWhenWalking). Its owner runs the cycle; the phase and when it ends are kept on the creature, so a new owner,
    // or the area loading again, carries on where it was.
    internal class BossFlightCycle : MonoBehaviour {
        // Its first flight is short: a strong party kills it in a minute or two, and would never see it land.
        public float m_firstAirMin = 20f;
        public float m_firstAirMax = 30f;
        public float m_airMin = 40f;
        public float m_airMax = 70f;
        public float m_groundMin = 30f;
        public float m_groundMax = 50f;
        // Coming down, it flies this low over the ground and sets down once its feet are this close to it, or wherever
        // it is once the descent has taken this long. Over water it stays up a while longer and tries again.
        public float m_descentAltitude = 0.5f;
        public float m_landAltitude = 1.5f;
        public float m_descentSeconds = 8f;
        public float m_waterRetrySeconds = 10f;
        // On foot it circles its target closer than it does in the air.
        public float m_groundCircleRange = 6f;
        // On foot with a target it has not managed to attack for this long (one out of reach on a rock or a roof, or
        // outrunning it), it takes off early. The game's own path check is no help: it snaps the target to the navmesh
        // so narrowly that a troll-sized agent finds no path to a player standing among stones, right beside it.
        public float m_strandedSeconds = 20f;
        public EffectList m_landEffects = new EffectList();

        private enum Phase { Flying, Descending, Landed }

        private const string PhaseKey = "al_flight_phase";
        private const string UntilKey = "al_flight_until";
        private const string LandedRpc = "AL_FlightLanded";

        private static int groundMask;

        private ZNetView nview;
        private Character character;
        private MonsterAI ai;
        private float airAltitudeMin;
        private float airAltitudeMax;
        private float airCircleRange;
        private Phase? applied;
        private float descending;
        private float landedAt;
        private float touchdownWait = -1f;

        private void Awake() {
            nview = GetComponent<ZNetView>();
            character = GetComponent<Character>();
            ai = GetComponent<MonsterAI>();
            airAltitudeMin = ai.m_flyAltitudeMin;
            airAltitudeMax = ai.m_flyAltitudeMax;
            airCircleRange = ai.m_randomMoveRange;
            if (groundMask == 0) { groundMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle"); }
            nview.Register<Vector3>(LandedRpc, RPC_Landed);
        }

        private void Update() {
            if (!nview.IsValid() || !nview.IsOwner() || character.IsDead()) { return; }
            ZDO zdo = nview.GetZDO();
            long now = ZNet.instance.GetTime().Ticks;
            long until = zdo.GetLong(UntilKey, 0L);
            if (until == 0L) {
                Enter(Phase.Flying, now, UnityEngine.Random.Range(m_firstAirMin, m_firstAirMax));
                return;
            }
            Phase phase = (Phase)zdo.GetInt(PhaseKey, (int)Phase.Flying);
            if (applied != phase) { Apply(phase); }
            if (touchdownWait >= 0f) { WatchTouchdown(); }
            bool busy = character.InAttack() || character.IsStaggering();
            switch (phase) {
                case Phase.Flying:
                    if (now >= until && !busy) { Enter(Phase.Descending, now, 0f); }
                    break;
                case Phase.Descending:
                    descending += Time.deltaTime;
                    if (OverWater()) {
                        if (descending > m_descentSeconds) { Enter(Phase.Flying, now, m_waterRetrySeconds); }
                    } else if ((Altitude() < m_landAltitude || descending > m_descentSeconds) && !busy) {
                        Enter(Phase.Landed, now, UnityEngine.Random.Range(m_groundMin, m_groundMax));
                    }
                    break;
                case Phase.Landed:
                    if (!busy && (now >= until || Stranded())) { Enter(Phase.Flying, now, UnityEngine.Random.Range(m_airMin, m_airMax)); }
                    break;
            }
        }

        private void Enter(Phase phase, long now, float seconds) {
            ZDO zdo = nview.GetZDO();
            zdo.Set(PhaseKey, (int)phase);
            zdo.Set(UntilKey, now + TimeSpan.FromSeconds(seconds).Ticks);
            Apply(phase);
            if (phase == Phase.Landed) { touchdownWait = 0f; }
        }

        private void Apply(Phase phase) {
            applied = phase;
            bool landed = phase == Phase.Landed;
            if (landed == character.IsFlying()) {
                if (landed) { character.Land(); } else { character.TakeOff(); }
            }
            bool low = phase == Phase.Descending;
            ai.m_flyAltitudeMin = low ? m_descentAltitude : airAltitudeMin;
            ai.m_flyAltitudeMax = low ? m_descentAltitude : airAltitudeMax;
            ai.m_randomMoveRange = landed ? m_groundCircleRange : airCircleRange;
            descending = 0f;
            if (landed) { landedAt = Time.time; }
        }

        // The landing effect plays for everyone where its feet first meet the ground.
        private void WatchTouchdown() {
            touchdownWait += Time.deltaTime;
            if (character.IsOnGround()) {
                nview.InvokeRPC(ZNetView.Everybody, LandedRpc, transform.position);
                touchdownWait = -1f;
            } else if (touchdownWait > 5f) {
                touchdownWait = -1f;
            }
        }

        private void RPC_Landed(long sender, Vector3 point) {
            m_landEffects.Create(point, Quaternion.identity);
        }

        private float Altitude() {
            return Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 1000f, groundMask)
                ? transform.position.y - hit.point.y
                : 1000f;
        }

        private bool OverWater() {
            return ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(transform.position) < ZoneSystem.instance.m_waterLevel - 0.5f;
        }

        private bool Stranded() {
            return ai.GetTargetCreature() != null && Time.time - landedAt > m_strandedSeconds && character.GetTimeSinceLastAttack() > m_strandedSeconds;
        }
    }
}
