// Adapted from these references:
// - "Introduction to AUDIO in Unity" (Brackeys): a Sound list with a name,
//   clip and volume, and one AudioManager that plays sounds by name
//   https://www.youtube.com/watch?v=6OT43pvUyfY
// - AudioSource.PlayOneShot (Unity Scripting API): several short sounds on one source
//   https://docs.unity3d.com/ScriptReference/AudioSource.PlayOneShot.html
// - Button.onClick / UnityEvent.AddListener (Unity Scripting API)
//   https://docs.unity3d.com/ScriptReference/Events.UnityEvent.AddListener.html
// - XR Interaction Toolkit selectEntered / selectExited events (Unity XRI docs)
//   https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/interactable-events.html
// - AudioListener.volume (Unity Scripting API): one master volume for everything
//   https://docs.unity3d.com/ScriptReference/AudioListener-volume.html
// - PlayerPrefs (Unity Scripting API): keeps the volume settings between sessions
//   https://docs.unity3d.com/ScriptReference/PlayerPrefs.html
//
// Plays the background music and every sound effect. Sounds are set up in the
// Inspector (name + clips + volume). Every button gets a click sound by itself:
// Button Rules pick a different sound by the button's name (empty = the
// button's own script plays its sound). Putting clothes on / taking them off
// and picking a garment up also make a sound. Other scripts call
// AudioManager.PlaySound("name"), and Inspector events can call Play("name").
// Each sound belongs to a channel (Sound Effects, Buttons or Buddy). The
// Settings page sets Master / Music / channel volumes and Mute, saved on the phone.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;


public class AudioManager : MonoBehaviour
{
    // The volume sliders on the Settings page
    public enum Channel { Master, Music, Effects, Buttons, Buddy }

