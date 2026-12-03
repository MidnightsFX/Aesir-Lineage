using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using AesirLineage.ui;

namespace AesirLineage.ragnarok.bosses {
    // Fjalarr, the red rooster whose crow from the gallows-wood wakes the giants for Ragnarök: a gaunt black and
    // blood-red rooster taller than a troll, on the ground settings of the Ashlands' asksvin. It pecks whoever stands
    // before it, beats its wings to hurl them off their feet, leaps at those who keep away to rake them with its spurs,
    // and crows, staggering everyone near it and leaving them in dread. Caught among trees, it beats its wings at them
    // until they fall (BossBreakthrough).
    internal static class Fjalarr {
        // Half bright: Eikthyr's lightning, turned ember at its own brightness, blinds whoever stands in the crow.
        private static readonly Tint Ember = new Tint(0.03f, brightness: 0.5f);
        // The earth its wings and feet throw up.
        private static readonly Tint Dust = new Tint(0.08f, 0f, 0.25f, 0.8f);
        private static readonly Tint Plumage = new Tint(0f, 0f, 0.6f, 0.35f);

        // In the model's own metres (asset.json, and animate_fjalarr.py's report): the forge's walk speed and the speed
        // it chases at; how far in front of its middle and how high its beak strikes in the forge's peck (frame 11);
        // how far its wingtips sweep ahead in Buffet; and the range at which Leap, which carries it 2.9 and lands its
        // spurs 2.9 ahead of where it sprang from, reaches its target.
        private const float WalkSpeed = 1.362f;
        private const float ChaseSpeed = 2.6f;
        private const float PeckReach = 0.97f;
        private const float BeakHeight = 0.75f;
        private const float WingReach = 1.4f;
        private const float LeapMin = 2.2f;
        private const float LeapMax = 3.6f;
        private const float CrowRadius = 4.5f;

        private static StatusEffect dread;

