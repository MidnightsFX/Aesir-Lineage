using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using AesirLineage.ui;

namespace AesirLineage.ragnarok.bosses {
    // Fenrir, Loki's wolf, whom the gods bound with the fetter Gleipnir on an oath they broke: they swore he would come
    // to no harm, and Týr's hand in his jaws was the pledge. At Ragnarök he breaks free. A colossal black wolf with
    // massive fangs, in an iron collar and shackles hung with broken links, on the ground settings of the Ashlands'
    // asksvin.
    // He snaps at whoever is close, steps in on his forepaws to bite, or seizes them and shakes and rips; he leaps
    // jaws first at whoever stands a few strides off, lashes Gleipnir at whoever keeps farther away, binding them
    // where they stand (fettered), and howls for black wolves to fight beside him.
    // Brought low, he strains at his last bonds until they break (FenrirUnbound) and fights on faster and harder.
    // Penned in by trees, he leaps through them (BossBreakthrough).
    internal static class Fenrir {
        // Gleipnir was made soft as a silken ribbon: its lash is a ribbon of pale light. Any brighter and its sparks
        // flare white over the whole of a hit.
        private static readonly Tint Ribbon = new Tint(0.58f, 0f, 0.3f, 0.9f);
        // His kin: the mountain wolf's pale coat turned as black as his.
        private static readonly Tint Kin = new Tint(0.6f, 0f, 0.15f, 0.3f);
        private static readonly Tint Dust = new Tint(0.08f, 0f, 0.2f, 0.8f);
        private static readonly Color Rage = new Color(1f, 0.45f, 0.15f);
        // His eyes through the body's glow mask: wolf-gold, and burning once he is unbound.
        private static readonly Color Eyes = new Color(1f, 0.75f, 0.3f) * 2f;
        private static readonly Color RageEyes = Rage * 3f;

        // His health share at which the fetter breaks.
        private const float BreakHealth = 0.4f;

        // In the model's own metres (asset.json, and animate_fenrir.py's report): the speeds at which the forge's Walk
        // and gallop keep pace with the ground, and the slower speed he chases at; how far in front of its middle and
        // how high the jaws close at each forge bite's hit (Bite 1.7 to 1.8 at 0.9, BiteLunge 1.8 to 1.9 at 1, and
        // BiteShake's grab 1.6 to 1.7 at 0.7, low); and the range at which Lunge, which carries him 3.4, reaches its
        // target with the bite at its end, which sweeps LungeReach from his middle.
        private const float WalkSpeed = 0.934f;
        private const float RunSpeed = 4.829f;
        private const float ChaseSpeed = 4f;
        private const float BiteReach = 1.75f;
        private const float JawHeight = 0.9f;
        private const float StepBiteReach = 1.85f;
        private const float StepBiteHeight = 1f;
        private const float ShakeReach = 1.7f;
        private const float ShakeHeight = 0.7f;
        private const float LungeReach = 2.4f;
        private const float LungeMin = 3.5f;
        private const float LungeMax = 5.7f;
        private const float LashMin = 5f;

        private static StatusEffect fettered;
        private static StatusEffect unbound;

        // Registered with the mod's other status effects at startup, so every machine knows them before a hit asks.
        internal static void RegisterStatusEffects() {
            SE_Stats bound = ScriptableObject.CreateInstance<SE_Stats>();
            bound.name = "AL_Fettered";
            bound.m_name = "$al_se_fettered";
            bound.m_tooltip = "$al_se_fettered_tooltip";
            Texture2D icon = RuneArt.Texture("nauthiz");
            if (icon != null) { bound.m_icon = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), new Vector2(0.5f, 0.5f)); }
            bound.m_ttl = 3f;
            bound.m_speedModifier = -0.7f;
            bound.m_jumpModifier = new Vector3(-1f, -1f, -1f);
            fettered = Register(bound);

