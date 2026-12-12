using UnityEngine;
using TMPro;
using System.Collections;

public class ShurikenPickup : MonoBehaviour, ICollectible
{
    [Header("Floating Settings")]
    public float amplitude = 0.25f;
    public float frequency = 2f;
    public float rotationSpeed = 100f;

    [Header("Info Popup Settings")]
    public GameObject infoCanvas;
    public float displayTime = 2f;
    public float animationSpeed = 5f;

    [Header("Audio Settings")]
    public AudioSource audioSource;
    public AudioClip pickupSound;

    private Vector3 startPos;
    private Vector3 originalCanvasScale;
    private bool isCollected = false;

    void Start()
    {
        startPos = transform.position;
        if (infoCanvas != null)
        {
            originalCanvasScale = infoCanvas.transform.localScale;
            infoCanvas.transform.localScale = Vector3.zero;
            infoCanvas.SetActive(false);
        }
    }

    void Update()
    {
        if (!isCollected)
        {
            float newY = startPos.y + Mathf.Sin(Time.time * frequency) * amplitude;
            transform.position = new Vector3(startPos.x, newY, startPos.z);
        }
    }

    public void Collect()
    {
        if (isCollected) return;
        isCollected = true;

        PlayerController player = Object.FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            player.EnableShuriken();
            player.AddScore(50, "Shuriken Skill");

            if (audioSource != null && pickupSound != null)
            {
                audioSource.PlayOneShot(pickupSound);
            }

            if (GetComponent<SpriteRenderer>() != null) GetComponent<SpriteRenderer>().enabled = false;
            if (GetComponent<Collider2D>() != null) GetComponent<Collider2D>().enabled = false;

            StartCoroutine(AnimatePopup());
        }
    }

    IEnumerator AnimatePopup()
    {
        if (infoCanvas == null) yield break;

        infoCanvas.SetActive(true);

        float t = 0;
        while (t < 1)
        {
            t += Time.deltaTime * animationSpeed;
            infoCanvas.transform.localScale = Vector3.Lerp(Vector3.zero, originalCanvasScale, t);
            yield return null;
        }

        yield return new WaitForSeconds(displayTime);

        t = 0;
        while (t < 1)
        {
            t += Time.deltaTime * animationSpeed;
            infoCanvas.transform.localScale = Vector3.Lerp(originalCanvasScale, Vector3.zero, t);
            yield return null;
        }

        infoCanvas.SetActive(false);
        Destroy(gameObject);
    }
}