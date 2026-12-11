// Adapted from these references:
// - "Add toggles and sliders" (Unity Learn): a Slider's On Value Changed event
//   drives the volume, and the slider starts at the current volume
//   https://learn.unity.com/tutorial/add-toggles-and-sliders-1
// - "How to Work with Audio Mixers and Volume Settings in Unity" (GameDev Academy):
//   separate Master / Music / SFX sliders, loaded back from PlayerPrefs
//   https://gamedevacademy.org/unity-audio-settings-tutorial/
// - Slider.SetValueWithoutNotify (Unity Scripting API)
//   https://docs.unity3d.com/Packages/com.unity.ugui@2.0/api/UnityEngine.UI.Slider.html
//
// The Sound settings sheet. Each slider's On Value Changed (set in the Inspector)
// calls SetMaster / SetMusic / SetEffects / SetButtons / SetBuddy. Moving a
// slider plays a little sample from that channel so you can hear the level.
// Mute turns everything off without losing the slider positions.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


public class SoundSettings : MonoBehaviour
{
    [Serializable]
    public class Row
    {
        public AudioManager.Channel channel;
        public Slider slider;
        public TMP_Text valueText;
        // Played while you drag (empty = none, e.g. Music you can already hear)
        public string sampleSound;
    }

    [SerializeField]
    private GameObject sheet;

    [SerializeField]
    private Row[] rows;

    [Header("Mute switch")]
    [SerializeField]
    private Image muteTrack;

    [SerializeField]
    private RectTransform muteKnob;

    [SerializeField]
    private Color muteOnColour = new Color(1f, 0.42f, 0.36f);

    [SerializeField]
    private Color muteOffColour = new Color(0.92f, 0.87f, 0.83f);

    [SerializeField]
    private float knobTravel = 22f;

    [SerializeField]
    private CanvasGroup slidersGroup;

    // So dragging doesn't fire a sample every frame
    [SerializeField]
    private float sampleGap = 0.18f;

    private float lastSample;

    public void Open()
    {
        sheet.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        AudioManager.SaveSettings();
        sheet.SetActive(false);
    }

    // Slider events (On Value Changed, Dynamic float)
    public void SetMaster(float value) { Set(AudioManager.Channel.Master, value); }
    public void SetMusic(float value) { Set(AudioManager.Channel.Music, value); }
    public void SetEffects(float value) { Set(AudioManager.Channel.Effects, value); }
    public void SetButtons(float value) { Set(AudioManager.Channel.Buttons, value); }
    public void SetBuddy(float value) { Set(AudioManager.Channel.Buddy, value); }

    public void ToggleMute()
    {
        AudioManager.Muted = !AudioManager.Muted;
        Refresh();
    }

    // Everything back to full, sound on
    public void ResetAll()
    {
        foreach (Row row in rows)
        {
            AudioManager.SetVolume(row.channel, 1f);
        }
        AudioManager.Muted = false;
        Refresh();
        AudioManager.PlaySound("saved");
    }

    private void Set(AudioManager.Channel channel, float value)
    {
        AudioManager.SetVolume(channel, value);
        Row row = Find(channel);
        if (row == null) return;
        ShowValue(row, value);

        if (!string.IsNullOrEmpty(row.sampleSound) && Time.unscaledTime - lastSample > sampleGap)
        {
            lastSample = Time.unscaledTime;
            AudioManager.PlaySound(row.sampleSound);
        }
    }

    private void Refresh()
    {
        foreach (Row row in rows)
        {
            float value = AudioManager.GetVolume(row.channel);
            if (row.slider != null) row.slider.SetValueWithoutNotify(value);
            ShowValue(row, value);
        }

        bool muted = AudioManager.Muted;
        if (muteTrack != null) muteTrack.color = muted ? muteOnColour : muteOffColour;
        if (muteKnob != null) muteKnob.anchoredPosition = new Vector2(muted ? knobTravel : -knobTravel, 0f);
        // Sliders fade out while muted so it's clear they're not doing anything
        if (slidersGroup != null) slidersGroup.alpha = muted ? 0.45f : 1f;
    }

    private void ShowValue(Row row, float value)
    {
        if (row.valueText != null) row.valueText.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    private Row Find(AudioManager.Channel channel)
    {
        foreach (Row row in rows)
        {
            if (row.channel == channel) return row;
        }
        return null;
    }
}
