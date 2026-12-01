using UnityEngine;
using UnityEngine.AI;

// controla vida do inimigo
public class EnemtStatus : MonoBehaviour
{
    // vida inicial do inimigo
    public float life = 10f;

    // som de morte do inimigo
    public AudioClip deathSound;

    // Audio Source dos efeitos
    AudioSource audioSource;

    float baseLife;
    float currentLife;
    float previousMultiplier = 1f;
    bool isDead;

    void Awake()
    {
        baseLife = life;
        currentLife = life;
        previousMultiplier = 1f;
        ApplyDifficulty(GameSettings.difficultyMultiplier, true);

        audioSource = GetComponent<AudioSource>();
    }

    void OnEnable()
    {
        GameSettings.OnDifficultyChanged += ApplyDifficulty;
    }

    void OnDisable()
    {
        GameSettings.OnDifficultyChanged -= ApplyDifficulty;
    }

    void Start()
    {
        ApplyDifficulty(GameSettings.difficultyMultiplier);
    }

    void ApplyDifficulty(float multiplier)
    {
        ApplyDifficulty(multiplier, false);
    }

    void ApplyDifficulty(float multiplier, bool initialSetup)
    {
        if (baseLife <= 0f)
        {
            baseLife = life;
        }

        if (initialSetup)
        {
            currentLife = baseLife * multiplier;
            life = Mathf.Max(0f, currentLife);
            previousMultiplier = multiplier;
            return;
        }

        float healthPercent = currentLife > 0f && previousMultiplier > 0f
            ? currentLife / (baseLife * previousMultiplier)
            : 1f;

        currentLife = baseLife * multiplier * healthPercent;
        life = Mathf.Max(0f, currentLife);
        previousMultiplier = multiplier;
    }

    // executa quando o inimigo leva dano
    public void GetHit(float damage)
    {
        if (isDead)
            return;

        // reduz vida
        life -= damage;
        currentLife = life;

        // verifica se morreu
        if (life <= 0)
        {
            Die();
            return;
        }

        // reação ao golpe (não interrompe o movimento nem o tiro)
        HitReaction reaction = GetComponentInChildren<HitReaction>();
        if (reaction != null)
            reaction.Play();
    }

    // executa a morte do inimigo
    void Die()
    {
        isDead = true;

        // toca som de morte
        if (
            audioSource != null &&
            deathSound != null
        )
        {
            audioSource.PlayOneShot(deathSound);
        }

        // desativa todos os scripts exceto este
        MonoBehaviour[] scripts =
            GetComponents<MonoBehaviour>();

        foreach (MonoBehaviour script in scripts)
        {
            if (script != this)
            {
                script.enabled = false;
            }
        }

        // desativa colisões
        Collider[] colliders =
            GetComponents<Collider>();

        foreach (Collider col in colliders)
        {
            col.enabled = false;
        }

        // para onde está (sem o NavMeshAgent, não termina o caminho depois de morto)
        NavMeshAgent agent = GetComponent<NavMeshAgent>();
        if (agent != null)
            agent.enabled = false;

        float soundTime = deathSound != null ? deathSound.length : 0f;

        // robô animado: cai no chão e só some depois da animação de morte
        EnemyAnimator enemyAnimator = GetComponentInChildren<EnemyAnimator>();

        if (enemyAnimator != null)
        {
            HitReaction reaction = enemyAnimator.GetComponent<HitReaction>();
            if (reaction != null)
                reaction.Cancel();

            enemyAnimator.Die();
            Invoke(nameof(Remove), Mathf.Max(enemyAnimator.deathDuration, soundTime));
            return;
        }

        // sem modelo animado: esconde e desliga depois do som
        foreach (Renderer rend in GetComponentsInChildren<Renderer>())
        {
            rend.enabled = false;
        }

        // desliga em vez de destruir no meio do combate, o que gera engasgo
        if (soundTime > 0f)
            Invoke(nameof(Remove), soundTime);
        else
            Remove();
    }
    void Remove()
    {
        gameObject.SetActive(false);
    }
}
