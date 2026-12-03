using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using AesirLineage.ui;

namespace AesirLineage.ragnarok.bosses {
    // Jörmungandr, the Midgard Serpent, Loki's son whose venom kills Thor at Ragnarök: a horned snake of slate-green
    // scales 18 m from snout to tail, on the ground settings of the Ashlands' asksvin. It bites from far along its
    // length, spits freezing venom that pools where it lands, slams its tail down on anyone at its flank or behind, and
    // winds itself round whoever stands near its head to crush them.
    internal static class Jormungandr {
        private static readonly Tint Venom = new Tint(0.42f, brightness: 0.9f);
        private static readonly Tint Frost = new Tint(0.56f, brightness: 0.9f);
        // Its eyes through the body's glow mask, the pale blue of Skaði's frost.
        private static readonly Color Eyes = new Color(0.6f, 0.85f, 1f) * 2f;

        private static StatusEffect constricted;

        // Held by the coils: the forge's Constrict holds its grip from its grab (0.35 of the clip) to its release
        // (0.55), 3.5 s of the 17.6 s clip, played 2.2 times as fast (BossPrefabs).
        private const float HoldSeconds = 1.6f;

        // Registered with the mod's other status effects at startup, so every machine knows it before a hit asks.
        internal static void RegisterStatusEffect() {
            SE_Stats effect = ScriptableObject.CreateInstance<SE_Stats>();
            effect.name = "AL_Constricted";
            effect.m_name = "$al_se_constricted";
            effect.m_tooltip = "$al_se_constricted_tooltip";
            Texture2D icon = RuneArt.Texture("isa");
            if (icon != null) { effect.m_icon = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), new Vector2(0.5f, 0.5f)); }
            effect.m_ttl = HoldSeconds;
            effect.m_speedModifier = -1f;
            effect.m_jumpModifier = new Vector3(-1f, -1f, -1f);
            effect.m_healthOverTime = -45f;
            effect.m_healthOverTimeDuration = HoldSeconds;
            effect.m_healthOverTimeInterval = 0.4f;
            CustomStatusEffect custom = new CustomStatusEffect(effect, fixReference: false);
            ItemManager.Instance.AddStatusEffect(custom);
            constricted = custom.StatusEffect;
        }

        internal static void Build(GameObject prefab) {
            float scale = prefab.transform.localScale.x;
            Humanoid serpent = prefab.GetComponent<Humanoid>();
            BossKit.Look(prefab, Eyes);
            prefab.AddComponent<BodyHitboxes>();
            HugGround(prefab);
            // SerpentGround lays the body along the ground part by part; the asksvin's tilt of the whole body to the
            // slope under its middle would be added on top.
            serpent.m_groundTilt = Character.GroundTiltType.None;
            BossKit.MakeHeavy(prefab, 800f);
            // Its body moves on physics steps while it animates every frame, so without interpolation it judders.
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            serpent.m_health = 4000f;
            // The forge's slither covers 3.1 m/s in the model's own metres (asset.json), which GaitSpeed plays faster or
            // slower to match. Unalerted it moves at m_speed.
            serpent.m_walkSpeed = 2f * scale;
            serpent.m_speed = serpent.m_walkSpeed;
            serpent.m_runSpeed = 4.3f * scale;
            GaitSpeed gait = prefab.AddComponent<GaitSpeed>();
            gait.m_clips = new[] { "Jormungandr_Slither" };
            gait.m_speeds = new[] { 3.087f * scale };
            // It turns about its middle, so a quick turn swings its head and tail through everything round it.
            serpent.m_turnSpeed = 60f;
            serpent.m_runTurnSpeed = 80f;
            // Scales turn points and the cold it was born to; its own venom does not harm it.
            serpent.m_damageModifiers = new HitData.DamageModifiers() {
                m_pierce = HitData.DamageModifier.Resistant,
                m_frost = HitData.DamageModifier.Immune,
                m_poison = HitData.DamageModifier.Immune,
                m_fire = HitData.DamageModifier.Weak,
                m_chop = HitData.DamageModifier.Ignore,
                m_pickaxe = HitData.DamageModifier.Ignore,
            };
            serpent.m_hitEffects = BossKit.Effects("vfx_ice_hit", "sfx_serpent_hurt");
            serpent.m_deathEffects = BossKit.WithCorpse(BossKit.Effects("vfx_ice_destroyed", "sfx_serpent_death"), "Jormungandr", Color.black);
            GameObject corpse = serpent.m_deathEffects.m_effectPrefabs.Select(e => e.m_prefab).FirstOrDefault(p => p != null && p.name.EndsWith("_Corpse"));
            if (corpse != null) { HugGround(corpse); }
            foreach (Light light in prefab.GetComponentsInChildren<Light>(true)) { light.range *= scale; }

            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            ai.m_viewRange = 50f;
            ai.m_alertRange = 40f;
            ai.m_alertedEffects = BossKit.Effects("sfx_serpent_alerted");
            ai.m_fleeIfHurtWhenTargetCantBeReached = false;
            ai.m_pathAgentType = Pathfinding.AgentType.Abomination;
            // The asksvin waits 2 s after any attack before the next.
            ai.m_minAttackInterval = 0.5f;

            // Reaches are in the model's own metres from its middle, so they follow the prefab's scale: at rest its snout
            // lies 4.4 ahead of its middle, and the strikes straighten its front towards the target.
            GameObject slamFx = BossKit.Recolored("AL_WorldBoss_Jormungandr_SlamFx", BossKit.Vfx.Shockwave, Frost.Glow, 0.6f * scale);
            serpent.m_defaultItems = new[] {
                BossKit.Attack("AL_WorldBoss_Jormungandr_Bite", "Fader_Bite", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_pierce = 55f, m_poison = 40f };
                    shared.m_attackForce = 40f;
                    shared.m_aiAttackRange = 4.6f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 1.5f;
                    shared.m_aiAttackMaxAngle = 30f;
                    shared.m_startEffect = BossKit.Effects("sfx_serpent_alerted");
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_dragon_melee_hit");
                    BossKit.Melee(shared.m_attack, "jormungandr_bite", 5.2f * scale, 0.5f * scale, 30f, 0.7f * scale);
                }),
                BossKit.Attack("AL_WorldBoss_Jormungandr_Spit", "imp_fireball_attack", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_frost = 20f, m_poison = 40f };
                    shared.m_attackForce = 20f;
                    shared.m_aiAttackRangeMin = 6f * scale;
                    shared.m_aiAttackRange = 35f;
                    shared.m_aiAttackInterval = 5f;
                    shared.m_aiAttackMaxAngle = 15f;
                    shared.m_startEffect = BossKit.Effects("sfx_blobtar_attack_spit");
                    shared.m_triggerEffect = new EffectList();
                    shared.m_hitEffect = new EffectList();
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Projectile;
                    attack.m_attackAnimation = "jormungandr_spit";
                    attack.m_attackProjectile = BossKit.Projectile("AL_WorldBoss_Jormungandr_Venom", FirstPrefab("dragon_ice_projectile", BossKit.Vfx.WindProjectile),
                        Venom, 0.6f * scale, edit: ball => ball.GetComponent<Projectile>().m_spawnOnHit = VenomPool());
                    attack.m_projectileVel = 22f;
                    attack.m_projectileVelMin = 22f;
                    // Three globs in a spread, as the drake spits its frost.
                    attack.m_projectiles = 3;
                    attack.m_projectileAccuracy = 8f;
                    attack.m_projectileAccuracyMin = 8f;
                    attack.m_projectileBursts = 1;
                    attack.m_attackOriginJoint = "jaw";
                    attack.m_attackRange = 0.3f * scale;
                    attack.m_attackHeight = 0f;
                }),
                // The tail comes down on an area centred behind its middle, where the tail lies, so it answers anyone at
                // its flank or behind it: the inverted angle check passes only for a target more than the angle away
                // from its nose.
                BossKit.Attack("AL_WorldBoss_Jormungandr_TailSlam", "Fader_Spin", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 70f, m_frost = 15f };
                    shared.m_attackForce = 180f;
                    shared.m_aiAttackRange = 6f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 4f;
                    shared.m_aiAttackMaxAngle = 80f;
                    shared.m_aiInvertAngleCheck = true;
                    shared.m_aiPrioritizedIfAngleCheckValid = true;
                    shared.m_startEffect = BossKit.Effects("sfx_serpent_alerted");
                    shared.m_triggerEffect = BossKit.Effects(slamFx.name, "sfx_fader_spin");
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_dragon_melee_hit");
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Area;
                    attack.m_attackAnimation = "jormungandr_tailslam";
                    attack.m_attackProjectile = null;
                    attack.m_attackRange = -3.6f * scale;
                    attack.m_attackHeight = 0.3f * scale;
                    attack.m_attackRayWidth = 3.2f * scale;
                }),
                // The coils close at the clip's grab, round where the target stood when it began; whoever is inside them
                // then is held and crushed (constricted). Its middle is wound round the target by then.
                BossKit.Attack("AL_WorldBoss_Jormungandr_Constrict", "Fader_Claw_Left", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 40f };
                    shared.m_attackForce = 0f;
                    shared.m_aiAttackRange = 3.5f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 20f;
                    shared.m_aiAttackMaxAngle = 30f;
                    shared.m_attackStatusEffect = constricted;
                    shared.m_attackStatusEffectChance = 1f;
                    shared.m_startEffect = BossKit.Effects("sfx_serpent_alerted");
                    shared.m_triggerEffect = BossKit.Effects("sfx_ice_destroyed");
                    shared.m_hitEffect = BossKit.Effects("vfx_ice_hit", "sfx_dragon_melee_hit");
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Area;
                    attack.m_attackAnimation = "jormungandr_constrict";
                    attack.m_attackProjectile = null;
                    attack.m_attackOriginJoint = "spine_18";
                    attack.m_attackRange = 0f;
                    attack.m_attackHeight = 0f;
                    attack.m_attackRayWidth = 1.6f * scale;
                }),
            };

            BossKit.SetDrops(prefab, ("SerpentScale", 15, 25), ("SerpentMeat", 8, 12), ("Coins", 40, 60));
        }

        // Its spine runs from its head (spine_01) to its tail tip (spine_36).
        private static void HugGround(GameObject body) {
            SerpentGround ground = body.AddComponent<SerpentGround>();
            ground.m_spine = Enumerable.Range(1, 36).Select(i => $"spine_{i:00}").ToArray();
            ground.m_keepTurn = new[] { "head" };
        }

        // Where a glob lands it leaves a pool of venom for a few seconds.
        private static GameObject VenomPool() {
            return BossKit.Recolored("AL_WorldBoss_Jormungandr_VenomPool", FirstPrefab("bonemass_aoe", "charred_fireball_aoe"), Venom.Glow, 0.6f, pool => {
                Aoe aoe = pool.GetComponent<Aoe>();
                if (aoe == null) { return; }
                aoe.m_damage = new HitData.DamageTypes() { m_poison = 12f, m_frost = 6f };
                aoe.m_radius = 3f;
                aoe.m_ttl = 6f;
                aoe.m_hitOwner = false;
                aoe.m_hitSame = false;
                aoe.m_hitFriendly = false;
            });
        }

        private static string FirstPrefab(params string[] names) {
            return names.FirstOrDefault(n => PrefabManager.Instance.GetPrefab(n) != null) ?? names.Last();
        }
    }
}
