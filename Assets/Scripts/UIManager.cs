using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Panels")]
    [SerializeField] GameObject startPanel;
    [SerializeField] GameObject hudPanel;
    [SerializeField] GameObject gameOverPanel;

    [Header("HUD")]
    [SerializeField] TextMeshProUGUI scoreText;

    [Header("Game Over")]
    [SerializeField] TextMeshProUGUI gameOverScoreText;
    [SerializeField] TextMeshProUGUI highScoreText;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start() => ShowStart();

    void Update()
    {
        if (GameManager.Instance.IsGameRunning && scoreText != null)
            scoreText.text = Mathf.FloorToInt(GameManager.Instance.Score).ToString("D6");
    }

    public void ShowStart()
    {
        SetPanels(start: true, hud: false, over: false);
    }

    public void ShowHUD()
    {
        SetPanels(start: false, hud: true, over: false);
    }

    public void ShowGameOver(int score, int best)
    {
        SetPanels(start: false, hud: false, over: true);
        if (gameOverScoreText != null) gameOverScoreText.text = $"Score: {score:D6}";
        if (highScoreText != null)     highScoreText.text     = $"Best:  {best:D6}";
    }

    public void OnRestartButton()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void SetPanels(bool start, bool hud, bool over)
    {
        if (startPanel   != null) startPanel.SetActive(start);
        if (hudPanel     != null) hudPanel.SetActive(hud);
        if (gameOverPanel != null) gameOverPanel.SetActive(over);
    }
}
