// Gato: Fish Grab - keeps the music at its own volume times the player's music setting.
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class GameMusic : MonoBehaviour
{
    [SerializeField] private float baseVolume = 0.12f;
    private AudioSource _src;

    private void Awake() => _src = GetComponent<AudioSource>();
    private void Update() => _src.volume = baseVolume * GameAudio.Music;
}
