using UnityEngine;

namespace AesirLineage.ragnarok.bosses {
    // Sæhrímnir, the boar of Valhalla, butchered every night to feed the slain and whole again by morning: a scarred,
    // mud-caked boar with four tusks, half again as tall as a man, on the ground settings of the Ashlands' asksvin. It
    // slashes with its tusks, gores and tosses whoever stands before it, and charges from afar, felling the trees in its
    // way (BossBreakthrough); the first time it falls it gets up again (SaehrimnirReborn).
    internal static class Saehrimnir {
        // The golden light of Valhalla's hall, where it rises again.
        private static readonly Tint Hall = new Tint(0.11f, brightness: 1f);

        internal static void Build(GameObject prefab) {
            float scale = prefab.transform.localScale.x;
            Humanoid boar = prefab.GetComponent<Humanoid>();
            BossKit.Look(prefab, Color.black);
            BossKit.MakeHeavy(prefab, 900f);
            prefab.AddComponent<BodyHitboxes>();
            // Its body moves on physics steps while its legs animate every frame, so without interpolation a planted
            // foot slides back over the ground between steps and jumps forward on each one.
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            boar.m_health = 3500f;
            // The forge's gait speeds in the model's own metres (asset.json), which GaitSpeed plays faster or slower
            // to match. Its gallop covers 4.3 of them a second, faster than a player sprints, so it chases slower and
            // the gallop plays slowed. Unalerted it moves at m_speed.
            boar.m_walkSpeed = 1f * scale;
            boar.m_speed = boar.m_walkSpeed;
            boar.m_runSpeed = 3.6f * scale;
            GaitSpeed gait = prefab.AddComponent<GaitSpeed>();
            gait.m_clips = new[] { "Saehrimnir_Walk", "Saehrimnir_Trot", "Saehrimnir_Run" };
            gait.m_speeds = new[] { 0.8f * scale, 1.85f * scale, 4.256f * scale };
            boar.m_turnSpeed = 90f;
            boar.m_runTurnSpeed = 110f;
            // A thick hide turns blunt blows, but it is carved and roasted every night: cleavers and fire bite deep.
            boar.m_damageModifiers = new HitData.DamageModifiers() {
                m_blunt = HitData.DamageModifier.Resistant,
                m_slash = HitData.DamageModifier.Weak,
                m_fire = HitData.DamageModifier.Weak,
                m_poison = HitData.DamageModifier.Resistant,
                m_chop = HitData.DamageModifier.Ignore,
                m_pickaxe = HitData.DamageModifier.Ignore,
            };
            boar.m_deathEffects = BossKit.WithCorpse(boar.m_deathEffects, "Saehrimnir", Color.black);
            foreach (Light light in prefab.GetComponentsInChildren<Light>(true)) { light.range *= scale; }

            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            ai.m_viewRange = 50f;
            ai.m_alertRange = 40f;
            ai.m_fleeIfHurtWhenTargetCantBeReached = false;
            ai.m_pathAgentType = Pathfinding.AgentType.Abomination;

            prefab.AddComponent<BossBreakthrough>().m_attack = "AL_WorldBoss_Saehrimnir_Charge";
            SaehrimnirReborn reborn = prefab.AddComponent<SaehrimnirReborn>();
            GameObject rise = BossKit.Recolored("AL_WorldBoss_Saehrimnir_RiseFx", BossKit.Vfx.Shockwave, Hall.Glow, 0.5f * scale);
            reborn.m_riseEffects = BossKit.Effects(rise.name, BossKit.Sound.Summon);

            // Reaches are in the model's own metres from its middle (its snout 1.3 in front of it, its hips 0.95 up), so
            // they follow the prefab's scale.
            boar.m_defaultItems = new[] {
                BossKit.Attack("AL_WorldBoss_Saehrimnir_Bite", "Fader_Bite", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_slash = 50f, m_pierce = 30f };
                    shared.m_attackForce = 40f;
                    shared.m_aiAttackRange = 1.7f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 2f;
                    shared.m_aiAttackMaxAngle = 30f;
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks");
                    BossKit.Melee(shared.m_attack, "saehrimnir_bite", 2f * scale, 0.6f * scale, 50f, 0.5f * scale);
                }),
                // The heave of its head tosses whoever the tusks caught.
                BossKit.Attack("AL_WorldBoss_Saehrimnir_Gore", "Fader_Claw_Left", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_pierce = 70f, m_blunt = 20f, m_chop = 150f };
                    shared.m_toolTier = 5;
                    shared.m_attackForce = 160f;
                    shared.m_aiAttackRange = 2f * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 6f;
                    shared.m_aiAttackMaxAngle = 25f;
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_dragon_melee_hit");
                    BossKit.Melee(shared.m_attack, "saehrimnir_gore", 2.2f * scale, 0.6f * scale, 30f, 0.6f * scale);
                }),
                // From afar it charges, its bounds carrying it some ten metres (CHARGE in animate_saehrimnir.py, taken
                // as root motion), and the blow lands as it reaches the end of them.
                BossKit.Attack("AL_WorldBoss_Saehrimnir_Charge", "Fader_Jump", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 80f, m_pierce = 40f, m_chop = 400f };
                    shared.m_toolTier = 5;
                    shared.m_attackForce = 200f;
                    shared.m_aiAttackRangeMin = 4f * scale;
                    shared.m_aiAttackRange = 7f * scale;
                    shared.m_aiAttackInterval = 12f;
                    shared.m_aiAttackMaxAngle = 10f;
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_dragon_melee_hit");
                    BossKit.Melee(shared.m_attack, "saehrimnir_charge", 2.2f * scale, 0.6f * scale, 60f, 1f * scale);
                }),
            };

            BossKit.SetDrops(prefab, ("RawMeat", 10, 15), ("LeatherScraps", 10, 15), ("Coins", 40, 60));
        }
    }
}
