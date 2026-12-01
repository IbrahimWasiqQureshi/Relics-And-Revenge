using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// ChronisScatter  =  hides Chronis coins in random places of the level
//
// Put ONE on an empty object in a scene. Every time the level starts,
// it scatters coins on random walkable spots (the NavMesh) that the player
// can actually reach. Each coin has a light beam so it can be spotted.
// =====================================================================

public class ChronisScatter : MonoBehaviour
{
    [SerializeField] private int coinCount = 15;
    [SerializeField] private int minValue = 5;
    [SerializeField] private int maxValue = 25;
    [Tooltip("Coins are at least this far apart.")]
    [SerializeField] private float minSpacing = 12f;
    [Tooltip("And at least this far from where the player starts.")]
    [SerializeField] private float minDistanceFromPlayer = 15f;
    [Tooltip("0 = anywhere on the NavMesh. Otherwise only within this radius of this object.")]
    [SerializeField] private float radius = 0f;
    [Tooltip("Same places every time (for testing). 0 = random each play.")]
    [SerializeField] private int seed = 0;
    [SerializeField] private GameObject coinPrefab;

    private IEnumerator Start()
    {
        if (coinPrefab == null) coinPrefab = Resources.Load<GameObject>("Loot/Chronis Pickup");
        if (coinPrefab == null) yield break;

        yield return null; // let the player spawn first

        System.Random rng = seed != 0 ? new System.Random(seed) : new System.Random();

        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        int triCount = tri.indices.Length / 3;
        if (triCount == 0) yield break;

        // pick triangles weighted by area so big open areas get more coins
        float[] cumulative = new float[triCount];
        float total = 0f;
        for (int i = 0; i < triCount; i++)
        {
            Vector3 a = tri.vertices[tri.indices[i * 3]], b = tri.vertices[tri.indices[i * 3 + 1]], c = tri.vertices[tri.indices[i * 3 + 2]];
            total += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            cumulative[i] = total;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        Vector3 playerPos = player != null ? player.transform.position : transform.position;
        NavMeshHit start;
        if (!NavMesh.SamplePosition(playerPos, out start, 5f, NavMesh.AllAreas)) yield break;

        var placed = new List<Vector3>();
        var path = new NavMeshPath();
        int attempts = 0;

        while (placed.Count < coinCount && attempts < coinCount * 15)
        {
            attempts++;

            int t = System.Array.BinarySearch(cumulative, (float)rng.NextDouble() * total);
            if (t < 0) t = ~t;
            t = Mathf.Clamp(t, 0, triCount - 1);
            Vector3 p = RandomPointInTriangle(rng, tri.vertices[tri.indices[t * 3]], tri.vertices[tri.indices[t * 3 + 1]], tri.vertices[tri.indices[t * 3 + 2]]);

            // walk there: if the spot can't be reached, use the furthest point we CAN reach toward it
            if (!NavMesh.CalculatePath(start.position, p, NavMesh.AllAreas, path) || path.corners.Length == 0) continue;
            if (path.status == NavMeshPathStatus.PathInvalid) continue;
            if (path.status == NavMeshPathStatus.PathPartial) p = path.corners[path.corners.Length - 1];

            if (radius > 0f && Vector3.Distance(p, transform.position) > radius) continue;
            if (Vector3.Distance(p, playerPos) < minDistanceFromPlayer) continue;

            bool tooClose = false;
            foreach (var q in placed) if (Vector3.Distance(p, q) < minSpacing) { tooClose = true; break; }
            if (tooClose) continue;

            placed.Add(p);
            GameObject coin = Instantiate(coinPrefab, p, Quaternion.identity, transform);
            coin.name = "Hidden Chronis " + placed.Count;
            var pickup = coin.GetComponent<LootPickup>();
            if (pickup != null) pickup.amount = rng.Next(minValue, maxValue + 1);

            if (attempts % 4 == 0) yield return null; // spread the work over frames
        }
    }

    private static Vector3 RandomPointInTriangle(System.Random rng, Vector3 a, Vector3 b, Vector3 c)
    {
        float r1 = (float)rng.NextDouble(), r2 = (float)rng.NextDouble();
        if (r1 + r2 > 1f) { r1 = 1f - r1; r2 = 1f - r2; }
        return a + r1 * (b - a) + r2 * (c - a);
    }

    private void OnDrawGizmosSelected()
    {
        if (radius <= 0f) return;
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
