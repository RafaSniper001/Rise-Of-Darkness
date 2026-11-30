using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// ferramentas da Etapa 3 (menu Tools > Etapa 3): LOD, evento do tiro dos robôs,
// botão Créditos no menu, botão Reiniciar na pausa e nome da empresa da build
public static class Etapa3Setup
{
    const string LodFolder = "Assets/Objects/LOD";
    // modelos com pelo menos tantos triângulos ganham uma versão simplificada
    const int MinTriangles = 600;

    [MenuItem("Tools/Etapa 3/Aplicar tudo")]
    public static void Run()
    {
        PlayerSettings.companyName = "Mateus Artur e Rafael Nascimento";
        ShotEvent();
        Lods();
        CreditsButton();
        RestartButtons();
        AssetDatabase.SaveAssets();
        Debug.Log("ETAPA3 pronto");
    }

    // ---------- Animation Event do tiro ----------

    static void ShotEvent()
    {
        const string path = "Assets/Characters/Robot/Animations/Firing Rifle.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;

        foreach (var clip in clips)
        {
            var events = clip.events.Where(e => e.functionName != "OnShotFrame").ToList();
            // tempo normalizado: logo no começo, quando a arma dispara
            events.Add(new AnimationEvent { functionName = "OnShotFrame", time = 0.08f });
            clip.events = events.OrderBy(e => e.time).ToArray();
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        Debug.Log("ETAPA3 evento de tiro em " + clips.Length + " clipe(s)");
    }

    // ---------- LOD ----------

    static void Lods()
    {
        Directory.CreateDirectory(LodFolder);
        var cache = new Dictionary<Mesh, Mesh>();

        // robôs (modelo animado, várias cópias na sala)
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Objects" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset.GetComponent<Chase>() == null)
                continue;

            var root = PrefabUtility.LoadPrefabContents(path);
            int made = 0;
            var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (root.GetComponentInChildren<LODGroup>(true) == null && skins.Length > 0)
            {
                var near = new List<Renderer>();
                var far = new List<Renderer>();
                foreach (var skin in skins)
                {
                    if (skin.name.EndsWith("_LOD1"))
                        continue;

                    near.Add(skin);
                    Mesh simple = Simplify(skin.sharedMesh, cache, 44);
                    if (simple == null)
                    {
                        far.Add(skin);
                        continue;
                    }

                    var go = new GameObject(skin.name + "_LOD1");
                    go.transform.SetParent(skin.transform.parent, false);
                    go.transform.SetLocalPositionAndRotation(skin.transform.localPosition, skin.transform.localRotation);
                    go.transform.localScale = skin.transform.localScale;
                    var copy = go.AddComponent<SkinnedMeshRenderer>();
                    copy.sharedMesh = simple;
                    copy.sharedMaterials = skin.sharedMaterials;
                    copy.bones = skin.bones;
                    copy.rootBone = skin.rootBone;
                    copy.localBounds = skin.localBounds;
                    far.Add(copy);
                    made++;
                }

                var group = root.AddComponent<LODGroup>();
                group.SetLODs(new[]
                {
                    new LOD(0.09f, near.ToArray()),
                    new LOD(0.01f, far.ToArray()),
                });
                group.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log("ETAPA3 LOD robô " + path + " malhas simplificadas=" + made);
        }

        // objetos de cenário das duas cenas
        foreach (string sceneName in new[] { "Scene 1", "Scene 2" })
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + sceneName + ".unity");
            int groups = 0;
            long before = 0, after = 0;

            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !renderer.enabled ||
                    renderer.GetComponentInParent<PlayerMovement>() != null)
                    continue;
                if (renderer.GetComponentInParent<LODGroup>() != null)
                    continue;

                Mesh mesh = filter.sharedMesh;
                int triangles = Triangles(mesh);
                // peças enormes (casco, chão) ocupam a tela toda: nunca trocariam de nível
                if (triangles < MinTriangles || renderer.bounds.size.magnitude > 25f)
                    continue;

