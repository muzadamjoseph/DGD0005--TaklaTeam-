using UnityEngine;

public class DoorOpener : MonoBehaviour
{
    private Animator animator;
    public AudioSource audioSource;
    public AudioClip openSound;

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void PlayOpenAnimation()
    {
        if (animator != null)
        {
            animator.SetTrigger("Open");
        }

        if (audioSource != null && openSound != null)
        {
            audioSource.PlayOneShot(openSound);
        }
    }
}