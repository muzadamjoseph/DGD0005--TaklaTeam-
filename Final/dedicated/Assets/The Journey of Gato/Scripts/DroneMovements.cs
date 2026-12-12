using UnityEngine;

public class DroneMovement : MonoBehaviour
{
    public float yukseklikMesafe = 2f;
    public float hiz = 2f;

    [Header("Audio Settings")]
    public AudioSource audioSource;
    public AudioClip flySound;
    [Range(0f, 1f)] public float volume = 0.5f;
    public float minDistance = 1f;
    public float maxDistance = 10f;

    private Vector3 baslangicPozisyonu;
    private Rigidbody2D rb;

    void Start()
    {
        baslangicPozisyonu = transform.position;
        rb = GetComponent<Rigidbody2D>();

        if (rb == null) rb = gameObject.AddComponent<Rigidbody2D>();

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        if (audioSource != null && flySound != null)
        {
            audioSource.clip = flySound;
            audioSource.volume = volume;
            audioSource.loop = true;

            audioSource.spatialBlend = 1.0f;
            audioSource.minDistance = minDistance;
            audioSource.maxDistance = maxDistance;
            audioSource.rolloffMode = AudioRolloffMode.Linear;

            audioSource.Play();
        }
    }

    void FixedUpdate()
    {
        float yeniY = baslangicPozisyonu.y + Mathf.Sin(Time.time * hiz) * yukseklikMesafe;
        Vector2 yeniPozisyon = new Vector2(baslangicPozisyonu.x, yeniY);

        rb.MovePosition(yeniPozisyon);
    }
}