        // Registered with the mod's other status effects at startup, so every machine knows it before a hit asks.
        internal static void RegisterStatusEffect() {
            SE_Stats effect = ScriptableObject.CreateInstance<SE_Stats>();
            effect.name = "AL_Dread";
            effect.m_name = "$al_se_dread";
            effect.m_tooltip = "$al_se_dread_tooltip";
            Texture2D icon = RuneArt.Texture("ansuz");
            if (icon != null) { effect.m_icon = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), new Vector2(0.5f, 0.5f)); }
            effect.m_ttl = 10f;
            effect.m_speedModifier = -0.25f;
            effect.m_staminaRegenMultiplier = 0.5f;
            CustomStatusEffect custom = new CustomStatusEffect(effect, fixReference: false);
            ItemManager.Instance.AddStatusEffect(custom);
            dread = custom.StatusEffect;
        }

        internal static void Build(GameObject prefab) {
            float scale = prefab.transform.localScale.x;
            Humanoid rooster = prefab.GetComponent<Humanoid>();
            BossKit.Look(prefab, Color.black);
            BossKit.MakeHeavy(prefab, 600f);
            // Its body moves on physics steps while its legs animate every frame, so without interpolation a planted
            // foot slides back over the ground between steps and jumps forward on each one.
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            rooster.m_health = 3000f;
            // Run is the forge's walk stride leaning into it, so both cover the same ground a cycle and GaitSpeed plays
            // the run faster. Unalerted it moves at m_speed.
            rooster.m_walkSpeed = WalkSpeed * scale;
            rooster.m_speed = rooster.m_walkSpeed;
            rooster.m_runSpeed = ChaseSpeed * scale;
            GaitSpeed gait = prefab.AddComponent<GaitSpeed>();
            gait.m_clips = new[] { "Fjalarr_Walk", "Fjalarr_Run" };
            gait.m_speeds = new[] { WalkSpeed * scale, WalkSpeed * scale };
            rooster.m_turnSpeed = 120f;
            rooster.m_runTurnSpeed = 140f;
            // Feathers turn a thrust aside and the dawn's fire is its own, but a bird's bones are hollow and the
            // giants' frost bites it.
            rooster.m_damageModifiers = new HitData.DamageModifiers() {
                m_pierce = HitData.DamageModifier.Resistant,
                m_fire = HitData.DamageModifier.Resistant,
                m_blunt = HitData.DamageModifier.Weak,
                m_frost = HitData.DamageModifier.Weak,
                m_chop = HitData.DamageModifier.Ignore,
                m_pickaxe = HitData.DamageModifier.Ignore,
            };
            // A hen's voice, pitched down to a rooster the size of a troll.
            GameObject hurt = BossKit.Pitched("AL_WorldBoss_Fjalarr_Hurt", "sfx_chicken_hurt", 0.5f);
            GameObject cry = BossKit.Pitched("AL_WorldBoss_Fjalarr_Cry", "sfx_chicken_idle_vocal", 0.55f);
            GameObject dying = BossKit.Pitched("AL_WorldBoss_Fjalarr_DeathCry", "sfx_chicken_death", 0.5f);
            GameObject feathers = BossKit.Recolored("AL_WorldBoss_Fjalarr_Feathers", "fx_hen_death", Plumage, 0.8f * scale);
            rooster.m_hitEffects = BossKit.Effects("vfx_HitSparks", hurt.name);
            rooster.m_deathEffects = BossKit.WithCorpse(BossKit.Effects(feathers.name, dying.name), "Fjalarr", Color.black);
            foreach (Light light in prefab.GetComponentsInChildren<Light>(true)) { light.range *= scale; }

            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            ai.m_viewRange = 50f;
            ai.m_alertRange = 40f;
            ai.m_alertedEffects = BossKit.Effects(cry.name);
            ai.m_fleeIfHurtWhenTargetCantBeReached = false;
            ai.m_pathAgentType = Pathfinding.AgentType.TrollSize;
            prefab.AddComponent<BossBreakthrough>().m_attack = "AL_WorldBoss_Fjalarr_Buffet";

            GameObject gust = BossKit.Recolored("AL_WorldBoss_Fjalarr_Gust", "fx_eikthyr_forwardshockwave", Dust, 0.8f * scale);
            GameObject landing = BossKit.Recolored("AL_WorldBoss_Fjalarr_Landing", "fx_dragon_land", Dust, 0.5f * scale);
            GameObject crowFx = BossKit.Recolored("AL_WorldBoss_Fjalarr_CrowFx", "fx_eikthyr_stomp", Ember.Glow, 0.6f * scale);
            GameObject shockwave = BossKit.Ring("AL_WorldBoss_Fjalarr_Shockwave", Ember.Glow, 0.9f * scale);
            rooster.m_defaultItems = new[] {
                BossKit.Attack("AL_WorldBoss_Fjalarr_Peck", "Fader_Bite", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_pierce = 60f, m_slash = 20f };
                    shared.m_attackForce = 40f;
                    shared.m_aiAttackRange = PeckReach * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 2f;
                    shared.m_aiAttackMaxAngle = 25f;
                    shared.m_startEffect = new EffectList();
                    shared.m_triggerEffect = new EffectList();
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_dragon_melee_hit");
                    BossKit.Melee(shared.m_attack, "fjalarr_peck", (PeckReach + 0.3f) * scale, BeakHeight * scale, 40f, 0.4f * scale);
                }),
                // The stroke's wind fills a sphere just ahead of it, as wide as its wings, and fells the trees in it.
                BossKit.Attack("AL_WorldBoss_Fjalarr_Buffet", "Fader_Spin", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 40f, m_chop = 300f };
                    shared.m_toolTier = 5;
                    shared.m_attackForce = 300f;
                    shared.m_aiAttackRange = WingReach * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 8f;
                    shared.m_aiAttackMaxAngle = 40f;
                    shared.m_startEffect = BossKit.Effects("sfx_dragon_flap");
                    shared.m_triggerEffect = BossKit.Effects(gust.name, BossKit.Sound.Wind);
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks");
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Area;
                    attack.m_attackAnimation = "fjalarr_buffet";
                    attack.m_attackProjectile = null;
                    attack.m_attackRange = 1f * scale;
                    attack.m_attackHeight = 0.8f * scale;
                    attack.m_attackRayWidth = 1.5f * scale;
                    attack.m_staggerMultiplier = 2f;
                }),
                // The leap's distance is in its clip (LEAP in animate_fjalarr.py), taken as root motion; the spurs strike
                // in the air, a little before it lands.
                BossKit.Attack("AL_WorldBoss_Fjalarr_Leap", "Fader_Jump", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_slash = 60f, m_pierce = 40f, m_chop = 300f };
                    shared.m_toolTier = 5;
                    shared.m_attackForce = 120f;
                    shared.m_aiAttackRangeMin = LeapMin * scale;
                    shared.m_aiAttackRange = LeapMax * scale;
                    shared.m_aiAttackInterval = 9f;
                    shared.m_aiAttackMaxAngle = 15f;
                    shared.m_startEffect = BossKit.Effects("sfx_dragon_flap", cry.name);
                    shared.m_triggerEffect = BossKit.Effects(landing.name);
                    shared.m_hitEffect = BossKit.Effects("vfx_HitSparks", "sfx_dragon_melee_hit");
                    BossKit.Melee(shared.m_attack, "fjalarr_leap", 1.4f * scale, 0.6f * scale, 60f, 0.6f * scale);
                }),
                // The crow fills a sphere round it: it barely wounds, but staggers everyone in it and leaves them in
                // dread.
                BossKit.Attack("AL_WorldBoss_Fjalarr_Crow", "Fader_Spin", shared => {
                    shared.m_damages = new HitData.DamageTypes() { m_blunt = 10f };
                    shared.m_attackForce = 60f;
                    shared.m_aiAttackRange = 0.8f * CrowRadius * scale;
                    shared.m_aiAttackRangeMin = 0f;
                    shared.m_aiAttackInterval = 25f;
                    shared.m_aiAttackMaxAngle = 180f;
                    shared.m_aiPrioritized = true;
                    shared.m_attackStatusEffect = dread;
                    shared.m_attackStatusEffectChance = 1f;
                    shared.m_startEffect = BossKit.Effects("sfx_dragon_flap");
                    shared.m_triggerEffect = BossKit.Effects(crowFx.name, shockwave.name, cry.name, "sfx_fader_charredsummon_roar");
                    shared.m_hitEffect = new EffectList();
                    Attack attack = shared.m_attack;
                    attack.m_attackType = Attack.AttackType.Area;
                    attack.m_attackAnimation = "fjalarr_crow";
                    attack.m_attackProjectile = null;
                    attack.m_attackRange = 0f;
                    attack.m_attackHeight = 1f * scale;
                    attack.m_attackRayWidth = CrowRadius * scale;
                    attack.m_staggerMultiplier = 12f;
                }),
            };

            BossKit.SetDrops(prefab, ("Feathers", 15, 25), ("ChickenMeat", 8, 12), ("Coins", 40, 60));
        }
    }
}
