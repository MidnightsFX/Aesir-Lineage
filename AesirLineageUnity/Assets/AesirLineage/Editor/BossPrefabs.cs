using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

// Builds the Ragnarok world bosses as creature prefabs of their own, in the `aesirlineage` bundle the mod embeds and
// registers them from. Aesir Lineage > Build world boss prefabs, then Aesir Lineage > Build asset bundle; in batch
// mode, -executeMethod BossPrefabs.BuildAll does both.
//
// Each boss is AL_WorldBoss_<Key>: the game's creature components (networking, physics, Humanoid, MonsterAI) set as
// the vanilla creature it is modelled on has them (VanillaCreatures.txt), over its AssetForge body with an animator of
// its own and an attack trigger per attack. Effects are Jotunn mocks, which Jotunn swaps for the game's own when the
// mod registers the creature; the mod then adds what is particular to the boss (attacks, drops, its tuning).
// AL_WorldBoss_<Key>_Corpse is the body playing its death, for its death effects.
//
// The game's DLLs are not referenced by this project's scripts (their DisplayName attribute breaks Timeline and the
// Input System), so their components are added and set by name.
public static class BossPrefabs {
    private const string Bundle = "aesirlineage";
    private const string Root = "Assets/AesirLineage/Ragnarok/Bosses";
    private const string Mocks = "Assets/AesirLineage/Ragnarok/Mocks";
    private const string Mixamo = "Assets/AesirLineage/Ragnarok/Animations/Mixamo";
    private const string Forge = "Assets/AssetForge";
    private const string Settings = "Assets/AesirLineage/Editor/VanillaCreatures.txt";
    // The game's layers, which a prefab stores by number.
    private const int CharacterLayer = 9;
    private const int EffectLayer = 8;

    private sealed class Clip {
        public string Model;
        // The clip's name in the model; null for its only clip (Mixamo's are all "mixamo.com").
        public string Take;
        public Clip(string model, string take = null) { Model = model; Take = take; }
    }

    private sealed class Attack {
        public string Trigger;
        public Clip Clip;
        // Where in the clip the blow lands, as a fraction of it; below 0, at the clip's own "hit" event.
        public float Strike;
        // A second blow later in the same clip, as a fraction of it; below 0, none. The game's attack strikes at every
        // OnAttackTrigger its clip calls.
        public float SecondStrike = -1f;
        public float Speed = 1f;
        // How much farther than its clip a humanoid's leap carries it (a scale on the clip's root travel), for a boss
        // with RootMotion. At 0 the travel stays in the pose: the body steps and lunges, the creature stays put.
        public float Travel = 1f;
    }

    private sealed class Boss {
        public string Key;
        public string Vanilla;
        public float Scale;
        public string Model;
        public string Textures;
        public string Glow;
        public bool Humanoid;
        public (Clip clip, float threshold, float timeScale)[] Movement;
        // A flier that also lands: Movement is its flight, Ground its gait on foot, and Land and TakeOff play between
        // them as the game's "flying" bool changes.
        public (Clip clip, float threshold, float timeScale)[] Ground;
        public Clip Land;
        public Clip TakeOff;
        public Clip Stagger;
        public Clip Death;
        public Attack[] Attacks;
        public float Radius;
        public float Height;
        public float Mass;
        public bool Gravity = true;
        public RigidbodyConstraints Constraints = RigidbodyConstraints.FreezeRotation;
        public (string bone, Color color, float range, float intensity)[] Lights = new (string, Color, float, float)[0];
        // A corpse that drops out of the air; the others die on the ground.
        public bool Falls;
        // An attack that travels (a lunge) carries the creature by its clip's root motion, as Fader's leap does.
        public bool RootMotion;
        public string EyeBone = "Head";
        // The eye over the body's middle at the head's height rather than on the head: the AI turns the creature to
        // look from its eye, and one aiming from a snout well ahead of its middle at a player beside it or at its nose
        // turns round in circles or jerks from side to side.
        public bool EyeOverBody;
        // A humanoid whose movement clips drive the animator's "footstep" curve, which the game's FootStep turns into
        // steps (the mod gives it the sounds), flipping its sign as each foot plants.
        public bool Footsteps;
        // The movement state plays at the "gait_speed" parameter, which the mod's GaitSpeed sets so the blended gait
        // clips' feet keep pace with the ground.
        public bool MatchGait;
    }

