using UnityEngine;

public class Shuriken : MonoBehaviour
{
    public float speed = 20f;
    public int damage = 25;
    private Rigidbody2D rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Start()
    {
        Destroy(gameObject, 3f);
    }

    public void SetDirection(float direction)
    {
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(direction * speed, 0f);
        }

        if (direction < 0)
            transform.localScale = new Vector3(-1, 1, 1);
        else
            transform.localScale = new Vector3(1, 1, 1);
    }

    void OnTriggerEnter2D(Collider2D hitInfo)
    {
        Enemy enemy = hitInfo.GetComponent<Enemy>();

        if (enemy == null)
        {
            enemy = hitInfo.GetComponentInParent<Enemy>();
        }

        if (enemy != null)
        {
            enemy.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        if (hitInfo.CompareTag("Player")) return;

        if (hitInfo.isTrigger) return;

        Destroy(gameObject);
    }
}