using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================
// SceneTransition  =  "walk into the light" scene change
//
//   SceneTransition.GoTo("Demo Red", "Cube");
//
// 1) fades the screen to white
// 2) loads the scene (it must be in File > Build Settings)
// 3) puts the Player (the object tagged "Player" in the NEW scene) on the spawn object
//    (the object called spawnObjectName, for example the Cube)
// 4) fades back in
//
// It lives on its own object that survives the scene change, and removes itself when done.
// =====================================================================

public class SceneTransition : MonoBehaviour
{
    private static SceneTransition running;

    private float whiteAlpha;

    private bool useFallback;
    private Vector3 fallbackPosition;
    private float fallbackYaw;


public static void GoTo(string sceneName, string spawnObjectName, float fadeOutSeconds = 1f, float fadeInSeconds = 1.4f)
    {
        Begin(sceneName, spawnObjectName, false, Vector3.zero, 0f, fadeOutSeconds, fadeInSeconds);
    }

// If the spawn object is not found in the new scene (for example it was never saved there),
    // the Player is put at fallbackPosition instead.
    public static void GoTo(string sceneName, string spawnObjectName, Vector3 fallbackPosition, float fallbackYaw, float fadeOutSeconds = 1f, float fadeInSeconds = 1.4f)
    {
        Begin(sceneName, spawnObjectName, true, fallbackPosition, fallbackYaw, fadeOutSeconds, fadeInSeconds);
    }

    private static void Begin(string sceneName, string spawnObjectName, bool useFallback, Vector3 fallbackPosition, float fallbackYaw, float fadeOutSeconds, float fadeInSeconds)
    {
        if (running != null)
            return;

        GameObject host = new GameObject("SceneTransition");

        DontDestroyOnLoad(host);

        running = host.AddComponent<SceneTransition>();

        running.useFallback = useFallback;
        running.fallbackPosition = fallbackPosition;
        running.fallbackYaw = fallbackYaw;

        running.StartCoroutine(running.Run(sceneName, spawnObjectName, fadeOutSeconds, fadeInSeconds));
    }



    private IEnumerator Run(string sceneName, string spawnObjectName, float fadeOutSeconds, float fadeInSeconds)
    {
        // ---- fade to white ----
        float t = 0f;

        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeOutSeconds);

            whiteAlpha = Mathf.SmoothStep(0f, 1f, t);

            yield return null;
        }

        whiteAlpha = 1f;

        // ---- load ----
        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);

        if (load == null)
        {
            Debug.LogError("SceneTransition: could not load scene '" + sceneName + "'. Is it added in File > Build Settings?");

            yield return FadeFromWhite(fadeInSeconds);

            Finish();

            yield break;
        }

        while (!load.isDone)
            yield return null;

        // let the new scene run its Awake / Start first
        yield return null;

        yield return new WaitForFixedUpdate();

        yield return PlacePlayer(spawnObjectName);

        yield return new WaitForFixedUpdate();

        yield return null;

        // ---- fade back in ----
        yield return FadeFromWhite(fadeInSeconds);

        Finish();
    }


    private IEnumerator FadeFromWhite(float seconds)
    {
        float t = 0f;

        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, seconds);

            whiteAlpha = 1f - Mathf.SmoothStep(0f, 1f, t);

            yield return null;
        }

        whiteAlpha = 0f;
    }


    private void Finish()
    {
        running = null;

        Destroy(gameObject);
    }


    // ---------------------------------------------------------------
    // PUT THE PLAYER ON THE SPAWN OBJECT
    // ---------------------------------------------------------------

private IEnumerator PlacePlayer(string spawnObjectName)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player == null)
        {
            Debug.LogWarning("SceneTransition: no object tagged Player in the new scene.");

            yield break;
        }

        GameObject spawn = FindSpawn(spawnObjectName);

        Vector3 position;
        float yaw;
        float bottom;

        if (spawn != null)
        {
            position = spawn.transform.position;

            yaw = spawn.transform.eulerAngles.y;

            bottom = position.y;

            Renderer spawnRenderer = spawn.GetComponent<Renderer>();

            if (spawnRenderer != null)
                bottom = spawnRenderer.bounds.min.y;

            // the marker must neither block the player nor be visible
            foreach (Collider c in spawn.GetComponentsInChildren<Collider>())
                c.enabled = false;

            foreach (Renderer r in spawn.GetComponentsInChildren<Renderer>())
                r.enabled = false;
        }
        else if (useFallback)
        {
            Debug.LogWarning("SceneTransition: spawn object '" + spawnObjectName + "' not found in the new scene (was it saved there?). Using the stored position instead.");

            position = fallbackPosition;

            yaw = fallbackYaw;

            bottom = position.y;
        }
        else
        {
            Debug.LogWarning("SceneTransition: spawn object '" + spawnObjectName + "' not found in the new scene.");

            yield break;
        }

        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);

        yield return new WaitForFixedUpdate();

        // stand on the floor below the marker
        RaycastHit hit;

        if (Physics.Raycast(new Vector3(position.x, bottom + 2.5f, position.z), Vector3.down, out hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            position.y = hit.point.y + 0.05f;
        else
            position.y = bottom + 0.05f;

        CharacterController controller = player.GetComponent<CharacterController>();

        if (controller != null)
            controller.enabled = false;

        player.transform.SetPositionAndRotation(position, rotation);

        if (controller != null)
            controller.enabled = true;

        Physics.SyncTransforms();

        FixCamera(player, yaw);
    }


    private static GameObject FindSpawn(string spawnObjectName)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == spawnObjectName)
                return root;
        }

        return GameObject.Find(spawnObjectName);
    }


    // Make the camera jump to the player (no sliding across the map) and face the same way.
    // Done with reflection so this script does not depend on Cinemachine / StarterAssets.
    private static void FixCamera(GameObject player, float yaw)
    {
        foreach (MonoBehaviour behaviour in player.GetComponents<MonoBehaviour>())
        {
            if (behaviour == null || behaviour.GetType().Name != "ThirdPersonController")
                continue;

            FieldInfo field = behaviour.GetType().GetField("_cinemachineTargetYaw", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            if (field != null)
                field.SetValue(behaviour, yaw);
        }

        foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (behaviour == null || behaviour.GetType().Name != "CinemachineVirtualCamera")
                continue;

            PropertyInfo property = behaviour.GetType().GetProperty("PreviousStateIsValid");

            if (property != null && property.CanWrite)
                property.SetValue(behaviour, false);
        }
    }


    private void OnGUI()
    {
        if (whiteAlpha <= 0.002f)
            return;

        GUI.depth = -10000;

        Color old = GUI.color;

        GUI.color = new Color(1f, 1f, 1f, whiteAlpha);

        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        GUI.color = old;
    }
}
