using UnityEngine;

// Scrolls background layers at different speeds for a parallax effect.
public class ParallaxBackground : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float parallaxFactor = 0.3f;

    void Update()
    {
        if (!GameManager.Instance.IsGameRunning) return;
        float move = GameManager.Instance.GameSpeed * parallaxFactor * Time.deltaTime;
        transform.Translate(Vector3.left * move);
    }
}