    private static Boss[] Bosses() {
        // AssetForge's model with its finger weights folded into the hands.
        string modgud = $"{Root}/Modgud/Modgud.fbx";
        string sinmara = ForgeModel("Sinmara");
        string bat = $"{Root}/Hraesvelgr/Hraesvelgr.fbx";
        string dragon = $"{Root}/Nidhogg/Nidhogg.fbx";
        string serpent = $"{Root}/Jormungandr/Jormungandr.fbx";
        string wolf = $"{Root}/Fenrir/Fenrir.fbx";
        string boar = $"{Root}/Saehrimnir/Saehrimnir.fbx";
        string rooster = $"{Root}/Fjalarr/Fjalarr.fbx";
        return new[] {
            new Boss {
                Key = "Modgud", Vanilla = "Ghost", Scale = 2.2f, Model = modgud, Textures = $"{Root}/Modgud/Textures", Glow = $"{Root}/Modgud/Modgud_Glow.png", Humanoid = true,
                MatchGait = true,
                // She walks at 1 m/s and runs at 3.3 (Modgud.cs); each clip plays alone over most speeds, and GaitSpeed
                // plays it at the pace she moves.
                Movement = new[] {
                    (new Clip(modgud, "Idle"), 0f, 1f), (new Clip(modgud, "Walk"), 0.3f, 1f), (new Clip(modgud, "Walk"), 1.6f, 1f),
                    (new Clip(modgud, "Run"), 2.6f, 1f), (new Clip(modgud, "Run"), 6f, 1f),
                },
                Stagger = new Clip(modgud, "Hit"), Death = new Clip(modgud, "Death"),
                Attacks = new[] {
                    new Attack { Trigger = "modgud_scream", Clip = new Clip($"{Mixamo}/mutant roaring.fbx"), Strike = 0.38f, Speed = 1.3f },
                    new Attack { Trigger = "modgud_bolt", Clip = new Clip($"{Mixamo}/Standing 1H Magic Attack 01.fbx"), Strike = 0.45f, Speed = 1.1f },
                    new Attack { Trigger = "modgud_raise", Clip = new Clip($"{Mixamo}/Standing 2H Magic Area Attack 01.fbx"), Strike = 0.5f },
                },
                Radius = 0.4f, Height = 1.95f, Mass = 10f,
                // The paint left her eye sockets dark.
                Lights = new[] { ("Head", new Color(0.7f, 0.3f, 1f), 2.5f, 1.6f) },
            },
            new Boss {
                Key = "Sinmara", Vanilla = "Surtling", Scale = 2.5f, Model = sinmara, Textures = $"{Forge}/Sinmara/Textures", Glow = $"{Root}/Sinmara/Sinmara_Glow.png", Humanoid = true,
                // Mixamo's mutant walk and run cover 2.8 and 5.7 m/s on her at this scale; they are slowed and sped to
                // her wander and chase speeds (Sinmara.cs), so her feet don't skate.
                Movement = new[] { (new Clip($"{Mixamo}/mutant breathing idle.fbx"), 0f, 1f), (new Clip($"{Mixamo}/mutant walking.fbx"), 2.2f, 0.8f), (new Clip($"{Mixamo}/mutant run.fbx"), 7f, 1.23f) },
                Stagger = new Clip(sinmara, "Hit"), Death = new Clip(sinmara, "Death"),
                Attacks = new[] {
                    // Both arms sweep across her front at 0.52; the fists of the jump attack hit the ground at 0.45,
                    // after a leap of 4 m that Travel stretches to 7.
                    // The swipe steps back and lunges; as root motion, a target in front blocks the lunge and not the
                    // step, so she would back away a little with every swipe.
                    new Attack { Trigger = "sinmara_burst", Clip = new Clip($"{Mixamo}/mutant swiping.fbx"), Strike = 0.52f, Speed = 1.4f, Travel = 0f },
                    new Attack { Trigger = "sinmara_nova", Clip = new Clip($"{Mixamo}/mutant jump attack.fbx"), Strike = 0.45f, Speed = 1.2f, Travel = 1.75f },
                    new Attack { Trigger = "sinmara_blink", Clip = new Clip($"{Mixamo}/mutant jumping.fbx"), Strike = 0.42f, Speed = 1.2f },
                },
                RootMotion = true, Footsteps = true,
                Radius = 0.45f, Height = 1.55f, Mass = 8f,
                Constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ,
                Lights = new[] { ("Spine2", new Color(0.35f, 0.65f, 1f), 4f, 2f) },
            },
            new Boss {
                Key = "Hraesvelgr", Vanilla = "Bat", Scale = 4f, Model = bat, Textures = $"{Forge}/Hraesvelgr/Textures", Humanoid = false, Falls = true,
                Movement = new[] { (new Clip(bat, "Hover"), 0f, 1f), (new Clip(bat, "Fly"), 6f, 1f), (new Clip(bat, "Fly"), 11f, 1.5f) },
                // The speeds its planted foot slides back at in Walk and Run (rig_hraesvelgr.py reports them), at
                // this scale, so its feet don't skate.
                Ground = new[] { (new Clip(bat, "Idle"), 0f, 1f), (new Clip(bat, "Walk"), 1.8f, 1f), (new Clip(bat, "Run"), 4.5f, 1f) },
                Land = new Clip(bat, "Land"), TakeOff = new Clip(bat, "TakeOff"),
                Stagger = new Clip(bat, "Stagger"), Death = new Clip(bat, "Death"),
                Attacks = new[] {
                    new Attack { Trigger = "hraesvelgr_bite", Clip = new Clip(bat, "Bite"), Strike = 0.5f },
                    new Attack { Trigger = "hraesvelgr_claw", Clip = new Clip(bat, "Claw"), Strike = 0.5f },
                    new Attack { Trigger = "hraesvelgr_gale", Clip = new Clip(bat, "Gale"), Strike = 0.55f },
                    new Attack { Trigger = "hraesvelgr_call", Clip = new Clip(bat, "Call"), Strike = 0.45f },
                },
                Radius = 0.35f, Height = 0.8f, Mass = 1f, Gravity = false,
                // Its eyes, pale ice blue.
                Lights = new[] { ("Head", new Color(0.7f, 0.9f, 1f), 1.5f, 1.4f) },
            },
            // The clips beside the forge's Idle, Walk, Run, TailSwipe and Death are from Blender/animate_nidhogg.py
            // (its Bite in place of the forge's), whose CLIPS give the strikes used here.
            new Boss {
                // The forge sized the model's raised tail tip to 3 m, leaving the head at 2.1 m.
                Key = "Nidhogg", Vanilla = "Asksvin", Scale = 1.7f, Model = dragon, Textures = $"{Forge}/Nidhogg/Textures", Humanoid = false,
                RootMotion = true, EyeBone = "head", EyeOverBody = true, MatchGait = true,
                // The forge's walk and gallop cover 2.3 and 10.2 m/s at this scale (asset.json); GaitSpeed plays them
                // faster or slower to the speed it moves at, 6.8 m/s at most. Each is in the tree twice so that it plays
                // alone over most speeds, and the walk is blended with Idle or Run only over a narrow band, where their
                // feet disagree.
                Movement = new[] {
                    (new Clip(dragon, "Idle"), 0f, 1f), (new Clip(dragon, "Walk"), 0.4f, 1f), (new Clip(dragon, "Walk"), 3.4f, 1f),
                    (new Clip(dragon, "Run"), 4.4f, 1f), (new Clip(dragon, "Run"), 6.8f, 1f),
                },
                Stagger = new Clip(dragon, "Stagger"), Death = new Clip(dragon, "Death"),
                Attacks = new[] {
                    new Attack { Trigger = "nidhogg_bite", Clip = new Clip(dragon, "Bite"), Strike = 0.5f },
                    new Attack { Trigger = "nidhogg_claw", Clip = new Clip(dragon, "Claw"), Strike = 0.5f },
                    new Attack { Trigger = "nidhogg_tailswipe", Clip = new Clip(dragon, "TailSwipe"), Strike = 0.53f },
                    new Attack { Trigger = "nidhogg_lunge", Clip = new Clip(dragon, "Lunge"), Strike = 0.6f },
                    new Attack { Trigger = "nidhogg_fireballs", Clip = new Clip(dragon, "Fireballs"), Strike = 0.33f },
                },
                Radius = 0.6f, Height = 1.9f, Mass = 10f,
                // Corpse fire in its eye sockets and chest; the forge's paint has no glow of its own.
                Lights = new[] { ("head", new Color(0.55f, 1f, 0.3f), 2f, 0.8f), ("chest", new Color(0.55f, 1f, 0.3f), 3f, 1f) },
            },
            // The forge's serpent clips, with Spit, TailSlam and Stagger from Blender/animate_jormungandr.py, whose
            // STRIKES give the strikes used here; Constrict's is its grab, at frame 184 of 527 (asset.json).
            new Boss {
                // The forge made it 12 m from snout to tail tip, lying in a long S about 9 m end to end.
                Key = "Jormungandr", Vanilla = "Asksvin", Scale = 1.5f, Model = serpent, Textures = $"{Forge}/Jormungandr/Textures", Glow = $"{Root}/Jormungandr/Jormungandr_Glow.png", Humanoid = false,
                RootMotion = true, EyeBone = "head", EyeOverBody = true, MatchGait = true,
                // The forge's slither covers 3.1 m/s, 4.6 at this scale (asset.json); GaitSpeed plays it at the speed
                // the serpent moves.
                Movement = new[] { (new Clip(serpent, "Idle"), 0f, 1f), (new Clip(serpent, "Slither"), 0.5f, 1f), (new Clip(serpent, "Slither"), 9f, 1f) },
                Stagger = new Clip(serpent, "Stagger"), Death = new Clip(serpent, "Death"),
                Attacks = new[] {
                    new Attack { Trigger = "jormungandr_bite", Clip = new Clip(serpent, "Lunge"), Strike = 13f / 24f },
                    new Attack { Trigger = "jormungandr_spit", Clip = new Clip(serpent, "Spit"), Strike = 0.6f },
                    new Attack { Trigger = "jormungandr_tailslam", Clip = new Clip(serpent, "TailSlam"), Strike = 0.6f },
                    // 17.6 s as the forge made it, far too long to hold still in a fight.
                    new Attack { Trigger = "jormungandr_constrict", Clip = new Clip(serpent, "Constrict"), Strike = 184f / 527f, Speed = 2.2f },
                },
                Radius = 0.45f, Height = 1.1f, Mass = 10f,
                // Its eyes, the pale blue of Skaði's frost; the glow mask lights the painted eyes themselves.
                Lights = new[] { ("head", new Color(0.6f, 0.85f, 1f), 2f, 0.8f) },
            },
            // The clips beside the forge's Idle, Walk, Run, bites and Death are from Blender/animate_fenrir.py, whose
            // CLIPS give the strikes used here. The forge's bites strike at their events (asset.json): each at its
            // hit, and BiteShake again at its rip.
            new Boss {
                Key = "Fenrir", Vanilla = "Asksvin", Scale = 1.5f, Model = wolf, Textures = $"{Forge}/Fenrir/Textures", Glow = $"{Root}/Fenrir/Fenrir_Glow.png", Humanoid = false,
                RootMotion = true, EyeBone = "head", EyeOverBody = true, MatchGait = true,
                // The forge's walk and gallop cover 1.4 and 7.2 m/s at this scale (asset.json); GaitSpeed plays them
                // faster or slower to the speed it moves at, and each plays alone over most speeds.
                Movement = new[] {
                    (new Clip(wolf, "Idle"), 0f, 1f), (new Clip(wolf, "Walk"), 0.4f, 1f), (new Clip(wolf, "Walk"), 2.5f, 1f),
                    (new Clip(wolf, "Run"), 3.5f, 1f), (new Clip(wolf, "Run"), 7.2f, 1f),
                },
                Stagger = new Clip(wolf, "Stagger"), Death = new Clip(wolf, "Death"),
                Attacks = new[] {
                    new Attack { Trigger = "fenrir_bite", Clip = new Clip(wolf, "Bite"), Strike = 14f / 28f },
                    new Attack { Trigger = "fenrir_bitelunge", Clip = new Clip(wolf, "BiteLunge"), Strike = 26f / 46f },
                    new Attack { Trigger = "fenrir_biteshake", Clip = new Clip(wolf, "BiteShake"), Strike = 19f / 67f, SecondStrike = 52f / 67f },
                    new Attack { Trigger = "fenrir_lunge", Clip = new Clip(wolf, "Lunge"), Strike = 0.6f },
                    new Attack { Trigger = "fenrir_lash", Clip = new Clip(wolf, "Lash"), Strike = 0.5f },
                    new Attack { Trigger = "fenrir_howl", Clip = new Clip(wolf, "Howl"), Strike = 0.35f },
                    new Attack { Trigger = "fenrir_unbound", Clip = new Clip(wolf, "Unbound"), Strike = 0.62f },
                },
                Radius = 0.5f, Height = 1.6f, Mass = 10f,
                // Its eyes, wolf-gold, and the glow mask lights the painted eyes themselves. FenrirUnbound turns them to rage.
                Lights = new[] { ("head", new Color(1f, 0.82f, 0.4f), 2f, 0.8f) },
            },
            // The clips beside the forge's Idle, Walk, Trot, Run, Bite and Death are from Blender/animate_saehrimnir.py,
            // whose CLIPS give the strikes used here. Reborn is no attack: SaehrimnirReborn plays it once, in place of
            // its first death.
            new Boss {
                Key = "Saehrimnir", Vanilla = "Asksvin", Scale = 1.8f, Model = boar, Textures = $"{Forge}/Saehrimnir/Textures", Humanoid = false,
                RootMotion = true, EyeBone = "head", EyeOverBody = true, MatchGait = true,
                // The forge's walk, trot and gallop cover 1.4, 3.3 and 7.7 m/s at this scale (asset.json); GaitSpeed plays
                // them faster or slower to the speed it moves at, and each plays alone over most speeds.
                Movement = new[] {
                    (new Clip(boar, "Idle"), 0f, 1f), (new Clip(boar, "Walk"), 0.3f, 1f), (new Clip(boar, "Walk"), 2.4f, 1f),
                    (new Clip(boar, "Trot"), 3f, 1f), (new Clip(boar, "Trot"), 4.6f, 1f),
                    (new Clip(boar, "Run"), 5.4f, 1f), (new Clip(boar, "Run"), 12f, 1f),
                },
                Stagger = new Clip(boar, "Stagger"), Death = new Clip(boar, "Death"),
                Attacks = new[] {
                    new Attack { Trigger = "saehrimnir_bite", Clip = new Clip(boar, "Bite"), Strike = 0.6f },
                    new Attack { Trigger = "saehrimnir_gore", Clip = new Clip(boar, "Gore"), Strike = 0.55f },
                    new Attack { Trigger = "saehrimnir_charge", Clip = new Clip(boar, "Charge"), Strike = 0.6f },
                    new Attack { Trigger = "saehrimnir_reborn", Clip = new Clip(boar, "Reborn"), Strike = -2f },
                },
                Radius = 0.5f, Height = 1.3f, Mass = 10f,
                // Its small fierce eyes, red; the forge's paint has no glow of its own.
                Lights = new[] { ("head", new Color(1f, 0.25f, 0.15f), 1.5f, 0.8f) },
            },
            // The clips beside the forge's Idle, Walk, Attack (its peck, which strikes at frame 11 of 20) and Death are
            // from Blender/animate_fjalarr.py, whose CLIPS give the strikes used here.
            new Boss {
                Key = "Fjalarr", Vanilla = "Asksvin", Scale = 2.2f, Model = rooster, Textures = $"{Forge}/Fjalarr/Textures", Humanoid = false,
                RootMotion = true, EyeBone = "head", MatchGait = true,
                // The forge's walk covers 3 m/s at this scale (asset.json) and Run is the same stride leaning into it;
                // GaitSpeed plays them faster or slower to the speed it moves at.
                Movement = new[] {
                    (new Clip(rooster, "Idle"), 0f, 1f), (new Clip(rooster, "Walk"), 0.4f, 1f), (new Clip(rooster, "Walk"), 3.4f, 1f),
                    (new Clip(rooster, "Run"), 4.4f, 1f), (new Clip(rooster, "Run"), 8f, 1f),
                },
                Stagger = new Clip(rooster, "Stagger"), Death = new Clip(rooster, "Death"),
                Attacks = new[] {
                    new Attack { Trigger = "fjalarr_peck", Clip = new Clip(rooster, "Attack"), Strike = 11f / 20f, Speed = 0.8f },
                    new Attack { Trigger = "fjalarr_buffet", Clip = new Clip(rooster, "Buffet"), Strike = 0.55f },
                    new Attack { Trigger = "fjalarr_leap", Clip = new Clip(rooster, "Leap"), Strike = 0.48f },
                    new Attack { Trigger = "fjalarr_crow", Clip = new Clip(rooster, "Crow"), Strike = 0.42f, Speed = 1.2f },
                },
                Radius = 0.4f, Height = 1.5f, Mass = 10f,
                // Its ember eyes; the forge's paint has no glow of its own.
                Lights = new[] { ("head", new Color(1f, 0.45f, 0.1f), 1.5f, 0.8f) },
            },
        };
    }