                Mesh simple = Simplify(mesh, cache, 18);
                if (simple == null)
                    continue;

                var go = new GameObject(renderer.name + "_LOD1");
                go.transform.SetParent(renderer.transform, false);
                go.layer = renderer.gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = simple;
                var copy = go.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = renderer.shadowCastingMode;
                if (renderer.gameObject.isStatic)
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);

                var group = renderer.gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[]
                {
                    new LOD(0.10f, new Renderer[] { renderer }),
                    new LOD(0.01f, new Renderer[] { copy }),
                });
                group.RecalculateBounds();

                groups++;
                before += triangles;
                after += Triangles(simple);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("ETAPA3 LOD " + sceneName + " objetos=" + groups + " triangulos " + before + " -> " + after);
        }
    }

    static int Triangles(Mesh mesh)
    {
        int total = 0;
        for (int s = 0; s < mesh.subMeshCount; s++)
            total += (int)mesh.GetIndexCount(s) / 3;
        return total;
    }

    // simplificação por agrupamento de vértices: junta os que caem na mesma célula de uma grade
    static Mesh Simplify(Mesh source, Dictionary<Mesh, Mesh> cache, int cells)
    {
        if (source == null || Triangles(source) < 600)
            return null;
        if (cache.TryGetValue(source, out Mesh done))
            return done;

        var mesh = Object.Instantiate(source);
        var vertices = source.vertices;
        var normals = source.normals;
        Bounds bounds = source.bounds;
        float cell = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) / cells;

        var map = new Dictionary<(int, int, int, int), int>();
        var remap = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = (vertices[i] - bounds.min) / cell;
            // vértices virados para lados diferentes continuam separados (quinas)
            int side = 0;
            if (normals.Length == vertices.Length)
            {
                Vector3 n = normals[i];
                Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                side = a.x > a.y && a.x > a.z ? (n.x > 0 ? 0 : 1) : a.y > a.z ? (n.y > 0 ? 2 : 3) : (n.z > 0 ? 4 : 5);
            }
            var key = (Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z), side);
            if (!map.TryGetValue(key, out int first))
                map[key] = first = i;
            remap[i] = first;
        }

        mesh.indexFormat = source.indexFormat;
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var old = source.GetTriangles(s);
            var list = new List<int>(old.Length);
            for (int i = 0; i < old.Length; i += 3)
            {
                int a = remap[old[i]], b = remap[old[i + 1]], c = remap[old[i + 2]];
                if (a != b && b != c && a != c)
                {
                    list.Add(a);
                    list.Add(b);
                    list.Add(c);
                }
            }
            mesh.SetTriangles(list, s, false);
        }

        // só vale a pena se reduzir de verdade
        if (Triangles(mesh) > Triangles(source) * 0.75f)
        {
            Object.DestroyImmediate(mesh);
            cache[source] = null;
            return null;
        }

        mesh.name = source.name + "_LOD1";
        string file = LodFolder + "/" + string.Join("_", mesh.name.Split(Path.GetInvalidFileNameChars())) + ".asset";
        AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(file));
        cache[source] = mesh;
        return mesh;
    }

    // ---------- menus ----------

    static void CreditsButton()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        var canvas = GameObject.Find("Canvas").transform;
        var controller = Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
        var exit = (RectTransform)canvas.Find("ExitButton");

        if (canvas.Find("CreditsButton") != null)
            return;

        var credits = Object.Instantiate(exit.gameObject, canvas).GetComponent<RectTransform>();
        credits.name = "CreditsButton";
        exit.anchoredPosition += new Vector2(0f, -100f);
        SetButton(credits, "Créditos", controller.ShowCredits);

        // painel por cima de tudo, desligado até clicar em Créditos
        var panel = new GameObject("Creditos", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(canvas, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0.012f, 0.018f, 0.05f, 1f);

        var sample = canvas.Find("Instrucoes").GetComponentsInChildren<TMP_Text>(true);
        var heading = sample.First(t => t.name.StartsWith("Titulo"));
        var bodyText = sample.First(t => t.name.StartsWith("Texto"));

        var title = Object.Instantiate(heading, rect);
        title.name = "Titulo";
        title.text = "Créditos";
        title.fontSize = 56f;
        title.alignment = TextAlignmentOptions.Center;
        Place(title.rectTransform, new Vector2(0f, 400f), new Vector2(1200f, 80f));

        var text = Object.Instantiate(bodyText, rect);
        text.name = "Texto";
        text.fontSize = 30f;
        text.alignment = TextAlignmentOptions.Top;
        text.text =
            "<color=#9FD8FF>Equipe</color>\n" +
            "Mateus Artur Santos: montagem das cenas, assets, programação, IA, animações, interface, áudio e otimização\n" +
            "Rafael Araújo Nascimento: construção de assets\n\n" +
            "<color=#9FD8FF>Assets de terceiros</color>\n" +
            "Personagens e animações: Mixamo (Adobe)\n" +
            "Modelos de cenário: Kenney (CC0)  •  Texturas de metal: ambientCG (CC0)\n" +
            "Fontes Orbitron e Rajdhani: Google Fonts (SIL OFL)\n" +
            "Efeitos sonoros: Freesound  •  Músicas: compostas pelo grupo no BeepBox\n" +
            "Artes do menu e das telas e céu estrelado: geradas com ChatGPT\n" +
            "Textura da caixa: Dreamstime\n\n" +
            "Projeto da Faculdade de Nova Serrana";
        Place(text.rectTransform, new Vector2(0f, 0f), new Vector2(1500f, 660f));

        var back = Object.Instantiate(exit.gameObject, rect).GetComponent<RectTransform>();
        back.name = "VoltarButton";
        Place(back, new Vector2(0f, -420f), exit.sizeDelta);
        SetButton(back, "Voltar", controller.HideCredits);

        controller.creditsPanel = panel;
        panel.SetActive(false);
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("ETAPA3 créditos no menu");
    }

    static void RestartButtons()
    {
        foreach (string sceneName in new[] { "Scene 1", "Scene 2" })
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + sceneName + ".unity");
            var pause = GameObject.Find("PauseCanvas").transform.Find("PauseMenu");
            var controller = Object.FindAnyObjectByType<InGameController>(FindObjectsInactive.Include);
            if (pause.Find("RestartButton") != null)
                continue;

            var menu = (RectTransform)pause.Find("MainMenuButton");
            var quit = (RectTransform)pause.Find("QuitButton");
            var restart = Object.Instantiate(menu.gameObject, pause).GetComponent<RectTransform>();
            restart.name = "RestartButton";
            restart.SetSiblingIndex(menu.GetSiblingIndex());
            SetButton(restart, "Reiniciar", controller.Restart);

            // Reiniciar ocupa o lugar do Voltar ao Menu; os dois de baixo descem
            Vector2 step = quit.anchoredPosition - menu.anchoredPosition;
            menu.anchoredPosition += step;
            quit.anchoredPosition += step;

            // a arte e a moldura crescem só para baixo, para o quarto botão caber dentro
            foreach (string frame in new[] { "Arte", "Moldura" })
                if (pause.Find(frame) is RectTransform f)
                    f.offsetMin += new Vector2(0f, step.y);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("ETAPA3 reiniciar em " + sceneName);
        }
    }

    static void SetButton(RectTransform button, string label, UnityEngine.Events.UnityAction action)
    {
        var b = button.GetComponent<Button>();
        b.onClick = new Button.ButtonClickedEvent();
        UnityEventTools.AddPersistentListener(b.onClick, action);
        var text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
            text.text = label;
    }

    static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
