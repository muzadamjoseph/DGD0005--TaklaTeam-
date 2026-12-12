// Gato: Fish Grab - two volume knobs (music, effects) and mute. Saved on this computer.
using UnityEngine;

public static class GameAudio
{
    private static bool _loaded;
    private static float _music = 0.5f, _sfx = 0.8f;
    private static bool _muted;

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        _music = PlayerPrefs.GetFloat("musicVolume", 0.5f);
        _sfx = PlayerPrefs.GetFloat("sfxVolume", 0.8f);
        _muted = PlayerPrefs.GetInt("muted", 0) == 1;
    }

    public static float MusicSetting { get { Load(); return _music; } set { Load(); _music = Mathf.Clamp01(value); PlayerPrefs.SetFloat("musicVolume", _music); } }
    public static float SfxSetting   { get { Load(); return _sfx; }   set { Load(); _sfx = Mathf.Clamp01(value);   PlayerPrefs.SetFloat("sfxVolume", _sfx); } }
    public static bool Muted         { get { Load(); return _muted; } set { Load(); _muted = value;                PlayerPrefs.SetInt("muted", value ? 1 : 0); } }

    /// multiply every sound effect volume by this
    public static float Sfx => Muted ? 0f : SfxSetting;
    /// multiply the music volume by this
    public static float Music => Muted ? 0f : MusicSetting;
}