    [MenuItem("Aesir Lineage/Build world boss prefabs")]
    public static void BuildPrefabsMenu() => Debug.Log(BuildPrefabs());

    public static void BuildAll() {
        Debug.Log(BuildPrefabs());
        string bundle = AesirLineage.EditorTools.VfxBuilder.BuildBundle();
        Debug.Log(bundle);
        if (bundle.Contains("failed")) { throw new Exception(bundle); }
    }

    public static string BuildPrefabs() {
        List<string> report = new List<string>();
        foreach (Boss boss in Bosses()) { report.Add(Build(boss)); }
        AssetDatabase.SaveAssets();
        return string.Join("\n", report);
    }

    // An AssetForge humanoid's published model: the folder holds one FBX per variant picked.
    private static string ForgeModel(string name) {
        string folder = $"{Forge}/{name}";
        if (!AssetDatabase.IsValidFolder(folder)) { return null; }
        return AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p.Length).FirstOrDefault();
    }

    private static string Build(Boss boss) {
        if (boss.Model == null || AssetDatabase.LoadAssetAtPath<GameObject>(boss.Model) == null) {
            Debug.LogWarning($"{boss.Key}: skipped, its model is not imported yet ({boss.Model ?? Forge + "/" + boss.Key}).");
            return $"{boss.Key}: skipped, no model";
        }
        string folder = $"{Root}/{boss.Key}";
        Directory.CreateDirectory($"{folder}/Clips");
        AssetDatabase.Refresh();

        Material material = BodyMaterial(boss, folder);
        Dictionary<string, AnimationClip> made = new Dictionary<string, AnimationClip>();
        AnimationClip Copy(Clip clip, string name, float strike, bool loop, float travel = 1f, bool steps = false, float second = -1f) {
            if (made.TryGetValue(name, out AnimationClip done)) { return done; }
            AnimationClip copy = CopyClip(boss, clip, $"{folder}/Clips/{boss.Key}_{name}.anim", strike, second, loop, travel, steps);
            made[name] = copy;
            return copy;
        }

        AssetDatabase.DeleteAsset($"{folder}/{boss.Key}.controller");
        AssetDatabase.DeleteAsset($"{folder}/{boss.Key}_Corpse.controller");
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath($"{folder}/{boss.Key}.controller");
        foreach (string p in new[] { "forward_speed", "sideway_speed", "turn_speed" }) { controller.AddParameter(p, AnimatorControllerParameterType.Float); }
        if (boss.Footsteps) { controller.AddParameter("footstep", AnimatorControllerParameterType.Float); }
        if (boss.MatchGait) { controller.AddParameter(new AnimatorControllerParameter { name = "gait_speed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f }); }
        foreach (string p in new[] { "inWater", "onGround", "flying", "alert" }) { controller.AddParameter(p, AnimatorControllerParameterType.Bool); }
        controller.AddParameter("stagger", AnimatorControllerParameterType.Trigger);
        AnimatorControllerLayer layer = controller.layers[0];
        // CharacterAnimEvent turns a humanoid's head toward its target in OnAnimatorIK.
        layer.iKPass = boss.Humanoid;
        controller.layers = new[] { layer };
        AnimatorStateMachine machine = layer.stateMachine;

        AnimatorState Locomotion(string name, (Clip clip, float threshold, float timeScale)[] motions) {
            BlendTree tree = new BlendTree { name = name, blendParameter = "forward_speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.children = motions.Select(m => new ChildMotion {
                motion = Copy(m.clip, m.clip.Take ?? Path.GetFileNameWithoutExtension(m.clip.Model), -2f, true, steps: boss.Footsteps),
                threshold = m.threshold, timeScale = m.timeScale,
            }).ToArray();
            AnimatorState state = machine.AddState(name);
            state.motion = tree;
            state.tag = "idle";
            if (boss.MatchGait) {
                state.speedParameterActive = true;
                state.speedParameter = "gait_speed";
            }
            return state;
        }
        AnimatorState movement = Locomotion("Movement", boss.Movement);
        machine.defaultState = movement;
        AnimatorState ground = null;
        if (boss.Ground != null) {
            ground = Locomotion("Ground", boss.Ground);
            // Character.Land and TakeOff set these triggers on the animator itself, unsynced, so other players would
            // never see them; the synced "flying" bool drives the change instead, and these only spare the warnings.
            controller.AddParameter("fly_land", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("fly_takeoff", AnimatorControllerParameterType.Trigger);
            // It spawns in the air: a player who loads it before its owner first syncs "flying" sees it flying.
            controller.parameters = controller.parameters.Select(p => {
                if (p.name == "flying") { p.defaultBool = true; }
                return p;
            }).ToArray();
            AnimatorState land = machine.AddState("Land");
            land.motion = Copy(boss.Land, "Land", -2f, false);
            AnimatorState takeOff = machine.AddState("TakeOff");
            takeOff.motion = Copy(boss.TakeOff, "TakeOff", -2f, false);
            Switch(movement, land, flying: false, 0.25f);
            Switch(ground, takeOff, flying: true, 0.15f);
            Return(land, movement, ground);
            Return(takeOff, movement, ground);
        }

        AnimatorState stagger = machine.AddState("Stagger");
        stagger.motion = Copy(boss.Stagger, "Stagger", -2f, false);
        stagger.tag = "stagger";
        AnimatorStateTransition toStagger = machine.AddAnyStateTransition(stagger);
        toStagger.AddCondition(AnimatorConditionMode.If, 0f, "stagger");
        toStagger.duration = 0.05f;
        toStagger.canTransitionToSelf = false;
        Return(stagger, movement, ground);

        foreach (Attack attack in boss.Attacks) {
            controller.AddParameter(attack.Trigger, AnimatorControllerParameterType.Trigger);
            AnimatorState state = machine.AddState(attack.Trigger);
            state.motion = Copy(attack.Clip, attack.Trigger, attack.Strike, false, attack.Travel, second: attack.SecondStrike);
            state.speed = attack.Speed;
            // Character.InAttack looks for this tag.
            state.tag = "attack";
            AnimatorStateTransition to = machine.AddAnyStateTransition(state);
            to.AddCondition(AnimatorConditionMode.If, 0f, attack.Trigger);
            to.duration = 0.1f;
            to.canTransitionToSelf = false;
            Return(state, movement, ground);
        }
        EditorUtility.SetDirty(controller);

        AnimatorController corpseController = AnimatorController.CreateAnimatorControllerAtPath($"{folder}/{boss.Key}_Corpse.controller");
        AnimatorState dying = corpseController.layers[0].stateMachine.AddState("Death");
        dying.motion = Copy(boss.Death, "Death", -2f, false);
        corpseController.layers[0].stateMachine.defaultState = dying;
        EditorUtility.SetDirty(corpseController);

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(boss.Model).OfType<Avatar>().FirstOrDefault();
        List<string> missing = new List<string>();
        string creature = SaveCreature(boss, material, avatar, controller, $"{folder}/AL_WorldBoss_{boss.Key}.prefab", missing);
        string corpse = SaveCorpse(boss, material, avatar, corpseController, $"{folder}/AL_WorldBoss_{boss.Key}_Corpse.prefab");
        return $"{boss.Key}: {Path.GetFileName(creature)}, {Path.GetFileName(corpse)}; clips {string.Join(", ", made.Select(c => $"{c.Key} {c.Value.length:0.00}s"))}" +
            (missing.Count > 0 ? $"; vanilla fields not found: {string.Join(", ", missing)}" : "");
    }

    // Back from a one-off clip to the movement it fits: flying or, for one that also lands, on the ground.
    private static void Return(AnimatorState from, AnimatorState movement, AnimatorState ground) {
        foreach ((AnimatorState to, AnimatorConditionMode flying) in ground == null
                     ? new[] { (movement, AnimatorConditionMode.If) }
                     : new[] { (movement, AnimatorConditionMode.If), (ground, AnimatorConditionMode.IfNot) }) {
            AnimatorStateTransition back = from.AddTransition(to);
            back.hasExitTime = true;
            back.exitTime = 0.92f;
            back.duration = 0.12f;
            if (ground != null) { back.AddCondition(flying, 0f, "flying"); }
        }
    }

    private static void Switch(AnimatorState from, AnimatorState to, bool flying, float duration) {
        AnimatorStateTransition change = from.AddTransition(to);
        change.hasExitTime = false;
        change.duration = duration;
        change.AddCondition(flying ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "flying");
    }

    // A clip of its own beside the boss, so its events and loop can be set: the forge's events (for its own receiver)
    // are dropped, and an attack gets the game's OnAttackTrigger where the blow lands.
    private static AnimationClip CopyClip(Boss boss, Clip clip, string path, float strike, float second, bool loop, float travel, bool steps) {
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(clip.Model).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        AnimationClip source = clip.Take == null ? clips.FirstOrDefault() : clips.FirstOrDefault(c => c.name == clip.Take);
        if (source == null) { throw new Exception($"{boss.Key}: no clip {clip.Take ?? "(any)"} in {clip.Model}; it has {string.Join(", ", clips.Select(c => c.name))}"); }
        float hit = strike;
        if (strike < -1.5f) {
            hit = -1f;
        } else if (strike < 0f) {
            AnimationEvent forgeHit = AnimationUtility.GetAnimationEvents(source).FirstOrDefault(e => e.stringParameter == "hit");
            if (forgeHit == null) { throw new Exception($"{boss.Key}: {source.name} has no hit event to strike on"); }
            hit = forgeHit.time / source.length;
        }
        AnimationClip copy = Object.Instantiate(source);
        copy.name = Path.GetFileNameWithoutExtension(path);
        AnimationUtility.SetAnimationEvents(copy, new[] { hit, second }.Where(t => t >= 0f)
            .Select(t => new AnimationEvent { functionName = "OnAttackTrigger", time = t * copy.length }).ToArray());
        if (travel > 0f && !Mathf.Approximately(travel, 1f)) { StretchTravel(boss, copy, travel); }
        if (!boss.Humanoid && AssetImporter.GetAtPath(clip.Model) is ModelImporter model && !string.IsNullOrEmpty(model.motionNodeName)
            && model.clipAnimations.FirstOrDefault(c => c.name == source.name) is ModelImporterClipAnimation imported && !imported.lockRootPositionXZ) {
            TravelByMotion(copy, model.motionNodeName);
        }
        AnimationCurve stepCurve = steps ? StepCurve(boss, source) : null;
        if (stepCurve != null) { AnimationUtility.SetEditorCurve(copy, EditorCurveBinding.FloatCurve("", typeof(Animator), "footstep"), stepCurve); }
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
        settings.loopTime = loop;
        if (travel == 0f) { settings.loopBlendPositionXZ = true; }
        AnimationUtility.SetAnimationClipSettings(copy, settings);
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(copy, path);
        return copy;
    }

    // The forge's root bone lies turned inside its armature, and Unity's generic root motion does not allow for it: a
    // leap's travel stayed in the pose, so the body bounded ahead of the creature and snapped back after, while the
    // motion Unity reported pointed straight up. Here the travel across the ground is taken out of the root bone's
    // pose and given to the clip's motion as it is, unturned, which the game then moves the creature by.
    private static void TravelByMotion(AnimationClip clip, string node) {
        string parent = node.Contains("/") ? node.Substring(0, node.LastIndexOf('/')) : "";
        EditorCurveBinding Bone(string path, string property) => EditorCurveBinding.FloatCurve(path, typeof(Transform), property);
        EditorCurveBinding Motion(string property) => EditorCurveBinding.FloatCurve("", typeof(Animator), property);
        AnimationCurve[] position = "xyz".Select(a => AnimationUtility.GetEditorCurve(clip, Bone(node, $"m_LocalPosition.{a}"))).ToArray();
        if (position.Any(c => c == null)) { throw new Exception($"{clip.name} has no position curves on its motion node {node}"); }
        float[] turn = "xyzw".Select(a => AnimationUtility.GetEditorCurve(clip, Bone(parent, $"m_LocalRotation.{a}"))?.Evaluate(0f) ?? (a == 'w' ? 1f : 0f)).ToArray();
        Quaternion frame = new Quaternion(turn[0], turn[1], turn[2], turn[3]);
        Vector3 Local(float t) => new Vector3(position[0].Evaluate(t), position[1].Evaluate(t), position[2].Evaluate(t));
        Vector3 start = frame * Local(0f);
        AnimationCurve[] pose = { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
        AnimationCurve[] motion = { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
        int frames = Mathf.Max(1, Mathf.RoundToInt(clip.length * clip.frameRate));
        for (int f = 0; f <= frames; f++) {
            float t = clip.length * f / frames;
            Vector3 travel = frame * Local(t) - start;
            travel.y = 0f;
            Vector3 kept = Local(t) - Quaternion.Inverse(frame) * travel;
            for (int a = 0; a < 3; a++) {
                pose[a].AddKey(new Keyframe(t, kept[a]));
                motion[a].AddKey(new Keyframe(t, travel[a]));
            }
        }
        for (int a = 0; a < 3; a++) {
            foreach (AnimationCurve curve in new[] { pose[a], motion[a] }) {
                for (int k = 0; k < curve.length; k++) {
                    AnimationUtility.SetKeyLeftTangentMode(curve, k, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, k, AnimationUtility.TangentMode.Linear);
                }
            }
            AnimationUtility.SetEditorCurve(clip, Bone(node, $"m_LocalPosition.{"xyz"[a]}"), pose[a]);
            AnimationUtility.SetEditorCurve(clip, Motion($"MotionT.{"xyz"[a]}"), motion[a]);
        }
        foreach ((string axis, float value) in new[] { ("x", 0f), ("y", 0f), ("z", 0f), ("w", 1f) }) {
            AnimationUtility.SetEditorCurve(clip, Motion($"MotionQ.{axis}"), AnimationCurve.Constant(0f, clip.length, value));
        }
    }

    // Scales a humanoid clip's root travel about where it starts, so root motion carries the creature that much farther.
    private static void StretchTravel(Boss boss, AnimationClip clip, float scale) {
        EditorCurveBinding[] travel = AnimationUtility.GetCurveBindings(clip)
            .Where(b => b.type == typeof(Animator) && (b.propertyName == "RootT.x" || b.propertyName == "RootT.z")).ToArray();
        if (travel.Length == 0) { throw new Exception($"{boss.Key}: {clip.name} has no humanoid root travel to stretch"); }
        foreach (EditorCurveBinding binding in travel) {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            Keyframe[] keys = curve.keys;
            float start = keys[0].value;
            for (int i = 0; i < keys.Length; i++) {
                keys[i].value = start + (keys[i].value - start) * scale;
                keys[i].inTangent *= scale;
                keys[i].outTangent *= scale;
            }
            curve.keys = keys;
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }
    }

    // +1 from the left foot's plant to the right's and -1 from the right's to the left's, since FootStep steps at each
    // change of sign. A foot plants as it drops to within a fifth of its lowest point; a clip whose feet stay down (an
    // idle) gets none.
    private static AnimationCurve StepCurve(Boss boss, AnimationClip clip) {
        GameObject body = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(boss.Model));
        try {
            Animator animator = body.GetComponent<Animator>();
            Transform[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            int samples = Mathf.CeilToInt(clip.length * 60f);
            float[,] height = new float[2, samples + 1];
            AnimationMode.StartAnimationMode();
            try {
                for (int i = 0; i <= samples; i++) {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(body, clip, clip.length * i / samples);
                    AnimationMode.EndSampling();
                    for (int f = 0; f < 2; f++) { height[f, i] = body.transform.InverseTransformPoint(feet[f].position).y; }
                }
            } finally {
                AnimationMode.StopAnimationMode();
            }
            float[] plants = new float[2];
            for (int f = 0; f < 2; f++) {
                float low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i <= samples; i++) {
                    low = Mathf.Min(low, height[f, i]);
                    high = Mathf.Max(high, height[f, i]);
                }
                if (high - low < 0.05f) { return null; }
                float line = low + 0.2f * (high - low);
                plants[f] = -1f;
                for (int i = 1; i <= samples && plants[f] < 0f; i++) {
                    if (height[f, i - 1] > line && height[f, i] <= line) { plants[f] = clip.length * i / samples; }
                }
                if (plants[f] < 0f) { return null; }
            }
            (float time, float sign)[] changes = new[] { (plants[0], 1f), (plants[1], -1f) }.OrderBy(c => c.Item1).ToArray();
            // It loops, so the sign of the clip's last plant holds from its start to its first.
            AnimationCurve curve = new AnimationCurve(new Keyframe(0f, changes[1].sign));
            foreach ((float time, float sign) in changes) { curve.AddKey(new Keyframe(time, sign)); }
            curve.AddKey(new Keyframe(clip.length, changes[1].sign));
            for (int i = 0; i < curve.length; i++) {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
            }
            return curve;
        } finally {
            Object.DestroyImmediate(body);
        }
    }

    // The mod moves the body to the game's creature shader at load; this material carries its textures.
    private static Material BodyMaterial(Boss boss, string folder) {
        string[] textures = AssetDatabase.IsValidFolder(boss.Textures) ? AssetDatabase.FindAssets("t:Texture2D", new[] { boss.Textures }).Select(AssetDatabase.GUIDToAssetPath).ToArray() : new string[0];
        string albedo = textures.FirstOrDefault(t => t.EndsWith("_BaseColor.png"));
        string normal = textures.FirstOrDefault(t => t.EndsWith("_Normal.png"));
        if (albedo == null) { throw new Exception($"{boss.Key}: no base colour texture in {boss.Textures}"); }
        string path = $"{folder}/{boss.Key}_Body.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
        material.SetFloat("_Glossiness", 0.1f);
        if (normal != null) {
            // A normal map imported as a colour texture is packed as colour, and the game reads it as nonsense.
            TextureImporter bumps = (TextureImporter)AssetImporter.GetAtPath(normal);
            if (bumps.textureType != TextureImporterType.NormalMap) {
                bumps.textureType = TextureImporterType.NormalMap;
                bumps.SaveAndReimport();
            }
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
            material.EnableKeyword("_NORMALMAP");
        }
        if (boss.Glow != null) {
            TextureImporter glow = (TextureImporter)AssetImporter.GetAtPath(boss.Glow);
            if (glow.sRGBTexture) {
                glow.sRGBTexture = false;
                glow.SaveAndReimport();
            }
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(boss.Glow));
            material.SetColor("_EmissionColor", Color.white);
            material.EnableKeyword("_EMISSION");
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    // The model, unpacked, with the boss's material, an Animator on its controller, and nothing of AssetForge's.
    private static GameObject Body(Boss boss, Material material, Avatar avatar, RuntimeAnimatorController controller) {
        GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(boss.Model));
        PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        body.transform.position = Vector3.zero;
        foreach (MonoBehaviour script in body.GetComponentsInChildren<MonoBehaviour>(true)) { Object.DestroyImmediate(script); }
        foreach (Collider collider in body.GetComponentsInChildren<Collider>(true)) { Object.DestroyImmediate(collider); }
        foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>(true)) {
            renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
        }
        Animator animator = body.GetComponent<Animator>() ?? body.AddComponent<Animator>();
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = boss.RootMotion;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        return body;
    }

    private static Transform Bone(GameObject body, string name) {
        return body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name) ?? throw new Exception($"{body.name} has no bone {name}");
    }

    private static string SaveCreature(Boss boss, Material material, Avatar avatar, RuntimeAnimatorController controller, string path, List<string> missing) {
        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path)) { layer = CharacterLayer };
        try {
            root.transform.localScale = Vector3.one * boss.Scale;
            GameObject body = Body(boss, material, avatar, controller);
            body.name = "Visual";
            body.transform.SetParent(root.transform, false);
            Transform head = Bone(body, boss.EyeBone);
            GameObject eye = new GameObject("EyePos") { layer = CharacterLayer };
            if (boss.EyeOverBody) {
                eye.transform.SetParent(root.transform, false);
                eye.transform.position = new Vector3(root.transform.position.x, head.position.y, root.transform.position.z);
            } else {
                eye.transform.SetParent(head, false);
                eye.transform.position = head.position + Vector3.forward * 0.05f;
            }
            foreach ((string bone, Color color, float range, float intensity) in boss.Lights) {
                Light light = new GameObject("Glow").AddComponent<Light>();
                light.transform.SetParent(Bone(body, bone), false);
                light.type = LightType.Point;
                light.color = color;
                light.range = range;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
            }
            SerializedObject animEvent = Game(body, "CharacterAnimEvent");
            animEvent.FindProperty("m_headRotation").boolValue = boss.Humanoid;
            animEvent.ApplyModifiedPropertiesWithoutUndo();

            Rigidbody rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.mass = boss.Mass;
            rigidbody.useGravity = boss.Gravity;
            rigidbody.constraints = boss.Constraints;
            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = boss.Radius;
            capsule.height = boss.Height;
            capsule.center = new Vector3(0f, boss.Height * 0.5f, 0f);
            capsule.sharedMaterial = CharacterMaterial();

            Dictionary<string, SerializedObject> components = new Dictionary<string, SerializedObject>();
            foreach (string type in new[] { "ZNetView", "ZSyncTransform", "ZSyncAnimation", "Humanoid", "MonsterAI", "CharacterDrop" }) {
                components[type] = Game(root, type);
            }
            foreach ((string component, string field, string value) in VanillaSettings(boss.Vanilla)) {
                if (!components.TryGetValue(component, out SerializedObject so)) { continue; }
                if (!Set(so, field, value)) { missing.Add($"{component}.{field}"); }
            }
            SerializedObject humanoid = components["Humanoid"];
            humanoid.FindProperty("m_name").stringValue = $"$al_worldboss_{boss.Key.ToLowerInvariant()}";
            humanoid.FindProperty("m_boss").boolValue = true;
            humanoid.FindProperty("m_defeatSetGlobalKey").stringValue = "";
            humanoid.FindProperty("m_eye").objectReferenceValue = eye.transform;
            foreach (SerializedObject so in components.Values) { so.ApplyModifiedPropertiesWithoutUndo(); }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        } finally {
            Object.DestroyImmediate(root);
        }
        Label(path);
        return path;
    }

    private static string SaveCorpse(Boss boss, Material material, Avatar avatar, RuntimeAnimatorController controller, string path) {
        GameObject root = Body(boss, material, avatar, controller);
        try {
            root.name = Path.GetFileNameWithoutExtension(path);
            // The game's ragdolls are effects: they collide with the world and no one walks into them.
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = EffectLayer; }
            SerializedObject timed = Game(root, "TimedDestruction");
            timed.FindProperty("m_timeout").floatValue = 10f;
            timed.FindProperty("m_triggerOnAwake").boolValue = true;
            timed.ApplyModifiedPropertiesWithoutUndo();
            if (boss.Falls) {
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.mass = 50f;
                body.angularDamping = 2f;
                body.constraints = RigidbodyConstraints.FreezeRotation;
                SphereCollider shape = root.AddComponent<SphereCollider>();
                shape.center = new Vector3(0f, boss.Height * 0.5f, 0f);
                shape.radius = boss.Radius;
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        } finally {
            Object.DestroyImmediate(root);
        }
        Label(path);
        return path;
    }

    private static void Label(string path) {
        AssetImporter importer = AssetImporter.GetAtPath(path);
        importer.assetBundleName = Bundle;
        importer.SaveAndReimport();
    }

    // A game component by its class name, as a SerializedObject to set.
    private static SerializedObject Game(GameObject target, string type) {
        Type found = Type.GetType($"{type}, assembly_valheim") ?? throw new Exception($"{type} is not loaded: is assembly_valheim.dll in Assets/Assemblies?");
        return new SerializedObject(target.AddComponent(found));
    }

    // The game's characters glide along walls and each other.
    private static PhysicsMaterial CharacterMaterial() {
        string path = $"{Root}/charactermat.physicMaterial";
        PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (material != null) { return material; }
        material = new PhysicsMaterial("charactermat") {
            dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
        };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static IEnumerable<(string component, string field, string value)> VanillaSettings(string creature) {
        foreach (string line in File.ReadAllLines(Settings)) {
            if (line.StartsWith("#") || line.Trim().Length == 0) { continue; }
            string[] parts = line.Split('\t');
            if (parts.Length == 4 && parts[0] == creature) { yield return (parts[1], parts[2], parts[3]); }
        }
    }

    private static bool Set(SerializedObject so, string field, string value) {
        SerializedProperty property = so.FindProperty(field);
        if (property == null) { return false; }
        if (value.StartsWith("{")) {
            string[] effects = value.Trim('{', '}').Split('|');
            property.arraySize = effects.Length;
            for (int i = 0; i < effects.Length; i++) {
                string[] e = effects[i].Split(':');
                SerializedProperty data = property.GetArrayElementAtIndex(i);
                data.FindPropertyRelative("m_prefab").objectReferenceValue = Mock(e[0]);
                string[] names = { "m_enabled", "m_variant", "m_attach", "m_follow", "m_inheritParentRotation", "m_inheritParentScale", "m_multiplyParentVisualScale", "m_randomRotation", "m_scale" };
                for (int n = 0; n < names.Length; n++) { SetScalar(data.FindPropertyRelative(names[n]), e[n + 1]); }
            }
            return true;
        }
        if (value.StartsWith("[")) {
            string[] items = value.Trim('[', ']').Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (!property.isArray) { return false; }
            property.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) { property.GetArrayElementAtIndex(i).stringValue = items[i]; }
            return true;
        }
        return SetScalar(property, value);
    }

    private static bool SetScalar(SerializedProperty property, string value) {
        if (property == null) { return false; }
        switch (property.propertyType) {
            case SerializedPropertyType.Float: property.floatValue = float.Parse(value, CultureInfo.InvariantCulture); return true;
            case SerializedPropertyType.Integer:
            case SerializedPropertyType.Enum: property.intValue = int.Parse(value, CultureInfo.InvariantCulture); return true;
            case SerializedPropertyType.Boolean: property.boolValue = value == "1"; return true;
            case SerializedPropertyType.String: property.stringValue = value; return true;
            default: return false;
        }
    }

    // Jotunn replaces a reference to a JVLmock_<name> object with the game's own <name> when the mod registers the
    // creature, so the bundle carries no copy of the game's effects.
    private static GameObject Mock(string name) {
        string path = $"{Mocks}/JVLmock_{name}.prefab";
        GameObject mock = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (mock != null) { return mock; }
        Directory.CreateDirectory(Mocks);
        GameObject made = new GameObject($"JVLmock_{name}");
        try {
            return PrefabUtility.SaveAsPrefabAsset(made, path);
        } finally {
            Object.DestroyImmediate(made);
        }
    }
}

