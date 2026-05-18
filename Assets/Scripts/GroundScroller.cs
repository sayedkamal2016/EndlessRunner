using UnityEngine;

// Loops a set of child ground tiles to create an infinite scrolling ground.
public class GroundScroller : MonoBehaviour
{
    [SerializeField] float tileWidth = 20f;

    Transform[] tiles;

    void Awake()
    {
        tiles = new Transform[transform.childCount];
        for (int i = 0; i < transform.childCount; i++)
            tiles[i] = transform.GetChild(i);
    }

    void Update()
    {
        if (!GameManager.Instance.IsGameRunning) return;
        float move = GameManager.Instance.GameSpeed * Time.deltaTime;
        foreach (var tile in tiles)
        {
            tile.Translate(Vector3.left * move);
            if (tile.position.x < -tileWidth)
                tile.position += Vector3.right * tileWidth * tiles.Length;
        }
    }
}
