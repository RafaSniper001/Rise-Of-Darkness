using UnityEngine;

// controla o projétil disparado pelo inimigo.
// Vem do Pool (Object Pooling) e anda pela física (Rigidbody), sem Update
public class EnemyBullet : MonoBehaviour
{
    // velocidade do projétil
    public float speed = 20f;

    // dano causado no player
    public float damage = 10f;

    // tempo máximo antes do tiro desaparecer sozinho
    public float lifeTime = 5f;

    float baseDamage;
    float baseSpeed;
    Rigidbody body;

    void Awake()
    {
        baseDamage = damage;
        baseSpeed = speed;
        body = GetComponent<Rigidbody>();
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    // cada vez que sai do Pool
    void OnEnable()
    {
        GameSettings.OnDifficultyChanged += ApplyDifficulty;
        ApplyDifficulty(GameSettings.difficultyMultiplier);

        body.angularVelocity = Vector3.zero;
        Launch(baseSpeed);

        Invoke(nameof(Expire), lifeTime);
    }

    void OnDisable()
    {
        GameSettings.OnDifficultyChanged -= ApplyDifficulty;
        CancelInvoke();
    }

    // a armadilha usa uma velocidade própria
    public void Launch(float newSpeed)
    {
        speed = newSpeed;
        body.linearVelocity = transform.forward * speed;
    }

    void ApplyDifficulty(float multiplier)
    {
        damage = baseDamage * multiplier;
    }

    void Expire()
    {
        Pool.Release(gameObject);
    }

    // executa quando colide com algo
    void OnCollisionEnter(Collision collision)
    {
        // já voltou para o Pool neste passo da física
        if (!gameObject.activeSelf)
            return;

        // tenta pegar o script de vida do player
        PlayerHealth playerHealth =
            collision.gameObject.GetComponent<PlayerHealth>();

        // se encontrou o player
        if (playerHealth != null)
        {
            // aplica dano
            playerHealth.TakeDamage(damage);
        }

        // objetos de cenário servem de cobertura e vão quebrando com os tiros
        Destructible destructible =
            collision.gameObject.GetComponent<Destructible>();

        if (destructible != null)
            destructible.TakeHit(damage);

        // devolve o tiro ao Pool
        Pool.Release(gameObject);
    }
}
