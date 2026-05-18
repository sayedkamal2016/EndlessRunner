using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ObstacleSpawner : MonoBehaviour
{
    public static ObstacleSpawner Instance { get; private set; }

    [SerializeField] Obstacle[] obstaclePrefabs;
    [SerializeField] float spawnX = 12f;
    [SerializeField] float minInterval = 0.6f;
    [SerializeField] float maxInterval = 2.5f;

    readonly List<Obstacle> active = new();
    Coroutine spawnRoutine;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void StartSpawning()
    {
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        spawnRoutine = StartCoroutine(SpawnLoop());
    }

    public void StopSpawning()
    {
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        foreach (var obs in active)
            if (obs != null) Destroy(obs.gameObject);
        active.Clear();
    }

    public void Remove(Obstacle obs)
    {
        active.Remove(obs);
        Destroy(obs.gameObject);
    }

    IEnumerator SpawnLoop()
    {
        yield return new WaitForSeconds(1.5f);
        while (true)
        {
            Spawn();
            float t = Mathf.InverseLerp(5f, 20f, GameManager.Instance.GameSpeed);
            yield return new WaitForSeconds(Mathf.Lerp(maxInterval, minInterval, t));
        }
    }

    void Spawn()
    {
        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0) return;
        Obstacle prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
        Obstacle obs = Instantiate(prefab, new Vector3(spawnX, prefab.transform.position.y, 0f), Quaternion.identity);
        active.Add(obs);
    }
}
