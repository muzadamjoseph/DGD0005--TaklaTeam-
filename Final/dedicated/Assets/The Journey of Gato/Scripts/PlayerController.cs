using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerController : MonoBehaviour
{
    [Header("Game Session")]
    public bool isNewGame = false;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 10f;
    public float dusmeSiniri = -10f;

    [Header("Entry Settings")]
    public float launchForceX = 5f;
    public float launchForceY = 8f;
    public DoorOpener startDoor;
    private bool isControllable = false;

    [Header("Combat Settings")]
    public Transform firePoint;
    public GameObject bulletPrefab;
    public float attackRate = 2f;
    private float nextAttackTime = 0f;
    public bool canShoot = false;

    [Header("Status & UI")]
    [SerializeField] private int maxHealth = 100;
    private int currentHealth;
    private bool isInvincible = false;
    public int keyCount = 0;
    public Image healthBarFill;
    public GameObject gameOverPanel;

    [Header("UI & Inventory")]
    [SerializeField] private TextMeshProUGUI scoreText;
    private List<string> collectedItemsLog = new List<string>();
    private int score = 0;

    [Header("Audio Settings")]
    public AudioSource audioSource;
    public AudioClip jumpSound;
    public AudioClip footstepSound;
    public AudioClip throwSound;
    public float footstepInterval = 0.4f;
    private float nextFootstepTime = 0f;

    [Header("Components")]
    public Animator animator;
    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private bool isGrounded;
    private float horizontalInput;

    [SerializeField] private Transform groundCheck;
    [SerializeField] private LayerMask groundLayer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Start()
    {
        Time.timeScale = 1f;

        if (isNewGame)
        {
            PlayerPrefs.DeleteKey("PlayerHealth_V2");
            PlayerPrefs.DeleteKey("PlayerScore_V2");
            PlayerPrefs.DeleteKey("CanShoot_V2");

            canShoot = false;
            score = 0;
            currentHealth = maxHealth;
            UpdateUI();
        }
        else
        {
            LoadPlayerData();
            currentHealth = maxHealth;
            SavePlayerData();
        }

        UpdateHealthBar();

        if (startDoor == null)
        {
            isControllable = true;
        }
    }

    public void StartGameSequence()
    {
        StartCoroutine(EntrySequence());
    }

    private IEnumerator EntrySequence()
    {
        isControllable = false;

        if (startDoor != null)
        {
            startDoor.gameObject.SetActive(true);
            yield return new WaitForSeconds(0.1f);
            startDoor.PlayOpenAnimation();
        }

        yield return new WaitForSeconds(0.5f);

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(launchForceX, launchForceY);
            if (audioSource != null && jumpSound != null) audioSource.PlayOneShot(jumpSound);
        }

        if (animator != null) animator.SetBool("IsJumping", true);

        yield return new WaitUntil(() => isGrounded && rb.linearVelocity.y <= 0.1f);

        if (animator != null) animator.SetBool("IsJumping", false);

        yield return new WaitForSeconds(0.2f);
        isControllable = true;
    }

    public void SavePlayerData()
    {
        PlayerPrefs.SetInt("PlayerHealth_V2", currentHealth);
        PlayerPrefs.SetInt("PlayerScore_V2", score);
        PlayerPrefs.SetInt("CanShoot_V2", canShoot ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void LoadPlayerData()
    {
        currentHealth = PlayerPrefs.GetInt("PlayerHealth_V2", maxHealth);
        score = PlayerPrefs.GetInt("PlayerScore_V2", 0);

        int canShootInt = PlayerPrefs.GetInt("CanShoot_V2", 0);
        canShoot = (canShootInt == 1);

        UpdateUI();
    }

    private void Update()
    {
        if (Time.timeScale == 0) return;
        if (!isControllable) return;

        horizontalInput = Input.GetAxis("Horizontal");

        if (Time.time >= nextAttackTime)
        {
            if (Input.GetKeyDown(KeyCode.E) && isGrounded && canShoot)
            {
                Shoot();
                nextAttackTime = Time.time + 1f / attackRate;
            }
        }

        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            rb.AddForce(Vector2.up * jumpForce, ForceMode2D.Impulse);
            if (audioSource != null && jumpSound != null) audioSource.PlayOneShot(jumpSound);
        }

        if (isGrounded && Mathf.Abs(horizontalInput) > 0.1f)
        {
            if (Time.time >= nextFootstepTime)
            {
                if (audioSource != null && footstepSound != null)
                {
                    audioSource.pitch = Random.Range(0.9f, 1.1f);
                    audioSource.PlayOneShot(footstepSound);
                    audioSource.pitch = 1f;
                }
                nextFootstepTime = Time.time + footstepInterval;
            }
        }

        if (horizontalInput > 0)
        {
            spriteRenderer.flipX = false;
            if (firePoint.localPosition.x < 0) firePoint.localPosition = new Vector3(-firePoint.localPosition.x, firePoint.localPosition.y, firePoint.localPosition.z);
        }
        else if (horizontalInput < 0)
        {
            spriteRenderer.flipX = true;
            if (firePoint.localPosition.x > 0) firePoint.localPosition = new Vector3(-firePoint.localPosition.x, firePoint.localPosition.y, firePoint.localPosition.z);
        }

        if (animator != null)
        {
            animator.SetFloat("Speed", Mathf.Abs(horizontalInput));
            animator.SetBool("IsJumping", !isGrounded);
        }

        if (transform.position.y < dusmeSiniri) Die();
    }

    private void FixedUpdate()
    {
        if (isControllable && rb != null)
        {
            rb.linearVelocity = new Vector2(horizontalInput * moveSpeed, rb.linearVelocity.y);
        }

        if (groundCheck != null)
        {
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, 0.2f, groundLayer);
        }
    }

    void Shoot()
    {
        if (animator != null) animator.Play("Attack", -1, 0f);

        if (audioSource != null && throwSound != null)
        {
            audioSource.PlayOneShot(throwSound);
        }

        if (firePoint != null && bulletPrefab != null)
        {
            GameObject bullet = Instantiate(bulletPrefab, firePoint.position, Quaternion.identity);
            float moveDir = spriteRenderer.flipX ? -1f : 1f;
            if (bullet.TryGetComponent<Shuriken>(out Shuriken shuriken)) shuriken.SetDirection(moveDir);
        }
    }

    public void EnableShuriken()
    {
        canShoot = true;
        PlayerPrefs.SetInt("CanShoot_V2", 1);
        PlayerPrefs.Save();
    }

    public void TakeDamage(int damage)
    {
        if (isInvincible) return;

        currentHealth -= damage;
        UpdateHealthBar();

        if (currentHealth <= 0) Die();
        else StartCoroutine(BecomeInvincibleRoutine());
    }

    void UpdateHealthBar()
    {
        if (healthBarFill != null)
        {
            healthBarFill.fillAmount = (float)currentHealth / maxHealth;
        }
    }

    private IEnumerator BecomeInvincibleRoutine()
    {
        isInvincible = true;
        Color originalColor = spriteRenderer.color;
        spriteRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, 0.5f);

        yield return new WaitForSeconds(2f);

        spriteRenderer.color = originalColor;
        isInvincible = false;
    }

    public void AddScore(int amount, string itemName)
    {
        score += amount;
        collectedItemsLog.Add(itemName);
        UpdateUI();
    }

    public void AddKey() => keyCount++;
    public void UseKey() { if (keyCount > 0) keyCount--; }
    private void UpdateUI() { if (scoreText != null) scoreText.text = "Score: " + score; }

    private void Die()
    {
        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        Time.timeScale = 0f;
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        isNewGame = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        ICollectible collectible = other.GetComponent<ICollectible>();
        if (collectible != null) collectible.Collect();
    }
}