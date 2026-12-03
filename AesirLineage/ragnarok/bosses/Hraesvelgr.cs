using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // Hræsvelgr, the corpse-swallower whose wings make the winds: a huge storm-grey bat with a skull for a face,
    // built on the cave bat. In the air it flings icy gusts that hurl people off their feet and keeps calling bats to
    // swarm whoever it hunts; within half a minute, and every minute or so after, it lands for a while
    // (BossFlightCycle) and fights on foot with its bite and claws.
    internal static class Hraesvelgr {
        // The gusts are pale, almost white.
        private static readonly Tint Wind = new Tint(0.55f, 0f, 0.12f);

        internal static void Build(GameObject prefab) {
            float scale = prefab.transform.localScale.x;
            Humanoid bat = prefab.GetComponent<Humanoid>();
            BossKit.Look(prefab, Color.black);
            BossKit.Attach(prefab, (BossKit.Attachment("Bat", "SFX_Wingsloop", null), "Chest"));
            bat.m_deathEffects = BossKit.WithCorpse(BossKit.Effects("fx_bat_death"), "Hraesvelgr", Color.black);
            BossKit.MakeHeavy(prefab, 300f);
            bat.m_health = 2500f;
            bat.m_flySlowSpeed = 6f;
            bat.m_flyFastSpeed = 11f;
            bat.m_flyTurnSpeed = 120f;
            // On foot, the speeds at which its planted foot keeps pace with the ground in Walk and Run (the foot speeds
            // rig_hraesvelgr.py reports, in the model's units). Unalerted it moves at m_speed.
            bat.m_walkSpeed = 0.45f * scale;
            bat.m_speed = bat.m_walkSpeed;
            bat.m_runSpeed = 1.12f * scale;
            bat.m_turnSpeed = 120f;
            bat.m_runTurnSpeed = 100f;
            // Its body moves only on physics steps while its legs animate every frame; uninterpolated, planted feet
            // slide back and snap forward between steps.
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            // Others see it land and take off through this; the cave bat never lands, so never synced it.
            ZSyncAnimation sync = prefab.GetComponent<ZSyncAnimation>();
            if (!sync.m_syncBools.Contains("flying")) { sync.m_syncBools.Add("flying"); }

            // The cave bat's cries, deepened to its size.
            GameObject shriek = BossKit.Pitched("AL_WorldBoss_Hraesvelgr_Shriek", "sfx_bat_alerted", 0.5f);
            GameObject chitter = BossKit.Pitched("AL_WorldBoss_Hraesvelgr_Chitter", "sfx_bat_idle", 0.6f);

            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            ai.m_viewRange = 50f;
            ai.m_alertRange = 40f;
            ai.m_alertedEffects = BossKit.Effects(shriek.name);
            ai.m_idleSound = BossKit.Effects(chitter.name);
            ai.m_flyAltitudeMin = 3f;
            ai.m_flyAltitudeMax = 10f;
            ai.m_circleTargetDistance = 8f;
            ai.m_randomMoveRange = 12f;
            ai.m_pathAgentType = Pathfinding.AgentType.TrollSize;

            BossFlightCycle cycle = prefab.AddComponent<BossFlightCycle>();
            cycle.m_landEffects = BossKit.Effects(BossKit.Recolored("AL_WorldBoss_Hraesvelgr_LandFx", "fx_fader_footstep_ground", Wind, 0.6f).name);

            GameObject brood = BossKit.Minion("AL_WorldBoss_Hraesvelgr_Brood", "Bat", 1.3f, null);
            // Reaches are in the model's units: its snout comes about 0.4 in front of its middle as it bites.
            bat.m_defaultItems = new[] {
                BossKit.Attack("AL_WorldBoss_Hraesvelgr_Bite", "bat_melee", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_slash = 45f, m_pierce = 25f };
                    shared.m_attackForce = 40f;
                    shared.m_aiAttackRange = 0.6f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 3f;
                    shared.m_aiAttackMaxAngle = 25f;
                    OnFoot(shared);
                    BossKit.Melee(shared.m_attack, "hraesvelgr_bite", 0.75f * scale, 0.3f * scale, 40f, 0.15f * scale);
                }),
                BossKit.Attack("AL_WorldBoss_Hraesvelgr_Claw", "bat_melee", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_slash = 55f, m_blunt = 10f };
                    shared.m_attackForce = 80f;
                    shared.m_aiAttackRange = 0.6f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 4f;
                    shared.m_aiAttackMaxAngle = 35f;
                    OnFoot(shared);
                    BossKit.Melee(shared.m_attack, "hraesvelgr_claw", 0.75f * scale, 0.3f * scale, 100f, 0.15f * scale);
                }),
                // No closest range: in the air it always has the gusts to fall back on, even right above someone.
                BossKit.Attack("AL_WorldBoss_Hraesvelgr_Gale", "bat_melee", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 30f, m_frost = 10f };
                    shared.m_attackForce = 160f;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackRange = 30f;
                    shared.m_aiAttackInterval = 5f;
                    shared.m_aiAttackMaxAngle = 20f;
                    shared.m_hitEffect = new EffectList();
                    shared.m_startEffect = BossKit.Effects(BossKit.Sound.Wind);
                    InFlight(shared);
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Projectile;
                    attack.m_attackAnimation = "hraesvelgr_gale";
                    attack.m_attackProjectile = BossKit.Projectile("AL_WorldBoss_Hraesvelgr_GaleProjectile", BossKit.Vfx.WindProjectile, Wind, 1f,
                        gravity: 0f, edit: gust => BossKit.AttachLook(gust, BossKit.Vfx.WindSwirl, 0.3f));
                    attack.m_projectileVel = 26f;
                    attack.m_projectileVelMin = 26f;
                    attack.m_projectileAccuracy = 6f;
                    attack.m_projectileAccuracyMin = 6f;
                    attack.m_projectiles = 3;
                    attack.m_attackRange = 1f * scale;
                    attack.m_attackHeight = 0.4f * scale;
                }),
                BossKit.Attack("AL_WorldBoss_Hraesvelgr_Call", "bat_melee", shared => {
                    shared.m_aiAttackRange = 40f;
                    shared.m_aiAttackInterval = 12f;
                    shared.m_aiAttackMaxAngle = 180f;
                    shared.m_aiPrioritized = true;
                    shared.m_hitEffect = new EffectList();
                    shared.m_startEffect = BossKit.Effects(shriek.name);
                    InFlight(shared);
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Projectile;
                    attack.m_attackAnimation = "hraesvelgr_call";
                    attack.m_attackProjectile = BossKit.Summon("AL_WorldBoss_Hraesvelgr_CallSpawn", brood, 2, 3, 6, 5f,
                        new EffectList(), 0f, BossKit.Effects("vfx_ghost_hit", "sfx_bat_alerted"));
                    attack.m_projectiles = 1;
                }),
            };

            BossKit.SetDrops(prefab, ("LeatherScraps", 10, 15), ("Feathers", 8, 12), ("Coins", 30, 50));
        }

        private static void OnFoot(ItemDrop.ItemData.SharedData shared) {
            shared.m_aiWhenFlying = false;
            shared.m_aiWhenWalking = true;
        }

        private static void InFlight(ItemDrop.ItemData.SharedData shared) {
            shared.m_aiWhenFlying = true;
            shared.m_aiWhenWalking = false;
        }
    }
}
