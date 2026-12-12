using UnityEngine;
using System.Collections;

public class FlyingPlatform : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float speed = 2f;
    [SerializeField] private float height = 1f;

    [Header("Audio Settings")]
    [SerializeField] private AudioClip platformSound;
    [SerializeField] private float soundRange = 10f;
    [Range(0f, 1f)]
    [SerializeField] private float maxVolume = 0.5f;

    private Vector3 startPos;
    private Rigidbody2D rb;
    private AudioSource audioSource;
    private Transform playerTransform;

    private void Start()
    {
        startPos = transform.position;
        rb = GetComponent<Rigidbody2D>();

        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.clip = platformSound;
        audioSource.loop = true;
        audioSource.playOnAwake = false;
        audioSource.volume = 0;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
    }

    private void Update()
    {
        if (playerTransform != null && platformSound != null)
        {
            float distance = Vector2.Distance(transform.position, playerTransform.position);

            if (distance < soundRange)
            {
                if (!audioSource.isPlaying)
                {
                    audioSource.Play();
                }

                float volumeLevel = 1 - (distance / soundRange);
                audioSource.volume = volumeLevel * maxVolume;
            }
            else
            {
                if (audioSource.isPlaying)
                {
                    audioSource.Stop();
                }
            }
        }
    }

    private void FixedUpdate()
    {
        float newY = startPos.y + Mathf.Sin(Time.time * speed) * height;
        Vector2 nextPosition = new Vector2(startPos.x, newY);
        rb.MovePosition(nextPosition);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            collision.transform.SetParent(transform);
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player") && gameObject.activeInHierarchy)
        {
            StartCoroutine(SafeUnparent(collision.transform));
        }
    }

    private IEnumerator SafeUnparent(Transform playerTransform)
    {
        yield return new WaitForEndOfFrame();

        if (playerTransform != null)
        {
            playerTransform.SetParent(null);
        }
    }
}