            SE_Stats rage = ScriptableObject.CreateInstance<SE_Stats>();
            rage.name = "AL_Unbound";
            rage.m_name = "$al_se_unbound";
            // No time limit: once broken free he stays free.
            rage.m_ttl = 0f;
            rage.m_speedModifier = 0.3f;
            rage.m_modifyAttackSkill = Skills.SkillType.All;
            rage.m_damageModifier = 1.3f;
            unbound = Register(rage);
        }

        private static StatusEffect Register(StatusEffect effect) {
            CustomStatusEffect custom = new CustomStatusEffect(effect, fixReference: false);
            ItemManager.Instance.AddStatusEffect(custom);
            return custom.StatusEffect;
        }

        internal static void Build(GameObject prefab) {
            float scale = prefab.transform.localScale.x;
            Humanoid wolf = prefab.GetComponent<Humanoid>();
            BossKit.Look(prefab, Eyes);
            BossKit.MakeHeavy(prefab, 600f);
            prefab.AddComponent<BodyHitboxes>();
            // Its body moves on physics steps while its legs animate every frame, so without interpolation a planted
            // paw slides back over the ground between steps and jumps forward on each one.
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            wolf.m_health = 3800f;
            // Unalerted he moves at m_speed. At his own gallop's pace he would outrun every player, so he chases a
            // little slower and GaitSpeed slows the gallop to match.
            wolf.m_walkSpeed = WalkSpeed * scale;
            wolf.m_speed = wolf.m_walkSpeed;
            wolf.m_runSpeed = ChaseSpeed * scale;
            GaitSpeed gait = prefab.AddComponent<GaitSpeed>();
            gait.m_clips = new[] { "Fenrir_Walk", "Fenrir_Run" };
            gait.m_speeds = new[] { WalkSpeed * scale, RunSpeed * scale };
            wolf.m_turnSpeed = 150f;
            wolf.m_runTurnSpeed = 180f;
            // Thick fur turns blades and shrugs off the cold, but catches fire.
            wolf.m_damageModifiers = new HitData.DamageModifiers() {
                m_slash = HitData.DamageModifier.Resistant,
                m_frost = HitData.DamageModifier.Resistant,
                m_fire = HitData.DamageModifier.Weak,
                m_chop = HitData.DamageModifier.Ignore,
                m_pickaxe = HitData.DamageModifier.Ignore,
            };
            wolf.m_hitEffects = BossKit.Effects("vfx_wolf_hit", "sfx_wolf_hit");
            wolf.m_deathEffects = BossKit.WithCorpse(BossKit.Effects("vfx_wolf_death", "sfx_wolf_death", "sfx_fenring_death"), "Fenrir", Color.black);
            foreach (Light light in prefab.GetComponentsInChildren<Light>(true)) { light.range *= scale; }

            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            ai.m_viewRange = 50f;
            ai.m_alertRange = 40f;
            ai.m_alertedEffects = BossKit.Effects("sfx_wolf_alerted", "sfx_fenring_alerted");
            ai.m_idleSound = BossKit.Effects("sfx_fenring_idle");
            ai.m_idleSoundInterval = 12f;
            ai.m_fleeIfHurtWhenTargetCantBeReached = false;
            ai.m_pathAgentType = Pathfinding.AgentType.Abomination;
            prefab.AddComponent<BossBreakthrough>().m_attack = "AL_WorldBoss_Fenrir_Lunge";
            // The asksvin waits 2 s after any attack before the next.
            ai.m_minAttackInterval = 0.5f;

            GameObject breakAoe = BossKit.Recolored("AL_WorldBoss_Fenrir_BreakAoe", BossKit.Vfx.FireAoe, Ribbon.Glow, 1f, aoe => {
                Aoe area = aoe.GetComponent<Aoe>();
                area.m_radius = 4f * scale;
                area.m_hitOwner = false;
                area.m_hitSame = false;
                area.m_hitFriendly = false;
            });
            FenrirUnbound fetters = prefab.AddComponent<FenrirUnbound>();
            fetters.m_breakAttack = "AL_WorldBoss_Fenrir_Unbound";
            fetters.m_effect = unbound.name;
            fetters.m_eyes = Rage;
            fetters.m_eyeGlow = RageEyes;
            fetters.m_message = "$al_fenrir_unbound";

            // Reaches are in the model's own metres from its middle, so they follow the prefab's scale. Fader's effects
            // are made for a far bigger creature.
            GameObject landFx = BossKit.Recolored("AL_WorldBoss_Fenrir_LandFx", "fx_fader_footstep_ground", Dust, 0.35f * scale);
            GameObject howlFx = BossKit.Recolored("AL_WorldBoss_Fenrir_HowlFx", "fx_Fader_Roar", Ribbon.Glow, 0.4f * scale);
            // The Frozen King's ground impact was tried here: its smoke, turned pale, filled the screen.
            GameObject breakFx = BossKit.Recolored("AL_WorldBoss_Fenrir_BreakFx", "fx_frozenking_chain_sparks", Ribbon.Glow, 0.8f * scale);
            GameObject breakDust = BossKit.Recolored("AL_WorldBoss_Fenrir_BreakDust", "fx_fader_footstep_ground", Dust, 0.6f * scale);
            GameObject shockwave = BossKit.Ring("AL_WorldBoss_Fenrir_Shockwave", Ribbon.Glow, 0.7f * scale);
            GameObject pack = BossKit.Minion("AL_WorldBoss_Fenrir_Pack", "Wolf", 1.25f, kin => BossKit.Recolor(kin, Kin));
            GameObject Bite(string name, string animation, float reach, float height, float interval, HitData.DamageTypes damage, float force) =>
                BossKit.Attack(name, "Fader_Bite", shared => {
                    shared.m_damages = damage;
                    shared.m_attackForce = force;
                    shared.m_aiAttackRange = reach * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = interval;
                    shared.m_aiAttackMaxAngle = 25f;
                    shared.m_startEffect = BossKit.Effects("sfx_wolf_attack");
                    shared.m_triggerEffect = new EffectList();
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_wolf_attack_hit");
                    BossKit.Melee(shared.m_attack, animation, (reach + 0.3f) * scale, height * scale, 45f, 0.5f * scale);
                });
            wolf.m_defaultItems = new[] {
                // The AI picks at random among the bites in range and off their cooldowns. BiteShake strikes twice, at
                // the grab and the rip, so its force is light enough to leave whoever it grabs in its jaws.
                Bite("AL_WorldBoss_Fenrir_Bite", "fenrir_bite", BiteReach, JawHeight, 1.2f, new HitData.DamageTypes() { m_slash = 50f, m_pierce = 45f }, 50f),
                Bite("AL_WorldBoss_Fenrir_BiteLunge", "fenrir_bitelunge", StepBiteReach, StepBiteHeight, 3.5f, new HitData.DamageTypes() { m_slash = 55f, m_pierce = 50f }, 80f),
                Bite("AL_WorldBoss_Fenrir_BiteShake", "fenrir_biteshake", ShakeReach, ShakeHeight, 8f, new HitData.DamageTypes() { m_slash = 40f, m_pierce = 45f }, 20f),
                // The leap's distance is in its clip (LUNGE in animate_fenrir.py), taken as root motion.
                BossKit.Attack("AL_WorldBoss_Fenrir_Lunge", "Fader_Jump", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_pierce = 55f, m_slash = 35f, m_chop = 300f };
                    shared.m_toolTier = 5;
                    shared.m_attackForce = 110f;
                    shared.m_aiAttackRangeMin = LungeMin * scale;
                    shared.m_aiAttackRange = LungeMax * scale;
                    shared.m_aiAttackInterval = 5f;
                    shared.m_aiAttackMaxAngle = 15f;
                    shared.m_startEffect = BossKit.Effects("sfx_fenring_jump_start");
                    shared.m_triggerEffect = BossKit.Effects(landFx.name, "sfx_fenring_jump_trigger");
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_wolf_attack_hit");
                    BossKit.Melee(shared.m_attack, "fenrir_lunge", LungeReach * scale, JawHeight * scale, 70f, 0.6f * scale);
                }),
                // For whoever keeps their distance: the fetter's end flies out on a ribbon of light (GleipnirTether) and
                // binds whoever it strikes.
                BossKit.Attack("AL_WorldBoss_Fenrir_Lash", "imp_fireball_attack", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 25f, m_slash = 15f, m_spirit = 15f };
                    shared.m_attackForce = 20f;
                    shared.m_attackStatusEffect = fettered;
                    shared.m_attackStatusEffectChance = 1f;
                    shared.m_aiAttackRangeMin = LashMin * scale;
                    shared.m_aiAttackRange = 30f;
                    shared.m_aiAttackInterval = 5f;
                    shared.m_aiAttackMaxAngle = 15f;
                    shared.m_startEffect = BossKit.Effects("sfx_frozenking_attackmelee_single_chainback");
                    shared.m_triggerEffect = BossKit.Effects("sfx_frozenking_frozenspark_whip");
                    shared.m_hitEffect = new EffectList();
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Projectile;
                    attack.m_attackAnimation = "fenrir_lash";
                    attack.m_attackProjectile = BossKit.Projectile("AL_WorldBoss_Fenrir_Gleipnir", BossKit.Vfx.WindProjectile, Ribbon, 0.8f, gravity: 0f, edit: Gleipnir);
                    attack.m_projectileVel = 34f;
                    attack.m_projectileVelMin = 34f;
                    attack.m_projectileAccuracy = 2f;
                    attack.m_projectileAccuracyMin = 2f;
                    attack.m_projectiles = 1;
                    attack.m_projectileBursts = 1;
                    attack.m_attackOriginJoint = "jaw";
                    attack.m_attackRange = 0.25f * scale;
                    attack.m_attackHeight = 0f;
                }),
                BossKit.Attack("AL_WorldBoss_Fenrir_Howl", "imp_fireball_attack", shared => {
                    shared.m_aiAttackRange = 40f;
                    shared.m_aiAttackInterval = 24f;
                    shared.m_aiAttackMaxAngle = 180f;
                    shared.m_aiPrioritized = true;
                    shared.m_startEffect = new EffectList();
                    shared.m_triggerEffect = BossKit.Effects(howlFx.name, "sfx_wolf_haul", "sfx_fenring_howl");
                    shared.m_hitEffect = new EffectList();
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Projectile;
                    attack.m_attackAnimation = "fenrir_howl";
                    attack.m_attackProjectile = BossKit.Summon("AL_WorldBoss_Fenrir_HowlSpawn", pack, 2, 3, 4, 7f,
                        new EffectList(), 0f, BossKit.Effects("vfx_ShadowPerson_death", "sfx_wolf_alerted"));
                    attack.m_projectiles = 1;
                }),
                // Once, the first time it is ready below BreakHealth; FenrirUnbound takes it away from him once done.
                BossKit.Attack("AL_WorldBoss_Fenrir_Unbound", "imp_fireball_attack", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 40f };
                    shared.m_attackForce = 200f;
                    shared.m_aiAttackRange = 50f;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 5f;
                    shared.m_aiAttackMaxAngle = 180f;
                    shared.m_aiPrioritized = true;
                    shared.m_aiMaxHealthPercentage = BreakHealth;
                    shared.m_startEffect = BossKit.Effects("sfx_frozenking_intro_chainpressure");
                    shared.m_triggerEffect = BossKit.Effects(breakFx.name, breakDust.name, shockwave.name, "sfx_frozenking_intro_icepillar_left_break", "sfx_fenring_howl");
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks");
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Projectile;
                    attack.m_attackAnimation = "fenrir_unbound";
                    FetterBreak burst = BossKit.Fired<FetterBreak>("AL_WorldBoss_Fenrir_BreakCast");
                    burst.m_aoe = breakAoe;
                    attack.m_attackProjectile = burst.gameObject;
                    attack.m_projectiles = 1;
                }),
            };

            BossKit.SetDrops(prefab, ("WolfPelt", 15, 25), ("WolfFang", 8, 12), ("Coins", 40, 60));
        }

        // The fetter's end: the drake's frost bolt turned pale, a ribbon tied back to his collar, gone past the lash's
        // reach, and striking in a burst of the Frozen King's chain sparks.
        private static void Gleipnir(GameObject end) {
            Projectile projectile = end.GetComponent<Projectile>();
            projectile.m_ttl = 1f;
            projectile.m_hitEffects = new EffectList() {
                m_effectPrefabs = (projectile.m_hitEffects?.m_effectPrefabs ?? new EffectList.EffectData[0])
                    .Concat(BossKit.Effects("fx_frozenking_chain_sparks").m_effectPrefabs).ToArray(),
            };
            GleipnirTether tether = end.AddComponent<GleipnirTether>();
            tether.m_thrower = "AL_WorldBoss_Fenrir";
            tether.m_bone = "neck_02";
            tether.m_color = new Color(0.75f, 0.88f, 1f);
        }
    }
}
