using UnityEngine;

// devolve o objeto ao Pool depois de um tempo (sem Update)
public class ReturnAfter : MonoBehaviour
{
    public void Begin(float seconds)
    {
        CancelInvoke();
        Invoke(nameof(Return), seconds);
    }

    void Return()
    {
        Pool.Release(gameObject);
    }
}
