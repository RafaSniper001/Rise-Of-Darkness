using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Object Pooling: em vez de criar e destruir o que aparece muitas vezes (tiros, destroços,
// explosões, sons), o objeto é desligado e guardado para ser usado de novo
public static class Pool
{
    // objetos livres, por prefab ou por nome
    static readonly Dictionary<object, Stack<GameObject>> free = new Dictionary<object, Stack<GameObject>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        free.Clear();
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    // os objetos guardados são destruídos junto com a cena
    static void OnSceneUnloaded(Scene scene)
    {
        free.Clear();
    }

    public static GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        return Get(prefab, () => UnityEngine.Object.Instantiate(prefab, position, rotation), position, rotation);
    }

    // create: usado só quando não há nenhum livre
    public static GameObject Get(object key, Func<GameObject> create, Vector3 position, Quaternion rotation)
    {
        if (free.TryGetValue(key, out var stack))
        {
            while (stack.Count > 0)
            {
                GameObject reused = stack.Pop();
                if (reused == null)
                    continue;

                reused.GetComponent<PooledObject>().inPool = false;
                reused.transform.SetPositionAndRotation(position, rotation);
                reused.SetActive(true);
                return reused;
            }
        }

        GameObject created = create();
        created.transform.SetPositionAndRotation(position, rotation);
        created.AddComponent<PooledObject>().key = key;
        return created;
    }

    public static void Release(GameObject instance)
    {
        if (instance == null)
            return;

        PooledObject pooled = instance.GetComponent<PooledObject>();
        if (pooled == null)
        {
            UnityEngine.Object.Destroy(instance);
            return;
        }

        if (pooled.inPool)
            return;

        pooled.inPool = true;
        instance.SetActive(false);

        if (!free.TryGetValue(pooled.key, out var stack))
            free[pooled.key] = stack = new Stack<GameObject>();

        stack.Push(instance);
    }
}
