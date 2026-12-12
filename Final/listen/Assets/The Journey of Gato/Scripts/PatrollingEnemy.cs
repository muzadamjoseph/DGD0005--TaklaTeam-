using UnityEngine;

public class PatrollingEnemy : Enemy
{
    [SerializeField] private float patrolDistance = 5f;

    private Vector3 startPosition;
    private int direction = 1;

    protected override void Awake()
    {
        base.Awake();
        startPosition = transform.position;
    }

    public override void Move()
    {
        if (isAttacking)
        {
            rb.linearVelocity = Vector2.zero;
            if (animator != null) animator.SetBool("IsWalking", false);
            return;
        }

        float distanceFromStart = transform.position.x - startPosition.x;

        if (direction > 0 && distanceFromStart >= patrolDistance)
        {
            direction = -1;
        }
        else if (direction < 0 && distanceFromStart <= -patrolDistance)
        {
            direction = 1;
        }

        rb.linearVelocity = new Vector2(direction * movementSpeed, rb.linearVelocity.y);

        if (animator != null)
        {
            bool isMoving = Mathf.Abs(rb.linearVelocity.x) > 0.1f;
            animator.SetBool("IsWalking", isMoving);
        }

        if (direction > 0)
        {
            transform.localScale = new Vector3(-Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        }
        else
        {
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        }
    }
}