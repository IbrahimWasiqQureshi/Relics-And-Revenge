using System.IO;
using Unity.AI.Navigation;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================
// BossRLFightSceneBuilder  =  menu:  Tools > Boss RL > Build fight scene
//
// Builds a NEW scene where YOU (the real Player) fight the AI boss with the
// trained brain. It does not touch any of your other scenes.
//
// Scene = floor + NavMesh + your Player prefab + your camera prefabs
//         + Boss 1 RL with the trained model (Inference Only, no Python).
// =====================================================================

public static class BossRLFightSceneBuilder
{
    private const string BossPrefabPath = "Assets/Characters and Animations/Boss 1 RL/Boss 1 RL.prefab";
    private const string PlayerPrefabPath = "Assets/Project/Prefabs/player/Player.prefab";
    private const string MainCameraPrefabPath = "Assets/Project/Prefabs/player/MainCamera.prefab";
    private const string FollowCameraPrefabPath = "Assets/Project/Prefabs/player/PlayerFollowCamera.prefab";
    private const string PlayerHudPrefabPath = "Assets/Project/Prefabs/player/HUD.prefab";
    private const string ModelPath = "Assets/AI enemy essentials/RL/Models/BossRL_boss1_v6.onnx";
    private const string ScenePath = "Assets/AI enemy essentials/Training/Scenes/BossRL_PlayerFight.unity";

    private const string BehaviorName = "BossRL";

    // Training used 100. A real player hits differently, so the boss gets more health here.
    private const int BossHealth = 300;


