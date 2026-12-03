using System.Linq;
using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // Níðhöggr, the dragon that gnaws at the world tree's roots and feeds on the dead: a wingless dragon of bone plates
    // over charred hide with corpse fire burning in its chest and along its back, a smaller kin of Fader, built on the
    // Ashlands' asksvin.
    // It fights on the ground: three fireballs spat at whoever keeps away, a lunge across the gap, a claw and a bite up
    // close, and a sweep of its tail for anyone at its side or behind it. Penned in by trees, it lunges through them
    // (BossBreakthrough).
    internal static class Nidhogg {
        private static readonly Tint Fire = new Tint(0.27f, brightness: 0.5f);
        // At the chest fire's brightness a ball of green flame reads as a bush, and flames on the dark bones are lost.
        private static readonly Tint Spit = new Tint(0.27f, brightness: 0.85f);
        private static readonly Tint BodyFire = new Tint(0.27f, brightness: 0.7f);
        private static readonly Color Glow = Color.HSVToRGB(0.27f, 0.85f, 1f) * 2f;

        internal static void Build(GameObject prefab) {
            float scale = prefab.transform.localScale.x;
            Humanoid dragon = prefab.GetComponent<Humanoid>();
            BossKit.Look(prefab, Glow);
            // Fader's chest fire burns inside the body: it shows through the ribcage, but copies anywhere else stay
            // hidden in the bones, and a second one its size floods the body with glare. The flames along its neck,
            // back and tail are the Charred warlock's.
            BossKit.Attach(prefab, (BossKit.Attachment("Fader", "fx_fader_chestfire", Fire, 0.3f), "chest"));
            GameObject flames = Flames(BodyFire, 0.26f, 0.5f, 0.9f, 16f, 0.22f);
            BossKit.Attach(prefab, new[] { "neck_01", "neck_02", "chest", "spine_03", "spine_02", "spine_01", "pelvis", "tail_02", "tail_04", "tail_06", "tail_08", "tail_10" }
                .Select(bone => (flames, bone)).ToArray());
            BossKit.MakeHeavy(prefab, 500f);
            prefab.AddComponent<BodyHitboxes>();
            // Its body moves on physics steps while its legs animate every frame, so without interpolation a planted
            // foot slides back over the ground between steps and jumps forward on each one.
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            dragon.m_health = 3500f;
            // The forge's gait speeds for the model (asset.json), as BossPrefabs' blend tree has them. Unalerted it
            // moves at m_speed, which at the asksvin's 7 m/s would play its run. Its gallop keeps pace with the ground
            // at 6 m/s in the model's metres, faster than a dragon this heavy should chase, so it runs slower and
            // GaitSpeed slows the gallop to match.
            dragon.m_walkSpeed = 1.35f * scale;
            dragon.m_speed = dragon.m_walkSpeed;
            dragon.m_runSpeed = 4f * scale;
            GaitSpeed gait = prefab.AddComponent<GaitSpeed>();
            gait.m_clips = new[] { "Nidhogg_Walk", "Nidhogg_Run" };
            gait.m_speeds = new[] { dragon.m_walkSpeed, 6.001f * scale };
            // It walks where it faces (the asksvin's smooth movement), so a slow turn carries its long body wide of the
            // path round a tree and into it.
            dragon.m_turnSpeed = 120f;
            dragon.m_runTurnSpeed = 150f;
            dragon.m_tolerateFire = true;
            // Bones shatter under blunt blows and turn spear points; its own fire does not burn it, nor poison a corpse.
            dragon.m_damageModifiers = new HitData.DamageModifiers() {
                m_blunt = HitData.DamageModifier.Weak,
                m_pierce = HitData.DamageModifier.Resistant,
                m_fire = HitData.DamageModifier.Immune,
                m_poison = HitData.DamageModifier.Immune,
                m_spirit = HitData.DamageModifier.Weak,
                m_chop = HitData.DamageModifier.Ignore,
                m_pickaxe = HitData.DamageModifier.Ignore,
            };
            dragon.m_hitEffects = BossKit.Effects("vfx_skeleton_hit", "sfx_skeleton_hit");
            dragon.m_deathEffects = BossKit.WithCorpse(BossKit.Effects("vfx_skeleton_big_death", "sfx_skeleton_big_death", "sfx_dragon_death"), "Nidhogg", Glow);
            foreach (Light light in prefab.GetComponentsInChildren<Light>(true)) { light.range *= scale; }

            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            ai.m_viewRange = 50f;
            ai.m_alertRange = 40f;
            ai.m_alertedEffects = BossKit.Effects("sfx_fader_taunt");
            ai.m_idleSound = BossKit.Effects("sfx_fader_idle");
            ai.m_fleeIfHurtWhenTargetCantBeReached = false;
            // A troll's paths keep 1 m from trees and rocks, no more than its body's own radius, so the least drift
            // off one ran it into them; the abomination's keep 1.5 m.
            ai.m_pathAgentType = Pathfinding.AgentType.Abomination;
            prefab.AddComponent<BossBreakthrough>().m_attack = "AL_WorldBoss_Nidhogg_Lunge";
            // The asksvin waits 2 s after any attack before the next.
            ai.m_minAttackInterval = 0.5f;

            // Reaches and effect sizes are in the model's own units (its snout 1.9 in front of its middle, its hips
            // 1.2 up), so they follow the prefab's scale. Fader's effects are made for a far bigger creature.
            GameObject biteFx = BossKit.Recolored("AL_WorldBoss_Nidhogg_BiteFx", "fx_Fader_Bite", Fire, 0.3f * scale);
            GameObject sweepFx = BossKit.Recolored("AL_WorldBoss_Nidhogg_TailFx", "fx_Fader_Spin", Fire, 0.28f * scale);
            GameObject landFx = BossKit.Recolored("AL_WorldBoss_Nidhogg_LandFx", "fx_fader_footstep_ground", Fire, 0.35f * scale);
            dragon.m_defaultItems = new[] {
                // Its clip rears back with the jaws open for most of a second before the head drives forward, and the
                // blow reaches as far as the snout then gets to (Bite in animate_nidhogg.py).
                BossKit.Attack("AL_WorldBoss_Nidhogg_Bite", "Fader_Bite", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_slash = 45f, m_pierce = 40f };
                    shared.m_attackForce = 40f;
                    shared.m_aiAttackRange = 2.6f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 1.5f;
                    shared.m_aiAttackMaxAngle = 25f;
                    shared.m_startEffect = BossKit.Effects("sfx_fader_bite_pre");
                    shared.m_triggerEffect = BossKit.Effects("sfx_fader_bite_snarl");
                    shared.m_hitEffect = BossKit.Effects(biteFx.name, "vfx_HitSparks");
                    BossKit.Melee(shared.m_attack, "nidhogg_bite", 2.9f * scale, 0.6f * scale, 40f, 0.5f * scale);
                }),
                BossKit.Attack("AL_WorldBoss_Nidhogg_Claw", "Fader_Claw_Left", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_slash = 60f, m_blunt = 15f };
                    shared.m_attackForce = 70f;
                    shared.m_aiAttackRange = 2.2f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 2f;
                    shared.m_aiAttackMaxAngle = 35f;
                    shared.m_startEffect = BossKit.Effects("sfx_fader_claw_pre");
                    shared.m_triggerEffect = BossKit.Effects("sfx_fader_claw_swipe");
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_dragon_melee_hit");
                    BossKit.Melee(shared.m_attack, "nidhogg_claw", 2.3f * scale, 0.6f * scale, 100f, 0.5f * scale);
                }),
                // The tail sweeps round behind it from left to right, so the blow lands on an area centred behind
                // its hips, and it is the answer to anyone at its flank or behind it: the inverted angle check
                // passes only for a target more than the angle away from its nose.
                BossKit.Attack("AL_WorldBoss_Nidhogg_TailSwipe", "Fader_Spin", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 50f, m_slash = 25f };
                    shared.m_attackForce = 150f;
                    shared.m_aiAttackRange = 3.5f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 4f;
                    shared.m_aiAttackMaxAngle = 70f;
                    shared.m_aiInvertAngleCheck = true;
                    shared.m_aiPrioritizedIfAngleCheckValid = true;
                    shared.m_startEffect = BossKit.Effects("sfx_fader_spin");
                    shared.m_triggerEffect = BossKit.Effects(sweepFx.name);
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_dragon_melee_hit");
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Area;
                    attack.m_attackAnimation = "nidhogg_tailswipe";
                    attack.m_attackProjectile = null;
                    attack.m_attackRange = -1.3f * scale;
                    attack.m_attackHeight = 0.3f * scale;
                    attack.m_attackRayWidth = 3f * scale;
                }),
                // The leap's distance is in its clip (LUNGE in animate_nidhogg.py), taken as root motion.
                BossKit.Attack("AL_WorldBoss_Nidhogg_Lunge", "Fader_Jump", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_pierce = 45f, m_slash = 35f, m_chop = 300f };
                    shared.m_toolTier = 5;
                    shared.m_attackForce = 90f;
                    shared.m_aiAttackRangeMin = 4.5f * scale;
                    shared.m_aiAttackRange = 7f * scale;
                    shared.m_aiAttackInterval = 8f;
                    shared.m_aiAttackMaxAngle = 15f;
                    shared.m_startEffect = BossKit.Effects("sfx_asksvin_pounce");
                    shared.m_triggerEffect = BossKit.Effects(landFx.name, "sfx_fader_bite_snarl");
                    shared.m_hitEffect = BossKit.Effects(biteFx.name, "vfx_HitSparks");
                    BossKit.Melee(shared.m_attack, "nidhogg_lunge", 2.4f * scale, 0.7f * scale, 70f, 0.6f * scale);
                }),
                BossKit.Attack("AL_WorldBoss_Nidhogg_Fireballs", "imp_fireball_attack", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_fire = 40f, m_blunt = 15f, m_spirit = 10f };
                    shared.m_attackForce = 25f;
                    shared.m_aiAttackRangeMin = 4f * scale;
                    shared.m_aiAttackRange = 30f;
                    shared.m_aiAttackInterval = 5f;
                    shared.m_aiAttackMaxAngle = 20f;
                    shared.m_startEffect = BossKit.Effects("sfx_fader_firebreath_in");
                    shared.m_triggerEffect = new EffectList();
                    shared.m_hitEffect = new EffectList();
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Projectile;
                    attack.m_attackAnimation = "nidhogg_fireballs";
                    attack.m_attackProjectile = BossKit.Projectile("AL_WorldBoss_Nidhogg_Fireball", "charred_fireball_projectile", Spit, 0.8f * scale,
                        gravity: 0f, edit: Fireball);
                    foreach (EffectList.EffectData hit in attack.m_attackProjectile.GetComponent<Projectile>().m_hitEffects.m_effectPrefabs) {
                        if (hit.m_prefab != null) { Burn(hit.m_prefab); }
                    }
                    attack.m_projectileVel = 24f;
                    attack.m_projectileVelMin = 24f;
                    attack.m_projectileAccuracy = 4f;
                    attack.m_projectileAccuracyMin = 4f;
                    // One from its jaws at each spit of its clip: the first at the strike, then a burst interval apart.
                    attack.m_projectiles = 1;
                    attack.m_projectileBursts = 3;
                    attack.m_burstInterval = 0.36f;
                    attack.m_attackOriginJoint = "jaw";
                    attack.m_attackRange = 0.25f * scale;
                    attack.m_attackHeight = 0f;
                }),
            };

            BossKit.SetDrops(prefab, ("BoneFragments", 15, 25), ("Coal", 10, 15), ("Coins", 30, 50));
        }

        // Where each fireball lands it leaves a patch of corpse fire, and each carries its own launch sound, since the
        // attack's effects play only for the first of the three. Their lights are cut down, or each fireball leaving
        // its jaws floods the dragon green.
        private static void Fireball(GameObject ball) {
            foreach (Light light in ball.GetComponentsInChildren<Light>(true)) {
                light.range = 2.5f;
                light.intensity = 1.5f;
            }
            // The warlock's fireball is a sphere wearing an iron texture, which turned green reads as a ball of leaves;
            // a ball of Fader's fire burns in its place, trailing the warlock's flames.
            foreach (MeshRenderer sphere in ball.GetComponentsInChildren<MeshRenderer>(true)) { sphere.enabled = false; }
            GameObject core = BossKit.Attachment("Fader", "fx_fader_chestfire", null, 0.6f);
            if (core != null) { Object.Instantiate(core, ball.transform, false).name = core.name; }
            GameObject trail = Flames(null, 0.3f, 0.25f, 0.5f, 110f, 0.25f);
            if (trail != null) { Object.Instantiate(trail, ball.transform, false).name = trail.name; }
            ball.GetComponent<Projectile>().m_spawnOnHit = BossKit.Recolored("AL_WorldBoss_Nidhogg_FirePatch", "charred_fireball_aoe", Fire, 1f, patch => {
                Aoe aoe = patch.GetComponent<Aoe>();
                aoe.m_damage = new HitData.DamageTypes() { m_fire = 12f, m_spirit = 8f };
                aoe.m_radius = 3f;
                aoe.m_ttl = 4f;
                aoe.m_hitOwner = false;
                aoe.m_hitSame = false;
                aoe.m_hitFriendly = false;
                // The Charred warlock's fire lights 13 m around it.
                foreach (Light light in patch.GetComponentsInChildren<Light>(true)) {
                    light.range = 5f;
                    light.intensity = 1.2f;
                }
                Burn(patch);
                // The warlock's patch keeps its tallest flames switched off.
                foreach (Transform flames in patch.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("flames"))) {
                    flames.gameObject.SetActive(true);
                }
            });
            BossKit.AttachLook(ball, "sfx_charred_mage_attack_shoot", 1f);
        }

        // Fire, not a forest floor: the debris its hits throw is drawn with the game's leaf texture, and its smoke takes
        // the green with the flames unless it starts out grey.
        private static void Burn(GameObject effect) {
            foreach (ParticleSystemRenderer renderer in effect.GetComponentsInChildren<ParticleSystemRenderer>(true)) {
                Texture texture = renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_MainTex") ? renderer.sharedMaterial.mainTexture : null;
                if (texture != null && texture.name.StartsWith("leaf")) {
                    renderer.gameObject.SetActive(false);
                } else if (renderer.name == "smoke") {
                    ParticleSystem.MainModule main = renderer.GetComponent<ParticleSystem>().main;
                    float grey = main.startColor.color.grayscale;
                    main.startColor = new Color(grey, grey, grey, main.startColor.color.a);
                }
            }
        }

        // The tall flames of the Charred warlock's ground fire, which it keeps switched off, as a small looping fire of
        // their own round where they are put. Its particles are sized axis by axis to stand metres tall, and drawn
        // upright; here they are flames as wide as they are high, facing the camera. They are left behind in the air as
        // they rise, so they trail what carries them.
        private static GameObject Flames(Tint? tint, float size, float minLife, float maxLife, float rate, float radius) {
            GameObject fire = BossKit.Attachment("charred_fireball_aoe", "flames (2)", tint, 1f);
            if (fire == null) { return null; }
            fire.name = "nidhogg_flames";
            ParticleSystem flames = fire.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = flames.main;
            main.loop = true;
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(size, size * 2f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = 0.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 100;
            ParticleSystem.EmissionModule emission = flames.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = flames.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            fire.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
            return fire;
        }
    }
}
