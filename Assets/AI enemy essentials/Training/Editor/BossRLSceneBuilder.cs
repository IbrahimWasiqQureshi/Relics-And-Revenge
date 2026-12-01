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
// BossRLSceneBuilder  =  menu tool:  Tools > Boss RL
//
// Builds a training scene with N identical arenas for ANY boss prefab that
// has an IRLBossBody script (Boss 1 RL now, Boss 2 later: call Build with its prefab).
//
// Every arena = ground tile + boss + fake player + referee. Tiles are 20 m apart
// with NO floor between them, so a boss can never walk into another arena.
// All bosses share the behavior name, so they all train the SAME brain.
//
// It never touches your other scenes. If your open scene has unsaved changes
// it stops and asks you to save first.
// =====================================================================

public static class BossRLSceneBuilder
{
    private const string Boss1PrefabPath = "Assets/Characters and Animations/Boss 1 RL/Boss 1 RL.prefab";
    private const string Boss1RewardPath = "Assets/AI enemy essentials/RL/BossRewardSettings_Boss1.asset";
    private const string SceneFolder = "Assets/AI enemy essentials/Training/Scenes/";

    // Must match the name inside the trainer yaml file.
    private const string BehaviorName = "BossRL";

    // the trained brain copied from C:\ml\results\<run>\BossRL.onnx
    private const string TrainedModelPath = "Assets/AI enemy essentials/RL/Models/BossRL_boss1_v6.onnx";

    private const float ArenaSpacing = 50f;
    private const float GroundSize = 30f;
    private const float BossSpawnZ = -4f;
    private const float BotSpawnZ = 4f;

    // Early training: the fake player is easier to kill (3 clean hits). Raise to 100 later for a harder fight.
    private const int BotTrainingHealth = 60;


    [MenuItem("Tools/Boss RL/Build training scene (Boss 1 RL, 1 arena)")]
    public static void BuildBoss1Single()
    {
        Build(Boss1PrefabPath, SceneFolder + "BossRL_Training.unity", Boss1RewardPath, 1);
    }

    [MenuItem("Tools/Boss RL/Build training scene (Boss 1 RL, 16 arenas)")]
    public static void BuildBoss1x16()
    {
        Build(Boss1PrefabPath, SceneFolder + "BossRL_Training_x16.unity", Boss1RewardPath, 16);
    }

[MenuItem("Tools/Boss RL/Build training scene (Boss 1 RL, 16 arenas, WITH DODGE)")]
    public static void BuildBoss1x16Dodge()
    {
        Build(Boss1PrefabPath, SceneFolder + "BossRL_Training_x16_dodge.unity", Boss1RewardPath, 16, true);
    }


    [MenuItem("Tools/Boss RL/Smoke test ON (random actions + logs)")]
    public static void SmokeTestOn()
    {
        SetSmokeTest(true);
    }

    [MenuItem("Tools/Boss RL/Smoke test OFF (ready to train)")]
    public static void SmokeTestOff()
    {
        SetSmokeTest(false);
    }

[MenuItem("Tools/Boss RL/Use trained model (Boss 1 v6) - watch it fight")]
    public static void UseTrainedModel()
    {
        Object model = AssetDatabase.LoadAssetAtPath<Object>(TrainedModelPath);

        if (model == null)
        {
            Debug.LogError("BossRLSceneBuilder: trained model not found: " + TrainedModelPath);
            return;
        }

        BossRLAgent[] agents = Object.FindObjectsByType<BossRLAgent>(FindObjectsSortMode.None);

        BossTrainingArena[] arenas = Object.FindObjectsByType<BossTrainingArena>(FindObjectsSortMode.None);

        if (agents.Length == 0)
        {
            Debug.LogError("BossRLSceneBuilder: open the training scene first (no BossRLAgent found).");
            return;
        }

        foreach (BossRLAgent agent in agents)
        {
            BehaviorParameters behavior = agent.GetComponent<BehaviorParameters>();

            SerializedObject so = new SerializedObject(behavior);
            so.FindProperty("m_Model").objectReferenceValue = model;
            so.ApplyModifiedPropertiesWithoutUndo();

            behavior.BehaviorType = BehaviorType.InferenceOnly;

            behavior.DeterministicInference = true;

            EditorUtility.SetDirty(behavior);

            SetBool(agent, "randomHeuristic", false);
        }

        // one arena: print a line per fight in the Console. Many arenas: only the box.
        foreach (BossTrainingArena arena in arenas)
            SetBool(arena, "logEpisodes", agents.Length == 1);

        Scene scene = agents[0].gameObject.scene;

        EditorSceneManager.MarkSceneDirty(scene);

        EditorSceneManager.SaveScene(scene);

        Debug.Log("BossRLSceneBuilder: trained model set on " + agents.Length + " boss(es), Behavior Type = Inference Only (scene saved).");
    }



    // ---------------------------------------------------------------
    // BUILD
    // ---------------------------------------------------------------

