using UnityEngine;
using System.Collections;

public abstract class Enemy : MonoBehaviour
{
    [Header("Base Settings")]
    [SerializeField] protected float movementSpeed = 3f;
    [SerializeField] protected int damageAmount = 1;
    [SerializeField] protected int maxHealth = 100;

    [Header("Combat Settings")]
    [SerializeField] protected float attackCooldown = 1.5f;
    [SerializeField] protected float hitDelay = 0.4f;       // Vurma animasyonunun tam ortasi (Hasar ani)
    [SerializeField] protected float attackRange = 1.2f;    // Kirmizi Cemberin Buyuklugu (Menzil)

    protected float lastAttackTime = -999f;
    public bool isAttacking = false;

    protected int currentHealth;
    protected Rigidbody2D rb;
    protected Animator animator;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        currentHealth = maxHealth;
    }

    public abstract void Move();

    private void FixedUpdate()
    {
        Move();
    }

    public void TakeDamage(int damage)
    {
        currentHealth -= damage;
        if (currentHealth <= 0) Die();
    }

    protected virtual void Die()
    {
        if (animator != null) animator.SetTrigger("Die");
        rb.linearVelocity = Vector2.zero;
        GetComponent<Collider2D>().enabled = false;
        Destroy(gameObject, 0.5f);
    }

    protected void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            if (Time.time >= lastAttackTime + attackCooldown && !isAttacking)
            {
                StartCoroutine(AttackRoutine(collision.gameObject));
            }
        }
    }

    protected IEnumerator AttackRoutine(GameObject playerObj)
    {
        isAttacking = true;
        lastAttackTime = Time.time;
        rb.linearVelocity = Vector2.zero; // Dur

        if (animator != null) animator.SetTrigger("Attack");

        // Vurma anina kadar bekle (Kilicin inmesi)
        yield return new WaitForSeconds(hitDelay);

        // --- KRITIK KONTROL ---
        // Oyuncu hala sahnede mi ve hala KIRMIZI CEMBERIN icinde mi?
        if (playerObj != null)
        {
            float distance = Vector2.Distance(transform.position, playerObj.transform.position);

            // Eger mesafe, belirledigimiz menzilden kucukse hasar ver
            if (distance <= attackRange)
            {
                PlayerController player = playerObj.GetComponent<PlayerController>();
                if (player != null) player.TakeDamage(damageAmount);
            }
        }

        // Animasyonun geri kalani icin bekle
        yield return new WaitForSeconds(0.5f);
        isAttacking = false;
    }

    // --- GORSELLESTIRME (DEBUG) ---
    // Scene ekraninda kirmizi bir cember cizer
    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}