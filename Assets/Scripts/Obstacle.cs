using UnityEngine;

public class Obstacle : MonoBehaviour
{
    [SerializeField] float destroyX = -15f;

    void Update()
    {
        if (!GameManager.Instance.IsGameRunning) return;
        transform.Translate(Vector3.left * GameManager.Instance.GameSpeed * Time.deltaTime);
        if (transform.position.x < destroyX)
            ObstacleSpawner.Instance.Remove(this);
    }
}