    [Serializable]
    public class Sound
    {
        public string name;
        public Channel channel = Channel.Effects;
        // One is picked at random each time, so repeats don't sound robotic
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.3f)] public float pitchVariation = 0.05f;
    }

    [Serializable]
    public class ButtonRule
    {
        // Part of the button's path, e.g. "Button_Back" or "PickerCanvas/Button_"
        public string nameContains;
        // Sound to play; leave empty when the button's script plays its own
        public string sound;
    }

    public static AudioManager Instance { get; private set; }

    [Header("Music")]
    [SerializeField]
    private AudioSource musicSource;

    [SerializeField]
    [Range(0f, 1f)]
    private float musicVolume = 0.35f;

    // soft fade out/in where the track loops, so the restart isn't a jump
    [SerializeField]
    private float loopFadeSeconds = 1.5f;

    [Header("Sound effects")]
    [SerializeField]
    private AudioSource sfxSource;

    [SerializeField]
    private Sound[] sounds;

    [Header("Buttons (first rule that matches wins)")]
    [SerializeField]
    private ButtonRule[] buttonRules;

    [SerializeField]
    private string defaultButtonSound = "click";

    [Header("Clothes")]
    [SerializeField]
    private string clothOnSound = "clothOn";

    [SerializeField]
    private string clothOffSound = "clothOff";

    [SerializeField]
    private string pickUpSound = "pickUp";

    // Cards spawn their buttons and clothes later, so look for new ones now and then
    [SerializeField]
    private float rescanSeconds = 1f;

    private readonly Dictionary<string, Sound> byName = new Dictionary<string, Sound>();
    private readonly HashSet<UnityEngine.Object> hooked = new HashSet<UnityEngine.Object>();

    private void Awake()
    {
        Instance = this;
        foreach (Sound sound in sounds)
        {
            if (!string.IsNullOrEmpty(sound.name)) byName[sound.name] = sound;
        }
    }

    private void Start()
    {
        ApplyMaster();
        if (musicSource != null)
        {
            musicSource.loop = true;
            musicSource.volume = musicVolume * GetVolume(Channel.Music);
            musicSource.Play();
        }
        StartCoroutine(KeepHooking());
    }

    // Music follows its slider; it also dips near the end of the track and comes back at the start
    private void Update()
    {
        if (musicSource == null || musicSource.clip == null || !musicSource.isPlaying) return;
        float fade = 1f;
        if (loopFadeSeconds > 0f)
        {
            float time = musicSource.time;
            float toEnd = musicSource.clip.length - time;
            fade = Mathf.Clamp01(Mathf.Min(time, toEnd) / loopFadeSeconds);
        }
        musicSource.volume = musicVolume * GetVolume(Channel.Music) * fade;
    }

    // ---------- Volume settings (saved with PlayerPrefs) ----------

    public static float GetVolume(Channel channel)
    {
        return PlayerPrefs.GetFloat("Volume_" + channel, 1f);
    }

    public static void SetVolume(Channel channel, float value)
    {
        PlayerPrefs.SetFloat("Volume_" + channel, Mathf.Clamp01(value));
        if (channel == Channel.Master) ApplyMaster();
    }

    public static bool Muted
    {
        get { return PlayerPrefs.GetInt("Volume_Muted", 0) == 1; }
        set { PlayerPrefs.SetInt("Volume_Muted", value ? 1 : 0); ApplyMaster(); }
    }

    // Saves to the phone's storage (call when the Settings page closes)
    public static void SaveSettings()
    {
        PlayerPrefs.Save();
    }

    private static void ApplyMaster()
    {
        AudioListener.volume = Muted ? 0f : GetVolume(Channel.Master);
    }

    // Other scripts: AudioManager.PlaySound("chomp");
    public static void PlaySound(string name)
    {
        if (Instance != null) Instance.Play(name);
    }

    // Plays a sound a little later (for little sequences like the box opening)
    public static void PlaySound(string name, float delay)
    {
        if (Instance != null) Instance.StartCoroutine(Instance.PlayLater(name, delay));
    }

    // Inspector events can call this too
    public void Play(string name)
    {
        if (sfxSource == null || string.IsNullOrEmpty(name)) return;
        if (!byName.TryGetValue(name, out Sound sound) || sound.clips == null || sound.clips.Length == 0)
        {
            Debug.LogWarning("AudioManager: no sound called " + name);
            return;
        }

        AudioClip clip = sound.clips[UnityEngine.Random.Range(0, sound.clips.Length)];
        sfxSource.pitch = 1f + UnityEngine.Random.Range(-sound.pitchVariation, sound.pitchVariation);
        sfxSource.PlayOneShot(clip, sound.volume * GetVolume(sound.channel));
    }

    private IEnumerator PlayLater(string name, float delay)
    {
        yield return new WaitForSeconds(delay);
        Play(name);
    }

    private IEnumerator KeepHooking()
    {
        while (true)
        {
            HookButtons();
            HookClothes();
            yield return new WaitForSeconds(rescanSeconds);
        }
    }

    private void HookButtons()
    {
        foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!hooked.Add(button)) continue;
            string sound = SoundForButton(button.transform);
            if (string.IsNullOrEmpty(sound)) continue;
            button.onClick.AddListener(() => Play(sound));
        }
    }

    private string SoundForButton(Transform button)
    {
        string path = button.name;
        Transform parent = button.parent;
        for (int i = 0; i < 3 && parent != null; i++)
        {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }

        foreach (ButtonRule rule in buttonRules)
        {
            if (!string.IsNullOrEmpty(rule.nameContains) && path.Contains(rule.nameContains)) return rule.sound;
        }
        return defaultButtonSound;
    }

    private void HookClothes()
    {
        // The buddy's sockets: a garment goes on or comes off
        foreach (XRSocketInteractor socket in FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!hooked.Add(socket)) continue;
            socket.selectEntered.AddListener(OnClothOn);
            socket.selectExited.AddListener(OnClothOff);
        }

        // Picking a garment up off its card
        foreach (XRGrabInteractable garment in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!hooked.Add(garment)) continue;
            garment.selectEntered.AddListener(OnPickUp);
        }
    }

    private void OnClothOn(SelectEnterEventArgs args)
    {
        Play(clothOnSound);
    }

    private void OnClothOff(SelectExitEventArgs args)
    {
        // Cancelled = taken off by the game (log out, swapped piece), not by the player
        if (!args.isCanceled) Play(clothOffSound);
    }

    private void OnPickUp(SelectEnterEventArgs args)
    {
        if (!(args.interactorObject is XRSocketInteractor)) Play(pickUpSound);
    }
}
