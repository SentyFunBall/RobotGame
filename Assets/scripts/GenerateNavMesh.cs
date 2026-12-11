using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using static SpawnUtility;

[Serializable]
public struct EnemySpawnInfo
{
    [SerializeField]
    public GameObject prefab;
    [SerializeField]
    public float weight;
}

public class GenerateNavMesh : MonoBehaviour
{
    [SerializeField]
    private List<EnemySpawnInfo> enemyInfos = new();
    private float totalEnemyWeight = 0f;
    private List<GameObject> spawnedEnemies = new();

    [Header("Swarm Spawning")]
    [SerializeField]
    private int swarmPackSize = 3;

    [SerializeField]
    private float swarmPackRadius = 2f;

    private static GenerateNavMesh instance;

    private void Awake()
    {
        instance = this;
    }

    public static void Reset()
    {
        foreach (GameObject enemy in instance.spawnedEnemies)
        {
            if (enemy != null)
                Destroy(enemy);
        }
        instance.spawnedEnemies.Clear();
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public IEnumerator Bake()
    {
        yield return null;
    }
    
    public IEnumerator SpawnEnemies()
    {
        yield return null;

        foreach (EnemySpawnInfo enemySpawn in enemyInfos)
        {
            totalEnemyWeight += enemySpawn.weight;
        }
        UnityEngine.Debug.Log($"Total Enemy Spawn Weight: {totalEnemyWeight}");

        int numEnemies = DungeonGenerator.Instance.Difficulty.numberOfEnemies;

        for (int i = 0; i < numEnemies; i++)
        {
            DungeonRoom room = DungeonGenerator.GetRandomNonEndRoom();
            if (room == null)
                break;

            Vector3 roomCenter = room.GridPosition;
            if (
                TryGetRandomNavMeshPosition(roomCenter, 8f, out Vector3 spawnPosition)
                && !DungeonGenerator.IsInEndRoom(spawnPosition)
            )
            {
                // TODO: Will need to restrict enemies to certain levels/rooms eventually
                GameObject enemyPrefab = PickRandomEnemy();
                if (enemyPrefab == null)
                {
                    UnityEngine.Debug.LogWarning("failed to spawn in enemy, due to no enemy infos or failed pick");
                    continue;
                }

                if (enemyPrefab.TryGetComponent(out EnemyAI enemyAI) && enemyAI.Type == EnemyType.Swarm)
                {
                    for (int j = 0; j < swarmPackSize; j++)
                    {
                        Vector3 memberPos = spawnPosition;
                        if (
                            j > 0
                            && TryGetRandomNavMeshPosition(spawnPosition, swarmPackRadius, out Vector3 offsetPos)
                            && !DungeonGenerator.IsInEndRoom(offsetPos)
                        )
                        {
                            memberPos = offsetPos;
                        }

                        GameObject swarmMember = Instantiate(
                            enemyPrefab,
                            memberPos,
                            Quaternion.identity
                        );
                        instance.spawnedEnemies.Add(swarmMember);
                    }
                    continue;
                }

                GameObject enemy = Instantiate(
                    enemyPrefab,
                    spawnPosition,
                    Quaternion.identity
                );
                instance.spawnedEnemies.Add(enemy);
            }
        }
    }

    private GameObject PickRandomEnemy()
    {
        float rand = UnityEngine.Random.Range(0f, 1f);

        float cumulativeWeight = 0f;
        foreach(EnemySpawnInfo enemySpawn in enemyInfos)
        {
            if (rand < (enemySpawn.weight + cumulativeWeight) / totalEnemyWeight)
                return enemySpawn.prefab;
            cumulativeWeight += enemySpawn.weight;
        }
        // fallback case
        return enemyInfos?[0].prefab;
    }
}
