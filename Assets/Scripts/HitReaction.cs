using UnityEngine;

// fica no modelo (Visual), junto do Animator, em todos os personagens:
// ao levar dano toca a animação "Hit" (camada aditiva, por cima de andar, correr e atacar,
// sem interromper nada) e o corpo pisca em vermelho por um instante
public class HitReaction : MonoBehaviour
{
    public const string LayerName = "Hit";
    public const string TriggerName = "Hit";

    public Animator animator;
    // material do piscar (preenchido por Tools > Characters > Setup Damage Animations)
    public Material flashMaterial;
    public float flashTime = 0.09f;
    // intervalo mínimo entre duas reações (dano contínuo não fica piscando sem parar);
    // menor que o tempo entre os dois golpes do combo, para os dois aparecerem
    public float cooldown = 0.25f;

    Renderer[] bodies;
    Material[][] originals;
    Material[][] flashed;
    float nextHit;
    float flashEnd;
    bool flashing;
    float playedAt = float.NegativeInfinity;
    const float duration = 0.35f; // duração da animação "Hit"

    // 0 a 1: quanto o tranco está em andamento (sobe e desce junto com a animação)
    public float Strength
    {
        get
        {
            float t = (Time.time - playedAt) / duration;
            // sobe rápido, segura e solta na segunda metade
            return t >= 0f && t < 1f ? Mathf.Clamp01(Mathf.Min(t / 0.1f, (1f - t) / 0.5f)) : 0f;
        }
    }

    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();

        // só o corpo (malhas com esqueleto): arma, sabre e efeitos ficam como estão
        bodies = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        originals = new Material[bodies.Length][];
        flashed = new Material[bodies.Length][];

        for (int i = 0; i < bodies.Length; i++)
        {
            originals[i] = bodies[i].sharedMaterials;
            flashed[i] = new Material[originals[i].Length];

            for (int j = 0; j < flashed[i].Length; j++)
                flashed[i][j] = flashMaterial;
        }
    }

    public void Play()
    {
        if (!isActiveAndEnabled || Time.time < nextHit)
            return;

        nextHit = Time.time + cooldown;
        playedAt = Time.time;

        if (animator != null)
            animator.SetTrigger(TriggerName);

        SetFlash(true);
        flashEnd = Time.time + flashTime;
    }

    // usado na morte: a animação de morte não pode somar com a de dano
    public void Cancel()
    {
        SetFlash(false);
        playedAt = float.NegativeInfinity;

        if (animator == null || !animator.isActiveAndEnabled)
            return;

        animator.ResetTrigger(TriggerName);

        int layer = animator.GetLayerIndex(LayerName);
        if (layer >= 0)
            animator.Play("Empty", layer, 0f);
    }

    void Update()
    {
        if (flashing && Time.time >= flashEnd)
            SetFlash(false);
    }

    void OnDisable()
    {
        SetFlash(false);
    }

    void SetFlash(bool on)
    {
        if (flashing == on || (on && flashMaterial == null))
            return;

        flashing = on;

        for (int i = 0; i < bodies.Length; i++)
            if (bodies[i] != null)
                bodies[i].sharedMaterials = on ? flashed[i] : originals[i];
    }
}