// Import settings for the clips and models the bosses are built from, applied whenever they import.
public class BossModelImport : AssetPostprocessor {
    private const string Mixamo = "Assets/AesirLineage/Ragnarok/Animations/Mixamo/";
    private const string Bat = "Assets/AesirLineage/Ragnarok/Bosses/Hraesvelgr/Hraesvelgr.fbx";
    private const string Modgud = "Assets/AesirLineage/Ragnarok/Bosses/Modgud/Modgud.fbx";
    private const string Dragon = "Assets/AesirLineage/Ragnarok/Bosses/Nidhogg/Nidhogg.fbx";
    private const string Serpent = "Assets/AesirLineage/Ragnarok/Bosses/Jormungandr/Jormungandr.fbx";
    private const string Wolf = "Assets/AesirLineage/Ragnarok/Bosses/Fenrir/Fenrir.fbx";
    private const string Boar = "Assets/AesirLineage/Ragnarok/Bosses/Saehrimnir/Saehrimnir.fbx";
    private const string Rooster = "Assets/AesirLineage/Ragnarok/Bosses/Fjalarr/Fjalarr.fbx";
    private static readonly string[] Loops = { "Hover", "Fly", "Idle", "Walk", "Trot", "Run", "Slither", "Coiled" };

    // The AssetForge creatures on the ground, each with one attack that travels.
    private bool Walker => assetPath == Dragon || assetPath == Serpent || assetPath == Wolf || assetPath == Boar || assetPath == Rooster;
    private string Travels => assetPath == Serpent ? "Constrict" : assetPath == Boar ? "Charge" : assetPath == Rooster ? "Leap" : "Lunge";
    private bool FromBlender => assetPath == Bat || assetPath == Modgud || Walker;
    private bool Ours => assetPath.StartsWith(Mixamo) || FromBlender;

