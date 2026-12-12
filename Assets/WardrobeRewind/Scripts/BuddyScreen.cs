// The Buddy tab: the buddy's profile. Portrait, name and species, level with a
// Style Point bar to the next level, the five needs as bars with numbers and a
// tip for whichever need is lowest, plus Pet / Feed / Account buttons
// (wired in the Inspector). Updates live while open (CloudSave.Changed).
//
// Adapted from these references:
// - Unity UI manual: Image, Sliced type (rounded bars that keep their corners)
//   https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-Image.html
// - Unity Scripting API: RectTransform.sizeDelta (bar width = track width x value)
//   https://docs.unity3d.com/ScriptReference/RectTransform-sizeDelta.html
// - Microsoft C# docs: events (subscribe in OnEnable, unsubscribe in OnDisable)
//   https://learn.microsoft.com/en-us/dotnet/csharp/programming-guide/events/
// - Unity Scripting API: ColorUtility.TryParseHtmlString (fur colour from the save)
//   https://docs.unity3d.com/ScriptReference/ColorUtility.TryParseHtmlString.html
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuddyScreen : MonoBehaviour
{
    [Serializable]
    public class Look
    {
        public string species;
        public Sprite portrait;
        [TextArea]
        public string blurb;
    }

    [Serializable]
    public class StatRow
    {
        public Image fill;       // sized to the track's width x the stat
        public TMP_Text value;
    }

    [SerializeField]
    private GameObject sheet;

    [Header("Profile")]
    [SerializeField]
    private Image portraitBack;

    [SerializeField]
    private Image portrait;

    [SerializeField]
    private TMP_Text nameText;

    [SerializeField]
    private TMP_Text blurbText;

    [SerializeField]
    private Look[] looks;

    [Header("Level")]
    [SerializeField]
    private TMP_Text levelText;

    [SerializeField]
    private Image levelFill;

    [SerializeField]
    private TMP_Text levelNote;

    [SerializeField]
    private TMP_Text coinsText;

    [SerializeField]
    private TMP_Text pointsText;

    [Header("Needs (comfort, confidence, happiness, freshness, hunger)")]
    [SerializeField]
    private StatRow[] stats;

    [SerializeField]
    private TMP_Text tipText;

    [SerializeField]
    [TextArea]
    private string[] tips =
    {
        "Comfort is low. Dress {buddy} for the weather and the event.",
        "Confidence is low. Pick an outfit that really fits the event.",
        "Happiness is low. Give {buddy} a pet or a treat!",
        "Freshness is low. Try some different clothes, or dress for the heat.",
        "{buddy} is hungry! Buy a snack in the shop and feed them.",
    };

    [SerializeField]
    private string allGoodTip = "{buddy} is feeling great!";

    [SerializeField]
    private Color fallbackFur = new Color(0.72f, 0.66f, 1f);

    private void OnEnable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed += Refresh;
    }

    private void OnDisable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed -= Refresh;
    }

    public void Open()
    {
        sheet.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        sheet.SetActive(false);
    }

    // Pet button: same as petting on the Home card (that card is spawned at
    // runtime, so the Inspector can't link to it directly)
    public void Pet()
    {
        BuddyCare care = FindFirstObjectByType<BuddyCare>();
        if (care != null) care.Pet();
        else if (CloudSave.Instance != null)
        {
            AudioManager.PlaySound("pet");
            CloudSave.Instance.Pet();
        }
    }

    private void Refresh()
    {
        if (!sheet.activeSelf) return;
        CloudSave save = CloudSave.Instance;
        string name = save != null ? save.BuddyName : "Your buddy";
        BuddyStateData buddy = save != null ? save.Buddy : null;

        // Portrait and species (the buddy's name is its species)
        Look look = Array.Find(looks, l => name.IndexOf(l.species, StringComparison.OrdinalIgnoreCase) >= 0);
        if (look != null)
        {
            portrait.sprite = look.portrait;
            blurbText.text = look.blurb;
        }
        nameText.text = name;
        Color fur = fallbackFur;
        if (save != null && save.Profile != null && ColorUtility.TryParseHtmlString(save.Profile.furColorHex, out Color saved)) fur = saved;
        portraitBack.color = Color.Lerp(fur, Color.white, 0.55f);

        if (buddy == null) return;

        // Level and the Style Points to the next one
        int level = CloudSave.LevelFor(buddy.stylePoints);
        int[] steps = CloudSave.LevelSteps;
        levelText.text = "Lv " + level;
        if (level >= steps.Length)
        {
            SetBar(levelFill, 1f);
            levelNote.text = "Max level!";
        }
        else
        {
            int from = steps[level - 1];
            int to = steps[level];
            SetBar(levelFill, Mathf.InverseLerp(from, to, buddy.stylePoints));
            levelNote.text = (to - buddy.stylePoints) + " Style Points to Lv " + (level + 1);
        }
        coinsText.text = buddy.coins.ToString();
        pointsText.text = buddy.stylePoints.ToString();

        // Needs, and a tip for the lowest one
        float[] values = { buddy.comfort, buddy.confidence, buddy.happiness, buddy.freshness, buddy.hunger };
        int lowest = 0;
        for (int i = 0; i < stats.Length && i < values.Length; i++)
        {
            SetBar(stats[i].fill, values[i] / 100f);
            stats[i].value.text = Mathf.RoundToInt(values[i]).ToString();
            if (values[i] < values[lowest]) lowest = i;
        }
        string tip = values[lowest] < 60f ? tips[lowest] : allGoodTip;
        tipText.text = tip.Replace("{buddy}", name);
    }

    // Bar fill: as wide as the track times t (0-1); hidden when empty
    private void SetBar(Image fill, float t)
    {
        RectTransform rt = fill.rectTransform;
        RectTransform track = (RectTransform)rt.parent;
        t = Mathf.Clamp01(t);
        rt.sizeDelta = new Vector2(Mathf.Max(track.rect.height, track.rect.width * t), rt.sizeDelta.y);
        fill.enabled = t > 0.01f;
    }
}
