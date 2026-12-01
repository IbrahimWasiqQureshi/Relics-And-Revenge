using System;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// =====================================================================
// CheckpointManager  =  where you respawn + the auto-save
//
// Created automatically (no need to put it in a scene) and kept between
// scenes. Remembers the last checkpoint you reached; when you die,
// PlayerHealth asks it to put you back there. Before any checkpoint is
// reached you respawn where the level started.
//
// Reaching a checkpoint auto-saves (savegame.json in persistentDataPath):
//   level, checkpoint position, Chronis, whether you have the flask.
// Starting that level again continues from the saved checkpoint.
// Tools > Relics > Delete Save Game clears it.
// =====================================================================

public class CheckpointManager : MonoBehaviour
{
    [Serializable]
    private class SaveData
    {
        public string scene;
        public string checkpointId;
        public Vector3 position;
        public Quaternion rotation;
        public int chronis;
        public bool hasFlask;
        public int maxFlasks;
        public string savedAt;
    }

    public static CheckpointManager Instance { get; private set; }

    [Tooltip("When a level starts, put the player at the checkpoint saved for that level.")]
    public bool continueFromSave = true;

    private bool hasPoint;
    private Vector3 point;
    private Quaternion pointRotation = Quaternion.identity;
    private string pointScene;

    /// Set by a boss arena: the next respawn keeps the flask count you died with.
    public static bool KeepFlasksOnRespawn;

    /// A boss arena can take over the next respawn (put you back at the fight).
    /// Return true if it placed the player.
    public static Func<GameObject, bool> RespawnOverride;

    
public string CurrentCheckpointId { get; private set; }

    public static string SavePath { get { return Path.Combine(Application.persistentDataPath, "savegame.json"); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { Instance = null; KeepFlasksOnRespawn = false; RespawnOverride = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null) return;
        new GameObject("Checkpoint Manager").AddComponent<CheckpointManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        LevelStarted();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // the first scene is handled by Start
        if (mode == LoadSceneMode.Single && Time.frameCount > 1) LevelStarted();
    }

    private void LevelStarted()
    {
        string scene = SceneManager.GetActiveScene().name;
        hasPoint = false;
        CurrentCheckpointId = null;

        GameObject player = GameObject.FindGameObjectWithTag("Player");

        SaveData data = Load();
        if (continueFromSave && data != null && data.scene == scene)
        {
            Chronis.SetAmount(data.chronis);
            SetPoint(data.position, data.rotation, data.checkpointId);
            if (player != null) PlaceAt(player, point, pointRotation);
            StartCoroutine(RestoreFlaskNextFrame(data.hasFlask, data.maxFlasks));
            return;
        }

        if (player != null) SetPoint(player.transform.position, player.transform.rotation, null);
    }

    private System.Collections.IEnumerator RestoreFlaskNextFrame(bool hasFlask, int maxFlasks)
    {
        yield return null; // after HealingFlaskSystem.Start
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        HealingFlaskSystem flask = player != null ? player.GetComponent<HealingFlaskSystem>() : null;
        if (flask == null) yield break;
        if (maxFlasks > 0) flask.SetMaxFlasks(maxFlasks);
        if (hasFlask && !flask.HasFlask()) flask.PickUpFlask();
        else if (hasFlask) flask.RefillFlask();
    }

    /// After buying an upgrade: update the save so it isn't lost (keeps the same checkpoint).
    public void SaveUpgrades()
    {
        if (hasPoint && !string.IsNullOrEmpty(CurrentCheckpointId)) Save();
    }

    /// Old API, kept so other code still works.
    public void SetCheckpoint(Transform checkpoint)
    {
        if (checkpoint != null) SetPoint(checkpoint.position, checkpoint.rotation, checkpoint.name);
    }

    /// Called by a Checkpoint. Returns true if it is a different checkpoint from the active one.
    public bool ReachCheckpoint(string id, Vector3 position, Quaternion rotation)
    {
        bool isNew = CurrentCheckpointId != id;
        SetPoint(position, rotation, id);
        Save();
        return isNew;
    }

    private void SetPoint(Vector3 position, Quaternion rotation, string id)
    {
        hasPoint = true;
        point = position;
        pointRotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
        pointScene = SceneManager.GetActiveScene().name;
        CurrentCheckpointId = id;
    }

    public void RespawnPlayer(GameObject player)
    {
        if (RespawnOverride != null && RespawnOverride(player))
            return;

        if (!hasPoint || pointScene != SceneManager.GetActiveScene().name)
        {
            Debug.LogWarning("No checkpoint in this level yet.");
            return;
        }
        PlaceAt(player, point, pointRotation);
    }

    private static void PlaceAt(GameObject player, Vector3 position, Quaternion rotation)
    {
        NavMeshHit hit;
        if (NavMesh.SamplePosition(position, out hit, 3f, NavMesh.AllAreas)) position = hit.position;

        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.SetPositionAndRotation(position, rotation);
        if (controller != null) controller.enabled = true;
    }

    // ================================ SAVE FILE

    public void Save()
    {
        try
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            HealingFlaskSystem flask = player != null ? player.GetComponent<HealingFlaskSystem>() : null;
            SaveData data = new SaveData
            {
                scene = pointScene,
                checkpointId = CurrentCheckpointId,
                position = point,
                rotation = pointRotation,
                chronis = Chronis.Amount,
                hasFlask = flask != null && flask.HasFlask(),
                maxFlasks = flask != null ? flask.GetMaxFlasks() : 0,
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
            };
            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
        }
        catch (Exception e)
        {
            Debug.LogWarning("Auto-save failed: " + e.Message);
        }
    }

    private static SaveData Load()
    {
        try
        {
            if (!File.Exists(SavePath)) return null;
            return JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
        }
        catch (Exception e)
        {
            Debug.LogWarning("Save file could not be read: " + e.Message);
            return null;
        }
    }

    /// For the main menu: is there a save, which level is it in and when was it made.
    public static bool TryGetSaveInfo(out string scene, out string savedAt)
    {
        SaveData d = Load();
        scene = d != null ? d.scene : null;
        savedAt = d != null ? d.savedAt : null;
        return d != null && !string.IsNullOrEmpty(d.scene);
    }

    
public static void DeleteSave()
    {
        if (File.Exists(SavePath)) File.Delete(SavePath);
        Chapters.ResetProgress(); // the quest journal starts over too
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Relics/Delete Save Game")]
    private static void DeleteSaveMenu()
    {
        DeleteSave();
        Debug.Log("Save game deleted.");
    }
#endif
}