    private void OnPreprocessModel() {
        ModelImporter importer = (ModelImporter)assetImporter;
        // Flames attached to a boss emit from its skinned mesh, which the player can only read if it is kept readable.
        if (assetPath.StartsWith("Assets/AssetForge/") || FromBlender) { importer.isReadable = true; }
        if (!Ours) { return; }
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = true;
        importer.animationType = assetPath == Bat || Walker ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.autoGenerateAvatarMappingIfUnspecified = true;
        // The travel is on the root bone; the animate scripts name each armature after its model.
        if (Walker) { importer.motionNodeName = $"{Path.GetFileNameWithoutExtension(assetPath)}/root"; }
    }

    private void OnPreprocessAnimation() {
        if (!Ours) { return; }
        ModelImporter importer = (ModelImporter)assetImporter;
        // The rest-pose take is only there to give Unity the model's T-pose.
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations.Where(c => !c.takeName.EndsWith("_TPose")).ToArray();
        foreach (ModelImporterClipAnimation clip in clips) {
            if (FromBlender) {
                // Blender writes takes as "<armature>|<action>".
                clip.name = clip.takeName.Substring(clip.takeName.IndexOf('|') + 1);
                clip.loopTime = Loops.Contains(clip.name);
                if (Walker) {
                    // Turning and height stay in the pose; only the attack that travels moves the creature.
                    clip.lockRootRotation = clip.lockRootHeightY = true;
                    clip.lockRootPositionXZ = clip.name != Travels;
                    clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                }
                if (assetPath == Modgud) {
                    // In place, as AssetForge makes them: the hips' sway stays in the pose.
                    clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                    clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
                }
            } else {
                // Turning and height stay in the pose; travel goes to root motion, which the game's animators drop,
                // so a leaping attack leaps in place.
                clip.lockRootRotation = clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = false;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = true;
                clip.loopTime = false;
            }
        }
        importer.clipAnimations = clips;
    }
}
