using UnityEngine;
using System.Collections;

public class EndGamePortal : MonoBehaviour
{
    [Header("Portal Settings")]
    [SerializeField] private AudioClip portalSound;
    [SerializeField] private float waitBeforeQuit = 1f;

    private bool hasTriggered = false;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered) return;

        if (other.CompareTag("Player"))
        {
            hasTriggered = true;
            StartCoroutine(QuitGameSequence());
        }
    }

    private IEnumerator QuitGameSequence()
    {
        if (portalSound != null)
        {
            AudioSource.PlayClipAtPoint(portalSound, transform.position);
        }

        yield return new WaitForSeconds(waitBeforeQuit);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
    }
}