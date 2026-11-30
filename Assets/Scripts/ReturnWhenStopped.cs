using UnityEngine;

// devolve o efeito ao Pool quando as partículas terminam
public class ReturnWhenStopped : MonoBehaviour
{
    void OnParticleSystemStopped()
    {
        Pool.Release(gameObject);
    }
}