    [MenuItem("Tools/Boss RL/Build fight scene (you vs Boss 1 v6)")]
    public static void Build()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling)
        {
            Debug.LogError("BossRLFightSceneBuilder: stop Play mode and wait for compiling to finish first.");
            return;
        }

        if (SceneManager.GetActiveScene().isDirty)
        {
            Debug.LogError("BossRLFightSceneBuilder: your open scene has unsaved changes. Save it first, then run this again.");
            return;
        }

        GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        GameObject mainCameraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MainCameraPrefabPath);
        GameObject followCameraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FollowCameraPrefabPath);
        Object model = AssetDatabase.LoadAssetAtPath<Object>(ModelPath);

        if (bossPrefab == null || playerPrefab == null || mainCameraPrefab == null || followCameraPrefab == null || model == null)
        {
            Debug.LogError("BossRLFightSceneBuilder: something is missing. boss=" + (bossPrefab != null) +
                           " player=" + (playerPrefab != null) + " mainCamera=" + (mainCameraPrefab != null) +
                           " followCamera=" + (followCameraPrefab != null) + " model=" + (model != null));
            return;
        }

        EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // the loaded assets can be unloaded by opening the new scene: load them again
        bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
        playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        mainCameraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MainCameraPrefabPath);
        followCameraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FollowCameraPrefabPath);
        model = AssetDatabase.LoadAssetAtPath<Object>(ModelPath);


        // ---- light ----
        GameObject lightObject = new GameObject("Directional Light");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);


        // ---- floor + NavMesh (built BEFORE the fighters) ----
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.position = new Vector3(0f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(60f, 1f, 60f);

        GameObject surfaceObject = new GameObject("NavMesh Surface");
        NavMeshSurface surface = surfaceObject.AddComponent<NavMeshSurface>();
        surface.BuildNavMesh();

        if (surface.navMeshData != null)
        {
            string navPath = ScenePath.Replace(".unity", "_NavMesh.asset");

            AssetDatabase.DeleteAsset(navPath);

            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            EditorUtility.SetDirty(surface);
        }
        else
        {
            Debug.LogError("BossRLFightSceneBuilder: the NavMesh could not be built.");
        }


        // ---- you (the real Player) + your camera ----
        GameObject mainCamera = (GameObject)PrefabUtility.InstantiatePrefab(mainCameraPrefab);

        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        player.transform.SetPositionAndRotation(new Vector3(0f, 0f, -8f), Quaternion.identity);
        player.tag = "Player";

        // lets the AI boss read what you are doing (attack, block, dodge)
        if (player.GetComponent<PlayerCombatantAdapter>() == null)
            player.AddComponent<PlayerCombatantAdapter>();

        // your Player needs its health bar from the HUD, or PlayerHealth throws an error in Start
        GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHudPrefabPath);

        if (hudPrefab != null)
        {
            GameObject playerHud = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab);

            HealthBarUI healthBarUi = playerHud.GetComponentInChildren<HealthBarUI>(true);

            PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();

            if (healthBarUi != null && playerHealth != null)
            {
                SerializedObject playerHealthSo = new SerializedObject(playerHealth);
                playerHealthSo.FindProperty("healthBar").objectReferenceValue = healthBarUi;
                playerHealthSo.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("BossRLFightSceneBuilder: no HealthBarUI found in the HUD prefab. Assign the Player's Health Bar by hand.");
            }
        }
        else
        {
            Debug.LogWarning("BossRLFightSceneBuilder: player HUD prefab not found: " + PlayerHudPrefabPath);
        }

        GameObject followCamera = (GameObject)PrefabUtility.InstantiatePrefab(followCameraPrefab);

        Transform cameraRoot = player.transform.Find("PlayerCameraRoot");

        if (cameraRoot != null)
            SetCameraFollow(followCamera, cameraRoot);
        else
            Debug.LogWarning("BossRLFightSceneBuilder: PlayerCameraRoot not found on the Player. Set the follow camera target by hand.");


        // ---- the boss with the trained brain ----
        GameObject boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
        boss.transform.SetPositionAndRotation(new Vector3(0f, 0f, 8f), Quaternion.LookRotation(Vector3.back));

        Animator animator = boss.GetComponent<Animator>();

        if (animator != null)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        BossRLAgent agent = boss.AddComponent<BossRLAgent>();

        // the v4 brain was trained with the flexible rules: it may hold back, back away and strafe
        SerializedObject agentSo = new SerializedObject(agent);
        agentSo.FindProperty("tactics").enumValueIndex = (int)BossTactics.Flexible;
        agentSo.FindProperty("allowStrafe").boolValue = true;
        agentSo.FindProperty("useDodge").boolValue = true;

        // flight recorder: shows what the boss sees and chooses (remove it for the real game)
        new GameObject("Boss AI Recorder").AddComponent<BossRLDebugRecorder>();
        agentSo.ApplyModifiedPropertiesWithoutUndo();

        BehaviorParameters behavior = boss.GetComponent<BehaviorParameters>();

        if (behavior == null)
            behavior = boss.AddComponent<BehaviorParameters>();

        behavior.BehaviorName = BehaviorName;
        behavior.BrainParameters.VectorObservationSize = BossRLAgent.ObservationCountWithDodge;
        behavior.BrainParameters.NumStackedVectorObservations = 1;
        behavior.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(BossRLAgent.MoveChoices, BossRLAgent.CombatChoicesWithDodge);

        SerializedObject behaviorSo = new SerializedObject(behavior);
        behaviorSo.FindProperty("m_Model").objectReferenceValue = model;
        behaviorSo.ApplyModifiedPropertiesWithoutUndo();

        behavior.BehaviorType = BehaviorType.InferenceOnly;

        // always take the BEST action, never a random draw: this is what removes the "random" feeling
        behavior.DeterministicInference = true;

        DecisionRequester requester = boss.AddComponent<DecisionRequester>();
        requester.DecisionPeriod = 5;
        requester.TakeActionsBetweenDecisions = false;

        PlayerCombatAnalyzer analyzer = boss.AddComponent<PlayerCombatAnalyzer>();
        SetBool(analyzer, "showDebug", false);

        BossHealthRL bossHealth = boss.GetComponent<BossHealthRL>();

        if (bossHealth != null)
        {
            SerializedObject healthSo = new SerializedObject(bossHealth);
            healthSo.FindProperty("maxHealth").intValue = BossHealth;

            // the world health bar is replaced by the simple bar of BossFightHud
            SerializedProperty bar = healthSo.FindProperty("healthBar");

            if (bar != null)
                bar.objectReferenceValue = null;

            healthSo.ApplyModifiedPropertiesWithoutUndo();
        }


        // ---- boss health bar on screen ----
        GameObject hudObject = new GameObject("Fight HUD");
        BossFightHud hud = hudObject.AddComponent<BossFightHud>();

        SerializedObject hudSo = new SerializedObject(hud);
        hudSo.FindProperty("bossHealth").objectReferenceValue = bossHealth;
        hudSo.ApplyModifiedPropertiesWithoutUndo();


        EditorSceneManager.SaveScene(scene, ScenePath);

        AssetDatabase.SaveAssets();

        Debug.Log("BossRLFightSceneBuilder: DONE. Fight scene saved: " + ScenePath + "  (main camera object: " + mainCamera.name + ")");
    }


    // ---------------------------------------------------------------
    // HELPERS
    // ---------------------------------------------------------------

    // Cinemachine 3: the target lives in "Target.TrackingTarget". Older versions: "m_Follow".
    private static void SetCameraFollow(GameObject followCamera, Transform target)
    {
        string[] paths = { "Target.TrackingTarget", "m_Follow" };

        foreach (Component component in followCamera.GetComponents<Component>())
        {
            if (component == null)
                continue;

            string typeName = component.GetType().Name;

            if (typeName != "CinemachineCamera" && typeName != "CinemachineVirtualCamera")
                continue;

            SerializedObject so = new SerializedObject(component);

            foreach (string path in paths)
            {
                SerializedProperty property = so.FindProperty(path);

                if (property == null)
                    continue;

                property.objectReferenceValue = target;

                so.ApplyModifiedPropertiesWithoutUndo();

                Debug.Log("BossRLFightSceneBuilder: camera follow target set (" + typeName + "." + path + ").");

                return;
            }
        }

        Debug.LogWarning("BossRLFightSceneBuilder: could not set the camera follow target. Drag Player > PlayerCameraRoot into the PlayerFollowCamera Tracking Target by hand.");
    }

    private static void SetBool(Object target, string field, bool value)
    {
        SerializedObject so = new SerializedObject(target);

        SerializedProperty property = so.FindProperty(field);

        if (property == null)
        {
            Debug.LogWarning("BossRLFightSceneBuilder: field not found: " + field);
            return;
        }

        property.boolValue = value;

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');

        EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
