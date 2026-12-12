using UnityEngine;

public class Key : MonoBehaviour, ICollectible
{
    [SerializeField] private float süzülmeHizi = 2f;
    [SerializeField] private float süzülmeMesafe = 0.25f;

    public AudioSource audioSource;
    public AudioClip collectSound;

    private Vector3 baslangicPozisyonu;
    private bool isCollected = false;

    private void Start()
    {
        baslangicPozisyonu = transform.position;
    }

    private void Update()
    {
        if (isCollected) return;

        float yeniY = baslangicPozisyonu.y + Mathf.Sin(Time.time * süzülmeHizi) * süzülmeMesafe;
        transform.position = new Vector3(transform.position.x, yeniY, transform.position.z);
    }

    public void Collect()
    {
        if (isCollected) return;
        isCollected = true;

        PlayerController player = Object.FindFirstObjectByType<PlayerController>();

        if (player != null)
        {
            player.AddKey();
        }

        if (audioSource != null && collectSound != null)
        {
            audioSource.PlayOneShot(collectSound);
        }

        if (GetComponent<SpriteRenderer>() != null) GetComponent<SpriteRenderer>().enabled = false;
        if (GetComponent<Collider2D>() != null) GetComponent<Collider2D>().enabled = false;

        float delay = (collectSound != null) ? collectSound.length : 0f;
        Destroy(gameObject, delay);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            Collect();
        }
    }
}