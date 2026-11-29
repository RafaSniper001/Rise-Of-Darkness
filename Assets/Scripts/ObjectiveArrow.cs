using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// seta de objetivo: com todos os inimigos mortos, aponta para o scanner (botão) que leva à próxima
// fase, e na cena 2 para a nave do Valek. Fora da tela, fica na borda virada para o alvo.
// Se cria sozinha ao abrir o jogo: não precisa colocar nada nas cenas
public class ObjectiveArrow : MonoBehaviour
{
    const float CheckInterval = 0.25f;
    const float ArrowSize = 96f;
    const float EdgeMargin = 110f;
    const float TopMargin = 130f;
    const float BossTopMargin = 260f; // abaixo da barra de vida do boss

    static readonly Color GlowColor = new Color(0.25f, 0.75f, 1f);
    static readonly Color LabelColor = new Color(0.82f, 0.92f, 1f);

    Canvas canvas;
    CanvasGroup group;
    RectTransform arrow;
    TextMeshProUGUI label;

    Transform target;
    Vector3 targetPoint;
    Vector3 targetBase;
    InGameHUD hud;
    float side = 1f;
    float nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("ObjectiveArrow");
        DontDestroyOnLoad(go);
        go.AddComponent<ObjectiveArrow>();
    }

    void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1; // atrás do HUD e da pausa

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        group = gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;

        var image = new GameObject("Seta", typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(transform, false);
        image.sprite = ChevronSprite();
        image.raycastTarget = false;
        arrow = image.rectTransform;
        arrow.sizeDelta = new Vector2(ArrowSize, ArrowSize);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        target = null;
        group.alpha = 0f;

        // espera os inimigos da fase serem criados antes de procurar o objetivo
        nextCheck = Time.unscaledTime + 1f;
    }

    void Update()
    {
        if (Time.unscaledTime < nextCheck)
            return;

        nextCheck = Time.unscaledTime + CheckInterval;
        FindTarget();
    }

    void FindTarget()
    {
        Transform found = null;
        string text = null;

        if (GameObject.FindGameObjectWithTag("Enemy") == null)
        {
            // o próximo scanner entre fases é o de menor checkpoint que ainda não foi atingido
            FinalButton next = null;
            foreach (FinalButton button in FindObjectsByType<FinalButton>(FindObjectsSortMode.None))
            {
                if (!button.Activated && (next == null || button.nextCheckpoint < next.nextCheckpoint))
                    next = button;
            }

            if (next != null)
            {
                found = next.transform;
                text = "Ataque o scanner";
            }
            else
            {
                NextSceneButton exit = FindFirstObjectByType<NextSceneButton>();
                ShipVictory ship = FindFirstObjectByType<ShipVictory>();

                if (exit != null && !exit.Activated)
                {
                    found = exit.transform;
                    text = "Ataque o scanner";
                }
                else if (ship != null)
                {
                    found = ship.transform;
                    text = "Volte para sua nave";
                }
            }
        }

        if (found == target)
            return;

        target = found;
        if (target == null)
            return;

        // na nave, mira no gatilho da cabine (onde o jogador precisa encostar), não no topo do casco
        SphereCollider cockpit = target.GetComponent<ShipVictory>() != null
            ? target.GetComponent<SphereCollider>()
            : null;
        Bounds bounds = cockpit != null ? cockpit.bounds : BoundsOf(target);
        targetPoint = cockpit != null
            ? bounds.center + Vector3.up * 2f
            : new Vector3(bounds.center.x, bounds.max.y + 0.6f, bounds.center.z);
        targetBase = cockpit != null
            ? bounds.center + Vector3.down * 2f
            : new Vector3(bounds.center.x, bounds.min.y - 0.2f, bounds.center.z);
        CreateLabel();
        if (label != null)
            label.text = text;
    }

    // tamanho do alvo (do que aparece na tela ou, sem malha, do colisor)
    static Bounds BoundsOf(Transform t)
    {
        Bounds? bounds = null;

        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || !r.enabled)
                continue;

            if (bounds == null)
                bounds = r.bounds;
            else
            {
                Bounds b = bounds.Value;
                b.Encapsulate(r.bounds);
                bounds = b;
            }
        }

        if (bounds == null)
        {
            Collider col = t.GetComponentInChildren<Collider>();
            if (col == null)
                return new Bounds(t.position, Vector3.one);

            bounds = col.bounds;
        }

        return bounds.Value;
    }

    // o texto usa a mesma fonte do HUD (a das vidas)
    void CreateLabel()
    {
        hud = FindFirstObjectByType<InGameHUD>();
        TMP_FontAsset font = hud != null && hud.livesText != null ? hud.livesText.font : null;

        if (label == null)
        {
            label = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(transform, false);
            label.rectTransform.sizeDelta = new Vector2(520f, 40f);
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            label.characterSpacing = 10f;
            label.fontSize = 24f;
            label.color = LabelColor;
            label.raycastTarget = false;
        }

        if (font != null)
            label.font = font;

        label.outlineWidth = 0.2f;
        label.outlineColor = new Color32(0, 10, 30, 255);
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;

        // some na pausa
        if (target == null || cam == null || Time.timeScale == 0f)
        {
            group.alpha = 0f;
            return;
        }

        group.alpha = 1f;

        float scale = canvas.scaleFactor;
        float margin = EdgeMargin * scale;
        float pulse = Mathf.Sin(Time.unscaledTime * 5f);

        Vector3 screen = cam.WorldToScreenPoint(targetPoint);
        Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 half = center - new Vector2(margin, margin);

        bool bossBar = hud != null && hud.enemyHealthSlider != null &&
            hud.enemyHealthSlider.gameObject.activeInHierarchy;

        // limite de cima das setas na borda (distância do centro)
        float up = center.y - (bossBar ? BossTopMargin : TopMargin) * scale;

        bool visible = screen.z > 0f &&
            Mathf.Abs(screen.x - center.x) <= half.x &&
            screen.y >= 0f && screen.y <= Screen.height;

        // lado do alvo olhando só a direção horizontal da câmera: não muda ao inclinar a câmera
        Vector3 flat = Quaternion.Inverse(Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f)) *
            (targetPoint - cam.transform.position);

        Vector2 position;
        Vector2 direction;

        if (visible)
        {
            // em cima do alvo, apontando para baixo; se não couber (alvo no alto da tela),
            // vai para baixo dele apontando para cima: nunca aponta para longe do alvo
            float room = Screen.height - (bossBar ? 110f : 0f) * scale;
            float offset = (ArrowSize * 0.5f + pulse * 10f) * scale;

            if (screen.y + 150f * scale <= room)
            {
                direction = Vector2.down;
                position = (Vector2)screen + Vector2.up * offset;
            }
            else
            {
                direction = Vector2.up;
                position = (Vector2)cam.WorldToScreenPoint(targetBase) + Vector2.down * offset;
                position.y = Mathf.Clamp(position.y, center.y - half.y, center.y + up);
            }
        }
        else if (flat.z < 0f)
        {
            // atrás: seta de lado, mostrando para onde virar (de frente para trás, mantém o lado)
            if (Mathf.Abs(flat.x) > 0.25f * Mathf.Abs(flat.z))
                side = Mathf.Sign(flat.x);

            direction = new Vector2(side, 0f);
            position = center + direction * (half.x + pulse * 10f * scale) +
                Vector2.up * (Screen.height * 0.12f);
        }
        else
        {
            // à frente, fora da tela: aponta na direção em que ele está (cima, baixo ou lado)
            if (screen.z > 0f)
            {
                direction = (Vector2)screen - center;
            }
            else
            {
                Vector3 local = cam.transform.InverseTransformPoint(targetPoint);
                direction = new Vector2(local.x, local.y);
            }

            if (screen.z > 0f && Mathf.Abs(screen.x - center.x) <= half.x)
            {
                // saiu só por cima ou por baixo: fica na borda, na mesma coluna do alvo
                direction = new Vector2(0f, Mathf.Sign(direction.y));
                position = new Vector2(screen.x,
                    center.y + direction.y * ((direction.y > 0f ? up : half.y) + pulse * 10f * scale));
            }
            else
            {
                direction.Normalize();

                float reach = Mathf.Min(
                    half.x / Mathf.Max(Mathf.Abs(direction.x), 0.001f),
                    (direction.y > 0f ? up : half.y) / Mathf.Max(Mathf.Abs(direction.y), 0.001f));

                position = center + direction * (reach + pulse * 10f * scale);
            }
        }

        arrow.position = position;
        arrow.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f);
        arrow.localScale = Vector3.one * (1f + pulse * 0.06f);

        if (label != null)
        {
            // o texto fica do lado de dentro da seta, sem sair da tela
            // (de lado, afasta pela largura do texto para não passar por cima da seta)
            float halfWidth = label.preferredWidth * 0.5f * scale + 16f * scale;
            float gap = Mathf.Min(
                (halfWidth + 50f * scale) / Mathf.Max(Mathf.Abs(direction.x), 0.001f),
                75f * scale / Mathf.Max(Mathf.Abs(direction.y), 0.001f));
            Vector2 text = position - direction * gap;
            text.x = Mathf.Clamp(text.x, halfWidth, Screen.width - halfWidth);
            label.rectTransform.position = text;
        }
    }

    // duas pontas de seta (para baixo) com núcleo claro e brilho azul, como os painéis do HUD
    static Sprite ChevronSprite()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;

        var pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);

                float distance = Mathf.Min(
                    Chevron(p, 102f),
                    Chevron(p, 64f));

                float core = Mathf.Clamp01(8f - distance);
                float rim = Mathf.Clamp01(11f - distance);
                float glow = Mathf.Clamp01(1f - (distance - 8f) / 16f);

                Color color = Color.Lerp(GlowColor, Color.white, core * 0.85f);
                color.a = Mathf.Max(rim, glow * glow * 0.7f);
                pixels[y * size + x] = color;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    static float Chevron(Vector2 p, float top)
    {
        var tip = new Vector2(64f, top - 34f);

        return Mathf.Min(
            Segment(p, new Vector2(28f, top), tip),
            Segment(p, tip, new Vector2(100f, top)));
    }

    static float Segment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
