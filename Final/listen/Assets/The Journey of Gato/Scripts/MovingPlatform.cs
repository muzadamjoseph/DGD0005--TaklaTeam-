using UnityEngine;
using System.Collections;

public class MovingPlatform : MonoBehaviour
{
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            collision.transform.SetParent(this.transform);
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player") && gameObject.activeInHierarchy)
        {
            StartCoroutine(WaitAndUnparent(collision.transform));
        }
    }

    IEnumerator WaitAndUnparent(Transform playerTransform)
    {
        yield return new WaitForEndOfFrame();

        if (playerTransform != null)
        {
            playerTransform.SetParent(null);
        }
    }
}