#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Run Tools > Endless Runner > Setup Scene once after opening the project.
/// It programmatically creates the MainScene with all GameObjects wired up.
/// </summary>
public static class SceneSetup
{
    const string ScenePath = "Assets/Scenes/MainScene.unity";

    [MenuItem("Tools/Endless Runner/Setup Scene")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ── Camera ────────────────────────────────────────────────────────────
        var camGO = new GameObject("Main Camera");
        var cam = camGO.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.backgroundColor = new Color(0.2f, 0.6f, 0.9f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        camGO.AddComponent<AudioListener>();
        camGO.tag = "MainCamera";
        camGO.transform.position = new Vector3(0, 1.5f, -10);

        // ── Ground layer ──────────────────────────────────────────────────────
        int groundLayer = CreateLayer("Ground");

        // ── Ground (3 tiles for looping) ──────────────────────────────────────
        var groundParent = new GameObject("Ground");
        groundParent.AddComponent<GroundScroller>();

        for (int i = 0; i < 3; i++)
        {
            var tile = CreateColoredQuad($"GroundTile_{i}", new Color(0.2f, 0.7f, 0.2f));
            tile.transform.SetParent(groundParent.transform);
            tile.transform.localScale = new Vector3(20f, 1f, 1f);
            tile.transform.position = new Vector3(i * 20f - 10f, -3.5f, 0f);
            tile.layer = groundLayer;
            var bc = tile.AddComponent<BoxCollider2D>();
            bc.size = Vector2.one;
        }

        // ── Player ────────────────────────────────────────────────────────────
        var playerGO = CreateColoredQuad("Player", new Color(0.95f, 0.6f, 0.1f));
        playerGO.transform.position = new Vector3(-4f, -2.5f, 0f);
        playerGO.transform.localScale = new Vector3(0.8f, 0.8f, 1f);

        var rb = playerGO.AddComponent<Rigidbody2D>();
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var playerCol = playerGO.AddComponent<BoxCollider2D>();
        playerCol.size = Vector2.one * 0.9f;

        // Ground check child
        var groundCheck = new GameObject("GroundCheck");
        groundCheck.transform.SetParent(playerGO.transform);
        groundCheck.transform.localPosition = new Vector3(0f, -0.55f, 0f);

        var pc = playerGO.AddComponent<PlayerController>();
        SerializedObject pcSO = new(pc);
        pcSO.FindProperty("groundCheck").objectReferenceValue = groundCheck.transform;
        pcSO.FindProperty("groundLayer").intValue = 1 << groundLayer;
        pcSO.ApplyModifiedProperties();

        // ── Obstacle spawner (empty) ──────────────────────────────────────────
        var spawnerGO = new GameObject("ObstacleSpawner");
        spawnerGO.AddComponent<ObstacleSpawner>();

        // ── Game Manager ─────────────────────────────────────────────────────
        var gmGO = new GameObject("GameManager");
        var gm = gmGO.AddComponent<GameManager>();
        SerializedObject gmSO = new(gm);
        gmSO.FindProperty("player").objectReferenceValue = pc;
        gmSO.FindProperty("spawner").objectReferenceValue = spawnerGO.GetComponent<ObstacleSpawner>();
        gmSO.ApplyModifiedProperties();

        // ── Canvas / UI ───────────────────────────────────────────────────────
        var canvasGO = new GameObject("Canvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGO.AddComponent<CanvasScaler>();
        canvasGO.AddComponent<GraphicRaycaster>();

        // EventSystem
        var esGO = new GameObject("EventSystem");
        esGO.AddComponent<UnityEngine.EventSystems.EventSystem>();
        esGO.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

        // Start panel
        var startPanel = CreatePanel(canvasGO.transform, "StartPanel", new Color(0, 0, 0, 0.6f));
        CreateLabel(startPanel.transform, "TitleText", "ENDLESS RUNNER", 48, new Vector2(0, 60));
        CreateLabel(startPanel.transform, "HintText", "Press SPACE or Click to Start", 24, new Vector2(0, -20));

        // HUD panel
        var hudPanel = CreatePanel(canvasGO.transform, "HUDPanel", Color.clear);
        hudPanel.SetActive(false);
        var scoreText = CreateLabel(hudPanel.transform, "ScoreText", "000000", 36, new Vector2(0, 0));
        RectTransform scoreTR = scoreText.GetComponent<RectTransform>();
        scoreTR.anchorMin = scoreTR.anchorMax = new Vector2(0.5f, 1f);
        scoreTR.pivot = new Vector2(0.5f, 1f);
        scoreTR.anchoredPosition = new Vector2(0, -20);

        // Game Over panel
        var overPanel = CreatePanel(canvasGO.transform, "GameOverPanel", new Color(0, 0, 0, 0.7f));
        overPanel.SetActive(false);
        CreateLabel(overPanel.transform, "GameOverTitle", "GAME OVER", 48, new Vector2(0, 80));
        var goScore  = CreateLabel(overPanel.transform, "GameOverScore", "Score: 000000", 30, new Vector2(0, 10));
        var goHigh   = CreateLabel(overPanel.transform, "HighScoreText", "Best:  000000", 30, new Vector2(0, -30));
        CreateRestartButton(overPanel.transform, new Vector2(0, -90));

        // UIManager
        var uiGO = new GameObject("UIManager");
        var ui = uiGO.AddComponent<UIManager>();
        SerializedObject uiSO = new(ui);
        uiSO.FindProperty("startPanel").objectReferenceValue   = startPanel;
        uiSO.FindProperty("hudPanel").objectReferenceValue     = hudPanel;
        uiSO.FindProperty("gameOverPanel").objectReferenceValue = overPanel;
        uiSO.FindProperty("scoreText").objectReferenceValue    = scoreText.GetComponent<TextMeshProUGUI>();
        uiSO.FindProperty("gameOverScoreText").objectReferenceValue = goScore.GetComponent<TextMeshProUGUI>();
        uiSO.FindProperty("highScoreText").objectReferenceValue = goHigh.GetComponent<TextMeshProUGUI>();
        uiSO.ApplyModifiedProperties();

        // Save scene
        System.IO.Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();

        Debug.Log("[SceneSetup] MainScene created at " + ScenePath + ". Assign obstacle prefabs to ObstacleSpawner!");
        EditorUtility.DisplayDialog("Scene Setup Complete",
            "MainScene created!\n\nNext steps:\n" +
            "1. Create obstacle prefabs in Assets/Prefabs/ with the Obstacle script and BoxCollider2D tagged 'Obstacle'\n" +
            "2. Assign them to ObstacleSpawner > Obstacle Prefabs array\n" +
            "3. Press Play!", "OK");
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    static GameObject CreateColoredQuad(string name, Color color)
    {
        var go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sr.color = color;
        return go;
    }

    static GameObject CreatePanel(Transform parent, string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        return go;
    }

    static GameObject CreateLabel(Transform parent, string name, string text, int size, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(600, size * 1.5f);
        return go;
    }

    static void CreateRestartButton(Transform parent, Vector2 pos)
    {
        var go = new GameObject("RestartButton");
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = new Color(0.2f, 0.8f, 0.3f);
        var btn = go.AddComponent<Button>();
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(200, 50);

        var labelGO = new GameObject("Label");
        labelGO.transform.SetParent(go.transform, false);
        var tmp = labelGO.AddComponent<TextMeshProUGUI>();
        tmp.text = "RESTART";
        tmp.fontSize = 24;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        var lrt = labelGO.GetComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.sizeDelta = Vector2.zero;
    }

    static int CreateLayer(string layerName)
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("layers");
        for (int i = 8; i < 32; i++)
        {
            var layer = layers.GetArrayElementAtIndex(i);
            if (layer.stringValue == layerName) return i;
            if (string.IsNullOrEmpty(layer.stringValue))
            {
                layer.stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                return i;
            }
        }
        Debug.LogWarning("No free layer slot for: " + layerName);
        return 0;
    }
}
#endif
