using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] float jumpForce = 12f;
    [SerializeField] LayerMask groundLayer;
    [SerializeField] Transform groundCheck;
    [SerializeField] float groundCheckRadius = 0.15f;
    [SerializeField] int maxJumps = 2;

    Rigidbody2D rb;
    SpriteRenderer sr;
    bool isDead;
    int jumpCount;
    Vector3 startPosition;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        startPosition = transform.position;
    }

    void Update()
    {
        if (isDead) return;

        bool isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        if (isGrounded) jumpCount = 0;

        bool jumpPressed = Input.GetKeyDown(KeyCode.Space)
                        || Input.GetKeyDown(KeyCode.UpArrow)
                        || Input.GetMouseButtonDown(0);

        if (!GameManager.Instance.IsGameRunning)
        {
            if (jumpPressed) GameManager.Instance.StartGame();
            return;
        }

        if (jumpPressed && jumpCount < maxJumps) Jump();

        // Tilt sprite slightly upward on ascent, downward on descent
        float tilt = Mathf.Clamp(rb.linearVelocity.y * 2f, -30f, 30f);
        transform.rotation = Quaternion.Euler(0f, 0f, tilt);
    }

    void Jump()
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        jumpCount++;
    }

    void OnCollisionEnter2D(Collision2D col)
    {
        if (col.gameObject.CompareTag("Obstacle") && !isDead)
        {
            isDead = true;
            rb.linearVelocity = Vector2.zero;
            sr.color = Color.red;
            GameManager.Instance.GameOver();
        }
    }

    public void ResetPlayer()
    {
        isDead = false;
        transform.position = startPosition;
        transform.rotation = Quaternion.identity;
        rb.linearVelocity = Vector2.zero;
        sr.color = Color.white;
    }
}
