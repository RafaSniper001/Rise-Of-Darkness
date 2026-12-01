using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// animação de dano de todos os personagens e animação de morte dos robôs.
// A de dano é uma animação própria (curvas de músculos do Humanoid), numa camada aditiva:
// o tronco e a cabeça dão um tranco para trás sem parar o que o personagem está fazendo.
// A de morte dos robôs reaproveita a mesma do player e do boss (retarget Humanoid).
// Menu: Tools > Characters > Setup Damage Animations
public static class DamageAnimSetup
{
    const string HitClipPath = "Assets/Characters/Hit.anim";
    const string FlashPath = "Assets/Materials/DanoFlash.mat";
    const string MaskPath = "Assets/Characters/Hit.mask";
    const string DeathClipPath = "Assets/Characters/Mage/Animations/Two Handed Sword Death.fbx";
    const string PlayerControllerPath = "Assets/Characters/Mage/Player.controller";
    const string RobotControllerPath = "Assets/Characters/Robot/Robot.controller";
    // velocidade da morte do robô e tempo que o corpo fica no chão antes de sumir
    const float RobotDeathSpeed = 1.3f;
    const float RobotDeathLinger = 0.8f;

    static readonly string[] Prefabs =
    {
        "Assets/Objects/Player.prefab",
        "Assets/Objects/Enemy.prefab",
        "Assets/Objects/Enemy 1.prefab",
        "Assets/Objects/Enemy 2.prefab",
        "Assets/Objects/Enemy 4.prefab", // boss
    };

    [MenuItem("Tools/Characters/Setup Damage Animations")]
    public static void Run()
    {
        AddHitLayer(AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerControllerPath));

        var robot = AssetDatabase.LoadAssetAtPath<AnimatorController>(RobotControllerPath);
        AddHitLayer(robot);
        AddRobotDeath(robot);

        var flash = FlashMaterial();
        float robotDeath = DeathClip().length / RobotDeathSpeed + RobotDeathLinger;

        foreach (var path in Prefabs)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var visual = root.transform.Find("Visual").gameObject;

                var reaction = visual.GetComponent<HitReaction>();
                if (reaction == null) reaction = visual.AddComponent<HitReaction>();
                reaction.animator = visual.GetComponent<Animator>();
                reaction.flashMaterial = flash;

                var enemy = visual.GetComponent<EnemyAnimator>();
                if (enemy != null) enemy.deathDuration = robotDeath;

                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[DamageAnimSetup] {path} pronto");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
    }

    // camada aditiva "Hit": Empty -> Hit a cada dano (recomeça se levar outro) -> Empty
    public static void AddHitLayer(AnimatorController c)
    {
        if (c.layers.Any(l => l.name == HitReaction.LayerName))
            return;

        c.AddParameter(HitReaction.TriggerName, AnimatorControllerParameterType.Trigger);
        c.AddLayer(HitReaction.LayerName);

        var layers = c.layers;
        int index = layers.Length - 1;
        layers[index].avatarMask = HitMask();
        layers[index].defaultWeight = 1f;
        layers[index].blendingMode = AnimatorLayerBlendingMode.Additive;
        // robôs: com o IK também nesta camada as mãos continuam na arma durante o tranco
        layers[index].iKPass = layers[0].iKPass;
        c.layers = layers;

        var sm = c.layers[index].stateMachine;
        var empty = sm.AddState("Empty", new Vector3(300, 0));
        sm.defaultState = empty;
        var hit = sm.AddState("Hit", new Vector3(300, 120));
        hit.motion = HitClip();

        var enter = sm.AddAnyStateTransition(hit);
        enter.AddCondition(AnimatorConditionMode.If, 0, HitReaction.TriggerName);
        enter.canTransitionToSelf = true;
        enter.hasExitTime = false;
        enter.duration = 0.04f;

        var leave = hit.AddTransition(empty);
        leave.hasExitTime = true;
        leave.exitTime = 0.95f;
        leave.duration = 0.05f;

        EditorUtility.SetDirty(c);
    }

    public static void AddRobotDeath(AnimatorController c)
    {
        var sm = c.layers[0].stateMachine;
        if (sm.states.Any(s => s.state.name == "Death"))
            return;

        c.AddParameter("Dead", AnimatorControllerParameterType.Bool);

        var death = sm.AddState("Death", new Vector3(300, 140));
        death.motion = DeathClip();
        death.speed = RobotDeathSpeed;

        var toDeath = sm.AddAnyStateTransition(death);
        toDeath.AddCondition(AnimatorConditionMode.If, 0, "Dead");
        toDeath.canTransitionToSelf = false;
        toDeath.hasExitTime = false;
        toDeath.duration = 0.15f;

        EditorUtility.SetDirty(c);
    }

    static AnimationClip DeathClip()
    {
        return AssetDatabase.LoadAllAssetsAtPath(DeathClipPath)
            .OfType<AnimationClip>()
            .First(a => !a.name.StartsWith("__preview"));
    }

    // tranco de 0,35 s. O primeiro quadro é neutro: é a referência da camada aditiva
    static AnimationClip HitClip()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(HitClipPath);
        if (clip != null)
            return clip;

        clip = new AnimationClip { name = "Hit", frameRate = 60f };

        Muscle(clip, "Spine Front-Back", 0.35f);
        Muscle(clip, "Chest Front-Back", 0.35f);
        Muscle(clip, "UpperChest Front-Back", 0.3f);
        Muscle(clip, "Neck Nod Down-Up", 0.3f);
        Muscle(clip, "Head Nod Down-Up", 0.4f);
        Muscle(clip, "Chest Twist Left-Right", 0.25f);

        AssetDatabase.CreateAsset(clip, HitClipPath);
        return clip;
    }

    // só tronco e cabeça: pernas, braços (arma, sabre e golpes) seguem como estavam
    static AvatarMask HitMask()
    {
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
        if (mask != null)
            return mask;

        mask = new AvatarMask();
        for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
            mask.SetHumanoidBodyPartActive(part,
                part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head);

        AssetDatabase.CreateAsset(mask, MaskPath);
        return mask;
    }

    static void Muscle(AnimationClip clip, string muscle, float peak)
    {
        var curve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.07f, peak),
            new Keyframe(0.18f, -peak * 0.2f),
            new Keyframe(0.35f, 0f));

        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve("", typeof(Animator), muscle),
            curve);
    }

    static Material FlashMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(FlashPath);
        if (material != null)
            return material;

        // Lit com emissão: o vermelho aparece até no robô preto sem virar uma mancha chapada
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", new Color(0.85f, 0.25f, 0.2f));
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        material.SetColor("_EmissionColor", new Color(0.45f, 0.03f, 0.02f));

        AssetDatabase.CreateAsset(material, FlashPath);
        return material;
    }
}
