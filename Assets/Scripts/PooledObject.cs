using UnityEngine;

// marca um objeto criado pelo Pool (para saber para onde devolver)
public class PooledObject : MonoBehaviour
{
    public object key;
    public bool inPool;
}
