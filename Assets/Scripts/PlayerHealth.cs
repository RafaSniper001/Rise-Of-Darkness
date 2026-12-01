using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    public float maxHealth = 100f;
    public float currentHealth;

    public string defeatScene = "DefeatScene";
    public int maxLives = 3;

    public AudioClip deathSound;

    public float respawnLockTime = 0.3f;

    AudioSource audioSource;
    Rigidbody rb;

    bool isDead = false;
    bool isInvulnerable = false;
    PlayerMovement movement;

    static int deathCount = 0;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        rb = GetComponent<Rigidbody>();
        movement = GetComponent<PlayerMovement>();

        // guarda o estado 4 vezes por segundo, em vez de todo quadro
        InvokeRepeating(nameof(SaveState), 0.25f, 0.25f);

        if (GameSaveManager.ShouldLoadSavedGame &&
            GameSaveManager.HasSave())
        {
            currentHealth =
                GameSaveManager.GetHealth(maxHealth);

            int livesRemaining =
                GameSaveManager.GetLives(maxLives);

            deathCount =
                maxLives - livesRemaining;

            deathCount =
                Mathf.Clamp(
                    deathCount,
                    0,
                    maxLives - 1
                );

            if (CheckpointManager.instance != null)
            {
                Vector3 checkpointPosition =
                    GroundedCheckpointPosition();

                if (rb != null)
                {
                    rb.position = checkpointPosition;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                else
                {
                    transform.position = checkpointPosition;
                }
            }
        }
        else if (GameManager.instance != null &&
                 GameManager.instance.HasSavedPlayerState())
        {
            currentHealth =
                GameManager.instance.savedHealth;
        }
        else
        {
            currentHealth = maxHealth;
        }

        currentHealth =
            Mathf.Clamp(
                currentHealth,
                0f,
                maxHealth
            );
    }


    void OnDestroy()
    {
        SaveState();
    }

    void SaveState()
    {
        if (GameManager.instance == null)
            return;

        if (isDead)
            return;

        if (movement == null)
            return;

        GameManager.instance.SavePlayerState(
            currentHealth,
            movement.currentStamina,
            GetLivesRemaining()
        );
    }

    public void TakeDamage(float damage)
    {
        if (isDead || isInvulnerable)
            return;

        currentHealth -= damage;

        if (currentHealth <= 0f)
        {
            KillPlayer();
            return;
        }

        HitReaction reaction = GetComponentInChildren<HitReaction>();
        if (reaction != null)
            reaction.Play();
    }

    // cápsulas de cura dos objetos quebrados
    public void Heal(float amount)
    {
        if (isDead)
            return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
    }

    public void KillPlayer()
    {
        if (isDead || isInvulnerable)
            return;

        currentHealth = 0f;
        isDead = true;
        isInvulnerable = true;

        StartCoroutine(Die());
    }

    IEnumerator Die()
    {
        deathCount++;

        LockPlayer();

        HitReaction reaction = GetComponentInChildren<HitReaction>();
        if (reaction != null)
            reaction.Cancel();

        PlayerAnimator playerAnimator =
            GetComponentInChildren<PlayerAnimator>();

        if (playerAnimator != null)
            playerAnimator.SetDead(true);

        // espera o som e a animação de morte terminarem
        float wait =
            playerAnimator != null
                ? playerAnimator.deathDuration
                : 0f;

        if (deathSound != null &&
            audioSource != null)
        {
            audioSource.PlayOneShot(deathSound);
            wait = Mathf.Max(wait, deathSound.length);
        }

        if (wait > 0f)
            yield return new WaitForSeconds(wait);

        if (deathCount >= maxLives)
        {
            deathCount = 0;

            if (GameManager.instance != null)
            {
                GameManager.instance.ClearPlayerState();
            }

            SceneManager.LoadScene(defeatScene);
            yield break;
        }

        yield return StartCoroutine(Respawn());
    }

    IEnumerator Respawn()
    {
        Vector3 checkpointPosition =
            GroundedCheckpointPosition();

        if (rb != null)
        {
            rb.isKinematic = true;
        }

        transform.position = checkpointPosition;

        if (rb != null)
            rb.position = checkpointPosition;

        Physics.SyncTransforms();

        PlayerMovement playerMovement =
            GetComponent<PlayerMovement>();

        // se morreu no ar (caindo ou empurrado), o "no chão" ficou parado
        // em "no ar" durante a morte e renasceria com a animação de queda
        if (playerMovement != null)
            playerMovement.RefreshGround();

        PlayerAnimator playerAnimator =
            GetComponentInChildren<PlayerAnimator>();

        if (playerAnimator != null)
            playerAnimator.SetDead(false);

        currentHealth = maxHealth;

        if (playerMovement != null)
        {
            playerMovement.ResetStamina();
        }

        PlayerPower playerPower =
            GetComponent<PlayerPower>();

        if (playerPower != null)
        {
            playerPower.ResetPower();
        }

        SaveState();

        yield return new WaitForSeconds(
            respawnLockTime
        );

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        UnlockPlayer();

        isDead = false;
        isInvulnerable = false;
    }

    // checkpoint com o player apoiado no chão (renasce de pé, sem cair)
    Vector3 GroundedCheckpointPosition()
    {
        Vector3 checkpointPosition =
            CheckpointManager.instance
                .GetCurrentCheckpointPosition();

        PlayerMovement playerMovement =
            GetComponent<PlayerMovement>();

        if (playerMovement == null)
            return checkpointPosition;

        return playerMovement.GetGroundedPosition(checkpointPosition);
    }

    void LockPlayer()
    {
        foreach (MonoBehaviour script in GetComponents<MonoBehaviour>())
        {
            if (script != this)
                script.enabled = false;
        }

        foreach (Collider col in GetComponents<Collider>())
        {
            col.enabled = false;
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
    }

    void UnlockPlayer()
    {
        foreach (Collider col in GetComponents<Collider>())
        {
            col.enabled = true;
        }

        foreach (MonoBehaviour script in GetComponents<MonoBehaviour>())
        {
            if (script != this)
                script.enabled = true;
        }
    }

    public int GetLivesRemaining()
    {
        return maxLives - deathCount;
    }

    public static void ResetLives()
    {
        deathCount = 0;
    }
}