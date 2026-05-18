using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public bool IsGameRunning { get; private set; }
    public float GameSpeed { get; private set; }
    public float Score { get; private set; }

    [SerializeField] float initialSpeed = 5f;
    [SerializeField] float maxSpeed = 20f;
    [SerializeField] PlayerController player;
    [SerializeField] ObstacleSpawner spawner;

    int highScore;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        highScore = PlayerPrefs.GetInt("HighScore", 0);
    }

    void Update()
    {
        if (!IsGameRunning) return;
        Score += Time.deltaTime * GameSpeed;
        // Gradually increase speed from initialSpeed to maxSpeed as score grows
        GameSpeed = Mathf.Min(initialSpeed + Score * 0.005f, maxSpeed);
    }

    public void StartGame()
    {
        IsGameRunning = true;
        GameSpeed = initialSpeed;
        Score = 0f;
        player.ResetPlayer();
        spawner.StartSpawning();
        UIManager.Instance.ShowHUD();
    }

    public void GameOver()
    {
        IsGameRunning = false;
        spawner.StopSpawning();
        int scoreInt = Mathf.FloorToInt(Score);
        if (scoreInt > highScore)
        {
            highScore = scoreInt;
            PlayerPrefs.SetInt("HighScore", highScore);
        }
        UIManager.Instance.ShowGameOver(scoreInt, highScore);
    }

    public int GetHighScore() => highScore;
}
