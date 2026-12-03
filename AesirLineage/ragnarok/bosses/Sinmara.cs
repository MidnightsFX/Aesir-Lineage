using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // Sinmara, keeper of the fire that will burn the world: a horned brute of cracked black rock burning blue inside,
    // built on the surtling. She claws at whoever is close, leaps at whoever stands a few strides off and lands in a
    // nova of fire, and blinks beside whoever keeps farther away, in a burst of flame. She sounds like the stone golem,
    // with the Gammeltroll's stomps where she lands.
    internal static class Sinmara {
        private static readonly Tint Body = new Tint(0.58f, 0.3f);
        // The fire in her cracks.
        private static readonly Color Glow = Color.HSVToRGB(0.56f, 0.75f, 1f) * 2.5f;

        internal static void Build(GameObject prefab) {
            float scale = prefab.transform.localScale.x;
            Humanoid surtling = prefab.GetComponent<Humanoid>();
            BossKit.Look(prefab, Glow);
            // The surtling's flames turned blue, and its own blue ones, which it never shows, burning over her body.
            BossKit.Attach(prefab,
                (BossKit.Attachment("Surtling", "flames", Body), "Spine2"),
                (BossKit.Attachment("Surtling", "flames_world_BLUE", Body), "Spine2"),
                (BossKit.Attachment("sfx_EternalPyre_Fire_Loop", "sfx_EternalPyre_Fire_Loop", null), "Hips"));
            BossKit.MakeHeavy(prefab, 400f);
            // Without it her body moves only on physics steps while her legs animate every frame, so her planted feet
            // slide back and snap forward.
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            BossKit.Footsteps(prefab, new[] { "sfx_stonegolem_footstep" }, new[] { "sfx_troll_footstep_water" });
            foreach (Light light in prefab.GetComponentsInChildren<Light>(true)) { light.range *= scale; }

            surtling.m_health = 3500f;
            // A surtling dies in water; a boss that drowned in the first lake would end Ragnarok for nothing.
            surtling.m_tolerateWater = true;
            // Her wander and chase, the speeds BossPrefabs times her walk and run to.
            surtling.m_speed = 2.2f;
            surtling.m_runSpeed = 7f;
            surtling.m_hitEffects = BossKit.Effects("sfx_stonegolem_hurt");
            surtling.m_deathEffects = BossKit.WithCorpse(BossKit.Effects(BossKit.Recolored("AL_WorldBoss_Sinmara_DeathFx", "vfx_ImpDeath", Body.Glow, scale).name,
                "sfx_stonegolem_death", "sfx_gameltroll_stoneturn_death"), "Sinmara", Glow);

            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            ai.m_viewRange = 50f;
            ai.m_alertRange = 40f;
            ai.m_alertedEffects = BossKit.Effects("sfx_stonegolem_alerted");
            ai.m_idleSound = BossKit.Effects("sfx_stonegolem_idle");
            ai.m_idleSoundInterval = 15f;
            ai.m_fleeIfHurtWhenTargetCantBeReached = false;
            ai.m_pathAgentType = Pathfinding.AgentType.GoblinBruteSize;

            // Brenna's nova is sized for 3m; each use is scaled to its own reach.
            GameObject slamFx = BossKit.Recolored("AL_WorldBoss_Sinmara_SlamFx", BossKit.Vfx.FireNova, Body.Glow, 1.2f);
            GameObject landFx = BossKit.Recolored("AL_WorldBoss_Sinmara_LandFx", BossKit.Vfx.FireNova, Body.Glow, 1.7f);
            GameObject blinkFx = BossKit.Recolored("AL_WorldBoss_Sinmara_BlinkFx", BossKit.Vfx.Teleport, Body.Glow, 1.5f);
            GameObject landFlame = BossKit.Recolored("AL_WorldBoss_Sinmara_LandAoe", BossKit.Vfx.FireAoe, Body.Glow, 1f, aoe => {
                Aoe area = aoe.GetComponent<Aoe>();
                area.m_radius = 5f;
                area.m_hitOwner = false;
                area.m_hitSame = false;
            });
            surtling.m_defaultItems = new[] {
                BossKit.Attack("AL_WorldBoss_Sinmara_Slam", "imp_fireball_attack", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_fire = 45f, m_blunt = 25f };
                    shared.m_attackForce = 60f;
                    shared.m_aiAttackRange = 4.5f;
                    shared.m_aiAttackInterval = 2.5f;
                    shared.m_aiAttackMaxAngle = 25f;
                    shared.m_startEffect = BossKit.Effects("sfx_stonegolem_primary_start");
                    shared.m_triggerEffect = BossKit.Effects(slamFx.name, "sfx_stonegolem_attack_wosh");
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_stonegolem_attack_hit");
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Area;
                    attack.m_attackAnimation = "sinmara_burst";
                    attack.m_attackProjectile = null;
                    attack.m_attackRange = 2.5f;
                    attack.m_attackHeight = 0.5f;
                    attack.m_attackRayWidth = 3.5f;
                    // The surtling's fireball locks it facing one way; she turns into her swing at the game's usual rate.
                    attack.m_speedFactorRotation = 0.2f;
                }),
                // Her clip carries the leap (BossPrefabs' Travel), so it closes a gap and is no use beside her target.
                // The AI checks the least range only when it picks the attack, not as it starts it, hence the margin.
                BossKit.Attack("AL_WorldBoss_Sinmara_Nova", "imp_fireball_attack", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_fire = 60f, m_blunt = 20f };
                    shared.m_attackForce = 110f;
                    shared.m_aiAttackRangeMin = 6f;
                    shared.m_aiAttackRange = 11f;
                    shared.m_aiAttackInterval = 9f;
                    shared.m_aiAttackMaxAngle = 15f;
                    shared.m_startEffect = BossKit.Effects("sfx_stonegolem_second_start");
                    shared.m_triggerEffect = BossKit.Effects(landFx.name, "sfx_gameltroll_stomp_attack_impact", "sfx_stonegolem_attack_hit");
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_stonegolem_attack_hit");
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Area;
                    attack.m_attackAnimation = "sinmara_nova";
                    attack.m_attackProjectile = null;
                    // Where her fists land.
                    attack.m_attackRange = 1.5f;
                    attack.m_attackHeight = 0.5f;
                    attack.m_attackRayWidth = 5f;
                    // She leaps facing her target and bends her leap only a little after it.
                    attack.m_speedFactorRotation = 0.1f;
                }),
                BossKit.Attack("AL_WorldBoss_Sinmara_Blink", "imp_fireball_attack", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_fire = 40f, m_blunt = 10f };
                    shared.m_attackForce = 50f;
                    // Only for someone keeping their distance, and whenever it is ready then.
                    shared.m_aiAttackRangeMin = 9f;
                    shared.m_aiAttackRange = 45f;
                    shared.m_aiAttackInterval = 8f;
                    shared.m_aiAttackMaxAngle = 180f;
                    shared.m_aiPrioritized = true;
                    shared.m_startEffect = BossKit.Effects("sfx_gameltroll_stomp_attack");
                    shared.m_hitEffect = new EffectList();
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Projectile;
                    attack.m_attackAnimation = "sinmara_blink";
                    attack.m_attackProjectile = BossKit.Blink("AL_WorldBoss_Sinmara_BlinkCast",
                        BossKit.Effects(blinkFx.name, "sfx_stonegolem_attack_wosh"),
                        BossKit.Effects(blinkFx.name, landFx.name, "sfx_gameltroll_stomp_attack_impact"),
                        landFlame);
                }),
            };

            BossKit.SetDrops(prefab, ("SurtlingCore", 4, 6), ("Coal", 10, 15), ("Coins", 30, 50));
        }
    }
}
