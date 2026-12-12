using UnityEngine;
using TMPro;
using System.Collections;

public class NPCDialogue : MonoBehaviour
{
    [Header("Squash & Stretch Settings")]
    public float animationSpeed = 10f;
    public float scaleIntensity = 0.05f;

    [Header("Typewriter Settings")]
    public float typingSpeed = 0.05f;

    [Header("Audio Settings")]
    public AudioSource audioSource;
    public AudioClip npcVoiceClip;
    [Range(1, 5)] public int audioFrequency = 2;

    [Header("Dialogue UI")]
    public GameObject dialoguePanel;
    public TextMeshProUGUI dialogueText;
    [TextArea(3, 10)]
    public string[] lines;

    private Vector3 originalScale;
    private bool isTalking = false;
    private bool isPlayerInRange = false;
    private bool isTyping = false;
    private int lineIndex = 0;
    private Coroutine typingCoroutine;

    void Start()
    {
        originalScale = transform.localScale;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
    }

    void Update()
    {
        if (isPlayerInRange && Input.GetKeyDown(KeyCode.F))
        {
            if (!isTalking)
            {
                StartDialogue();
            }
            else if (isTyping)
            {
                CompleteTextInstantly();
            }
            else
            {
                DisplayNextLine();
            }
        }

        if (isTalking)
        {
            float sin = Mathf.Sin(Time.time * animationSpeed);
            float newY = originalScale.y + sin * scaleIntensity;
            float newX = originalScale.x - sin * (scaleIntensity * 0.5f);
            transform.localScale = new Vector3(newX, newY, originalScale.z);
        }
        else
        {
            transform.localScale = Vector3.Lerp(transform.localScale, originalScale, Time.deltaTime * 10f);
        }
    }

    public void StartDialogue()
    {
        isTalking = true;
        lineIndex = 0;
        if (dialoguePanel != null) dialoguePanel.SetActive(true);
        DisplayNextLine();
    }

    void DisplayNextLine()
    {
        if (lineIndex < lines.Length)
        {
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            typingCoroutine = StartCoroutine(TypeLine(lines[lineIndex]));
            lineIndex++;
        }
        else
        {
            EndDialogue();
        }
    }

    IEnumerator TypeLine(string line)
    {
        isTyping = true;
        dialogueText.text = "";
        int charCount = 0;

        foreach (char letter in line.ToCharArray())
        {
            dialogueText.text += letter;

            if (audioSource != null && npcVoiceClip != null)
            {
                if (charCount % audioFrequency == 0 && letter != ' ')
                {
                    audioSource.pitch = Random.Range(0.9f, 1.1f);
                    audioSource.PlayOneShot(npcVoiceClip);
                }
            }
            charCount++;

            yield return new WaitForSeconds(typingSpeed);
        }
        isTyping = false;
    }

    void CompleteTextInstantly()
    {
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        dialogueText.text = lines[lineIndex - 1];
        isTyping = false;
    }

    void EndDialogue()
    {
        isTalking = false;
        isTyping = false;

        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        if (audioSource != null) audioSource.Stop();

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = false;
            EndDialogue();
        }
    }
}