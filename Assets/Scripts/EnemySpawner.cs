using UnityEngine;
using UnityEngine.SceneManagement;

[System.Serializable]
public class EnemyWave
{
    public GameObject enemyPrefab;
    public BoxCollider spawnArea;
    public int enemyCount;

    [HideInInspector]
    public bool alreadySpawned = false;
}

public class EnemySpawner : MonoBehaviour
{
    public EnemyWave[] waves;

    void Start()
    {
        int waveToSpawn = 0;

        if (GameSaveManager.HasSave())
        {
            string currentScene =
                SceneManager.GetActiveScene().name;

            string savedScene =
                GameSaveManager.GetSceneName(currentScene);

            if (savedScene == currentScene)
            {
                waveToSpawn =
                    GameSaveManager.GetCheckpoint();
            }
        }

        Prewarm(waveToSpawn);
        SpawnWave(waveToSpawn);
    }

    // Object Pooling dos inimigos: as ondas desta sala em diante são criadas desligadas no
    // carregamento, para não haver engasgo quando a porta abre
    System.Collections.Generic.Queue<GameObject>[] ready;

    void Prewarm(int firstWave)
    {
        var holder = new GameObject("Inimigos prontos").transform;
        holder.gameObject.SetActive(false);

        ready = new System.Collections.Generic.Queue<GameObject>[waves.Length];

        for (int w = Mathf.Max(0, firstWave); w < waves.Length; w++)
        {
            ready[w] = new System.Collections.Generic.Queue<GameObject>();

            for (int i = 0; i < waves[w].enemyCount; i++)
                ready[w].Enqueue(Instantiate(waves[w].enemyPrefab, holder));
        }
    }

    public void SpawnWave(int waveIndex)
    {
        if (waveIndex < 0 ||
            waveIndex >= waves.Length)
        {
            Debug.LogError("Fase inválida.");
            return;
        }

        EnemyWave wave = waves[waveIndex];

        if (wave.alreadySpawned)
        {
            Debug.Log("Essa fase já foi instanciada.");
            return;
        }

        wave.alreadySpawned = true;

        for (int i = 0; i < wave.enemyCount; i++)
        {
            Vector3 randomPoint =
                GetRandomPointOnTopOfBox(wave.spawnArea);

            Spawn(waveIndex, wave.enemyPrefab, randomPoint);
        }

        Debug.Log(
            "Fase " +
            (waveIndex + 1) +
            " instanciada."
        );
    }

    void Spawn(int waveIndex, GameObject prefab, Vector3 position)
    {
        var queue = ready != null ? ready[waveIndex] : null;

        if (queue == null || queue.Count == 0)
        {
            Instantiate(prefab, position, Quaternion.identity);
            return;
        }

        // sai do grupo desligado já no lugar certo: Awake, OnEnable e Start rodam agora
        GameObject enemy = queue.Dequeue();
        enemy.transform.SetPositionAndRotation(position, Quaternion.identity);
        enemy.transform.SetParent(null, true);
    }

    // raio livre em volta do ponto: nenhum objeto de cenário (Destructible) por perto
    public float clearRadius = 2f;

    Vector3 GetRandomPointOnTopOfBox(BoxCollider area)
    {
        Bounds bounds = area.bounds;
        Vector3 point = bounds.center;

        // sorteia de novo se cair em cima de um objeto de cenário
        for (int attempt = 0; attempt < 30; attempt++)
        {
            point = new Vector3(
                Random.Range(bounds.min.x, bounds.max.x),
                bounds.max.y,
                Random.Range(bounds.min.z, bounds.max.z)
            );

            if (!NearProp(point))
                break;
        }

        return point;
    }

    bool NearProp(Vector3 point)
    {
        foreach (Collider col in Physics.OverlapCapsule(
                     point + Vector3.down * 3f,
                     point + Vector3.up * 3f,
                     clearRadius,
                     ~0,
                     QueryTriggerInteraction.Ignore))
        {
            if (col.GetComponentInParent<Destructible>() != null)
                return true;
        }

        return false;
    }
}