    public static void Build(string bossPrefabPath, string scenePath, string rewardPath, int arenaCount, bool useDodge = false)
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling)
        {
            Debug.LogError("BossRLSceneBuilder: stop Play mode and wait for compiling to finish first.");
            return;
        }

        if (SceneManager.GetActiveScene().isDirty)
        {
            Debug.LogError("BossRLSceneBuilder: your open scene has unsaved changes. Save it first, then run this again.");
            return;
        }

        GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(bossPrefabPath);

        if (bossPrefab == null)
        {
            Debug.LogError("BossRLSceneBuilder: boss prefab not found: " + bossPrefabPath);
            return;
        }

        arenaCount = Mathf.Max(1, arenaCount);

        EnsureFolder(Path.GetDirectoryName(scenePath).Replace('\\', '/'));

        BossRewardSettings rewards = AssetDatabase.LoadAssetAtPath<BossRewardSettings>(rewardPath);

        if (rewards == null)
        {
            rewards = ScriptableObject.CreateInstance<BossRewardSettings>();

            AssetDatabase.CreateAsset(rewards, rewardPath);
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // opening a new scene can unload the asset object created above, so load it again
        rewards = AssetDatabase.LoadAssetAtPath<BossRewardSettings>(rewardPath);


        // ---- arena roots in a grid, each with its own ground tile ----
        int columns = Mathf.CeilToInt(Mathf.Sqrt(arenaCount));
        int rows = Mathf.CeilToInt(arenaCount / (float)columns);

        GameObject[] roots = new GameObject[arenaCount];

        for (int i = 0; i < arenaCount; i++)
        {
            GameObject root = new GameObject("Arena " + (i + 1).ToString("00"));

            root.transform.position = new Vector3((i % columns) * ArenaSpacing, 0f, (i / columns) * ArenaSpacing);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(root.transform, false);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(GroundSize, 1f, GroundSize);

            roots[i] = root;
        }


        // ---- ONE NavMesh for all tiles (built BEFORE the fighters, so there is no hole under them) ----
        GameObject surfaceObject = new GameObject("NavMesh Surface");
        NavMeshSurface surface = surfaceObject.AddComponent<NavMeshSurface>();
        surface.BuildNavMesh();

        if (surface.navMeshData != null)
        {
            string navPath = scenePath.Replace(".unity", "_NavMesh.asset");

            AssetDatabase.DeleteAsset(navPath);

            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            EditorUtility.SetDirty(surface);
        }
        else
        {
            Debug.LogError("BossRLSceneBuilder: the NavMesh could not be built.");
        }


        // ---- fighters and referee in every arena ----
        for (int i = 0; i < arenaCount; i++)
            BuildArena(roots[i], bossPrefab, rewards, i == 0, useDodge);


        // ---- light and camera (camera looks at the whole grid) ----
        GameObject lightObject = new GameObject("Directional Light");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        Vector3 gridCenter = new Vector3((columns - 1) * ArenaSpacing * 0.5f, 0f, (rows - 1) * ArenaSpacing * 0.5f);
        float gridSize = Mathf.Max(columns, rows) * ArenaSpacing;

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.farClipPlane = 1000f;
        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = gridCenter + new Vector3(0f, 13f + gridSize * 0.6f, -13f - gridSize * 0.5f);
        cameraObject.transform.rotation = Quaternion.Euler(55f, 0f, 0f);


        EditorSceneManager.SaveScene(scene, scenePath);

        AssetDatabase.SaveAssets();

        Debug.Log("BossRLSceneBuilder: DONE. " + arenaCount + " arena(s). Scene saved: " + scenePath);
    }

    private static void BuildArena(GameObject root, GameObject bossPrefab, BossRewardSettings rewards, bool showStats, bool useDodge)
    {
        Transform bossSpawn = new GameObject("Boss Spawn").transform;
        bossSpawn.SetParent(root.transform, false);
        bossSpawn.localPosition = new Vector3(0f, 0f, BossSpawnZ);

        Transform botSpawn = new GameObject("Bot Spawn").transform;
        botSpawn.SetParent(root.transform, false);
        botSpawn.localPosition = new Vector3(0f, 1f, BotSpawnZ);


        // ---- the boss ----
        GameObject boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, root.transform);
        boss.transform.SetPositionAndRotation(bossSpawn.position, Quaternion.LookRotation(Vector3.forward));

        // An off-screen boss must still animate, or its sword never turns on and its attacks never end.
        Animator animator = boss.GetComponent<Animator>();

        if (animator != null)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        BossRLAgent agent = boss.AddComponent<BossRLAgent>();

        // training scenes teach the boss to choose its own tactics (attack OR defend)
        SerializedObject agentSo = new SerializedObject(agent);
        agentSo.FindProperty("tactics").enumValueIndex = (int)BossTactics.Flexible;
        agentSo.FindProperty("allowStrafe").boolValue = true;
        agentSo.FindProperty("useDodge").boolValue = useDodge;
        agentSo.ApplyModifiedPropertiesWithoutUndo();

        BehaviorParameters behavior = boss.GetComponent<BehaviorParameters>();

        if (behavior == null)
            behavior = boss.AddComponent<BehaviorParameters>();

        behavior.BehaviorName = BehaviorName;
        behavior.BrainParameters.VectorObservationSize = useDodge ? BossRLAgent.ObservationCountWithDodge : BossRLAgent.ObservationCount;
        behavior.BrainParameters.NumStackedVectorObservations = 1;
        behavior.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(BossRLAgent.MoveChoices, useDodge ? BossRLAgent.CombatChoicesWithDodge : BossRLAgent.CombatChoices);
        behavior.BehaviorType = BehaviorType.Default;

        DecisionRequester requester = boss.AddComponent<DecisionRequester>();
        requester.DecisionPeriod = 5;
        requester.TakeActionsBetweenDecisions = false;

        PlayerCombatAnalyzer analyzer = boss.AddComponent<PlayerCombatAnalyzer>();
        SetBool(analyzer, "showDebug", false);

        BossHealthRL bossHealth = boss.GetComponent<BossHealthRL>();

        if (bossHealth != null)
        {
            SetBool(bossHealth, "destroyOnDeath", false);

            // the world health bar is not needed for training (and only creates log noise)
            SerializedObject healthSo = new SerializedObject(bossHealth);
            SerializedProperty barProperty = healthSo.FindProperty("healthBar");

            if (barProperty != null)
            {
                barProperty.objectReferenceValue = null;
                healthSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        else
        {
            Debug.LogWarning("BossRLSceneBuilder: no BossHealthRL found on the boss (is this another boss? set Destroy On Death = OFF by hand).");
        }


        // ---- the fake player ----
        GameObject botObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        botObject.name = "Fake Player";
        botObject.tag = "Player";
        botObject.transform.SetParent(root.transform, true);
        botObject.transform.position = botSpawn.position;

        FakePlayerBot bot = botObject.AddComponent<FakePlayerBot>();

        SetInt(bot, "maxHealth", BotTrainingHealth);


        // ---- the referee ----
        BossTrainingArena arena = root.AddComponent<BossTrainingArena>();

        SerializedObject arenaSo = new SerializedObject(arena);
        arenaSo.FindProperty("agent").objectReferenceValue = agent;
        arenaSo.FindProperty("bot").objectReferenceValue = bot;
        arenaSo.FindProperty("rewards").objectReferenceValue = rewards;
        arenaSo.FindProperty("bossSpawn").objectReferenceValue = bossSpawn;
        arenaSo.FindProperty("botSpawn").objectReferenceValue = botSpawn;
        // only the first arena draws the stats box (it shows the totals of all arenas)
        arenaSo.FindProperty("showStats").boolValue = showStats;
        arenaSo.ApplyModifiedPropertiesWithoutUndo();
    }


    // ---------------------------------------------------------------
    // SMOKE TEST SWITCH (works on the scene that is open, all arenas)
    // ---------------------------------------------------------------

    private static void SetSmokeTest(bool on)
    {
        BossRLAgent[] agents = Object.FindObjectsByType<BossRLAgent>(FindObjectsSortMode.None);

        BossTrainingArena[] arenas = Object.FindObjectsByType<BossTrainingArena>(FindObjectsSortMode.None);

        if (agents.Length == 0 || arenas.Length == 0)
        {
            Debug.LogError("BossRLSceneBuilder: open the training scene first (no BossRLAgent / BossTrainingArena found).");
            return;
        }

        foreach (BossRLAgent agent in agents)
        {
            BehaviorParameters behavior = agent.GetComponent<BehaviorParameters>();

            behavior.BehaviorType = on ? BehaviorType.HeuristicOnly : BehaviorType.Default;

            EditorUtility.SetDirty(behavior);

            SetBool(agent, "randomHeuristic", on);
        }

        foreach (BossTrainingArena arena in arenas)
            SetBool(arena, "logEpisodes", on);

        Scene scene = agents[0].gameObject.scene;

        EditorSceneManager.MarkSceneDirty(scene);

        EditorSceneManager.SaveScene(scene);

        Debug.Log("BossRLSceneBuilder: smoke test " + (on ? "ON" : "OFF") + " for " + agents.Length + " agent(s) (scene saved).");
    }


    // ---------------------------------------------------------------
    // HELPERS
    // ---------------------------------------------------------------

    private static void SetBool(Object target, string field, bool value)
    {
        SerializedObject so = new SerializedObject(target);

        SerializedProperty property = so.FindProperty(field);

        if (property == null)
        {
            Debug.LogWarning("BossRLSceneBuilder: field not found: " + field);
            return;
        }

        property.boolValue = value;

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetInt(Object target, string field, int value)
    {
        SerializedObject so = new SerializedObject(target);

        SerializedProperty property = so.FindProperty(field);

        if (property == null)
        {
            Debug.LogWarning("BossRLSceneBuilder: field not found: " + field);
            return;
        }

        property.intValue = value;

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
