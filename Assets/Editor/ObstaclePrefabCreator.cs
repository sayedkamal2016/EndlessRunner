#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Run Tools > Endless Runner > Create Obstacle Prefabs to auto-generate
/// three obstacle prefabs (short, tall, and floating) in Assets/Prefabs/.
/// Assign them to ObstacleSpawner > Obstacle Prefabs in the scene.
/// </summary>
public static class ObstaclePrefabCreator
{
    [MenuItem("Tools/Endless Runner/Create Obstacle Prefabs")]
    public static void Create()
    {
        System.IO.Directory.CreateDirectory("Assets/Prefabs");

        MakePrefab("ObstacleShort",   new Color(0.85f, 0.2f, 0.2f), new Vector3(0.6f, 1.2f, 1f), -2.4f);
        MakePrefab("ObstacleTall",    new Color(0.85f, 0.3f, 0.1f), new Vector3(0.6f, 2.0f, 1f), -2.0f);
        MakePrefab("ObstacleFlying",  new Color(0.6f,  0.1f, 0.8f), new Vector3(0.8f, 0.6f, 1f), -1.0f);

        AssetDatabase.Refresh();
        Debug.Log("[ObstaclePrefabCreator] 3 obstacle prefabs created in Assets/Prefabs/");
        EditorUtility.DisplayDialog("Prefabs Created",
            "3 obstacle prefabs created in Assets/Prefabs/.\n\nSelect the ObstacleSpawner in the scene and drag them into the Obstacle Prefabs array.", "OK");
    }

    static void MakePrefab(string name, Color color, Vector3 scale, float y)
    {
        var go = new GameObject(name);
        go.tag = "Obstacle";
        go.transform.position = new Vector3(12f, y, 0f);
        go.transform.localScale = scale;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sr.color = color;

        var col = go.AddComponent<BoxCollider2D>();
        col.size = Vector2.one;

        go.AddComponent<Obstacle>();

        string path = $"Assets/Prefabs/{name}.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
    }
}
#endif
