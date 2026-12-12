using System.Collections;
using UnityEngine;
using UnityEngine.Video;

public class IntroManager : MonoBehaviour
{
    [Header("Bilesenler")]
    public VideoPlayer introVideo;
    public GameObject videoEkrani;
    public PlayerController player;
    public GameObject uiCanvas;
    public AudioSource backgroundMusic;

    private bool isWaitingForInput = false;

    IEnumerator Start()
    {
        if (player != null) player.gameObject.SetActive(false);
        if (uiCanvas != null) uiCanvas.SetActive(false);

        if (videoEkrani != null) videoEkrani.SetActive(true);

        if (introVideo != null)
        {
            introVideo.isLooping = false;
            introVideo.Prepare();

            while (!introVideo.isPrepared)
            {
                yield return null;
            }

            introVideo.Play();

            yield return new WaitForSeconds((float)introVideo.length);

            OnVideoFinished();
        }
    }

    void OnVideoFinished()
    {
        if (introVideo != null) introVideo.Pause();
        isWaitingForInput = true;
    }

    void Update()
    {
        if (isWaitingForInput && Input.GetKeyDown(KeyCode.F))
        {
            StartCoroutine(StartGameRoutine());
        }
    }

    IEnumerator StartGameRoutine()
    {
        isWaitingForInput = false;

        if (introVideo != null) introVideo.gameObject.SetActive(false);
        if (videoEkrani != null) videoEkrani.SetActive(false);

        if (backgroundMusic != null) backgroundMusic.Play();

        if (player != null)
        {
            player.gameObject.SetActive(true);
            yield return new WaitForSeconds(0.1f);
            player.StartGameSequence();
        }

        if (uiCanvas != null) uiCanvas.SetActive(true);
    }
}