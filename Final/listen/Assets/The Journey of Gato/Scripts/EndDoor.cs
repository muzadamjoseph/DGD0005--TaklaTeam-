using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class EndDoor : MonoBehaviour
{
    public Sprite openDoorSprite;
    public string sceneToLoad;
    public float delayDuration = 1f;

    public AudioSource audioSource;
    public AudioClip openSound;

    private bool isOpened = false;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player") && !isOpened)
        {
            PlayerController player = collision.gameObject.GetComponent<PlayerController>();

            if (player != null && player.keyCount > 0)
            {
                StartCoroutine(OpenAndLoadLevel(player));
            }
        }
    }

    IEnumerator OpenAndLoadLevel(PlayerController player)
    {
        isOpened = true;
        player.UseKey();

        GetComponent<SpriteRenderer>().sprite = openDoorSprite;

        if (audioSource != null && openSound != null)
        {
            audioSource.PlayOneShot(openSound);
        }

        player.SavePlayerData();

        yield return new WaitForSeconds(delayDuration);
        SceneManager.LoadScene(sceneToLoad);
    }
}