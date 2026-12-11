// After Ready, the buddy's day plays out as three short story cards
// (Morning -> Midday twist -> Evening) before the recap pop-up.
// The midday twist checks one tag on the outfit (e.g. "Scorching sun!" wants
// something Light). Wearing it raises one of the buddy's needs, not wearing it
// lowers it. Tap the screen to finish the text or go to the next card.
// The lines come from the event in /occasions (morning, twists, evening).
//
// Adapted from these references:
// - TextMesh Pro example script "TextConsoleSimulator" (reveal text by raising maxVisibleCharacters)
// - Game Dev Beginner, "How to create a typewriter text effect in Unity"
//   https://gamedevbeginner.com/how-to-create-a-typewriter-text-effect-in-unity/
// - Unity Manual: Coroutines (yield return null, WaitForSeconds, StopCoroutine)
//   https://docs.unity3d.com/Manual/Coroutines.html
// - Unity Scripting API: Animator.SetTrigger, Random.Range, Mathf.Sin
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DayStory : MonoBehaviour
{
    [Serializable]
    public class Phase
    {
        public string label;
        public Sprite icon;
        public Color colour = Color.white;
    }

    [Header("Story card")]
    [SerializeField]
    private GameObject overlay;

    [SerializeField]
    private Image band;

    [SerializeField]
    private Image icon;

    [SerializeField]
    private TMP_Text phaseText;

    [SerializeField]
    private TMP_Text titleText;

    [SerializeField]
    private TMP_Text bodyText;

    [SerializeField]
    private GameObject hint;

    [SerializeField]
    private Image[] dots;

    // The drawn place at the top of the card (sky, buddy sprite, effects)
    [SerializeField]
    private DayScene scene;

    [Header("Stat chip (midday)")]
    [SerializeField]
    private RectTransform chip;

    [SerializeField]
    private Image chipBackground;

    [SerializeField]
    private TMP_Text chipText;

    [Header("Look")]
    [SerializeField]
    private Phase[] phases = new Phase[3];

    [SerializeField]
    private Color goodChip = new Color(0.863f, 0.937f, 0.898f);

    [SerializeField]
    private Color badChip = new Color(1f, 0.882f, 0.855f);

    [SerializeField]
    private Color dotOn = new Color(1f, 0.42f, 0.36f);

    [SerializeField]
    private Color dotOff = new Color(0.91f, 0.875f, 0.827f);

    [SerializeField]
    private float lettersPerSecond = 45f;

    [Header("Buddy in AR (lines said in the speech bubble)")]
    [SerializeField]
    private string leaveLine = "Bye! See you later!";

    [SerializeField]
    private string goodLine = "Yay! Good pick!";

    [SerializeField]
    private string badLine = "Oh no...";

    [SerializeField]
    private string homeLine = "I'm home!";

    [SerializeField]
    private string defaultEvening = "{buddy} heads home after a long day.";

    private readonly string[] lines = new string[3];
    private string chipLine;
    private bool twistPassed;
    private string twistEffect;
    private int page;
    private bool typing;
    private Coroutine typeRoutine;
    private Action onDone;
    private BuddyCare buddyCare;   // on the Home card, which is spawned at runtime

    public bool IsPlaying => overlay != null && overlay.activeSelf;

    // Called by WeekProgress on Ready. Picks today's twist, changes the stat,
    // then shows the cards. onDone runs after the last card (shows the recap).
    public bool Begin(OccasionData occasion, Action done)
    {
        if (overlay == null || occasion == null) return false;

        CloudSave save = CloudSave.Instance;
        string buddy = save != null ? save.BuddyName : "Your buddy";

        StoryTwist twist = PickTwist(occasion);
        WardrobeItemData item = save != null ? save.WornItemWithTag(twist.tag) : null;
        twistPassed = item != null;
        twistEffect = twist.fx;
        string result = twistPassed ? twist.good : twist.bad;
        int amount = twistPassed ? twist.amount : -twist.amount;
        chipLine = save != null ? save.ChangeStat(twist.stat, amount) : null;

        string morning = string.IsNullOrEmpty(occasion.morning) ? occasion.story : occasion.morning;
        string evening = string.IsNullOrEmpty(occasion.evening) ? defaultEvening : occasion.evening;
        lines[0] = Fill(morning, buddy, item);
        lines[1] = Fill(twist.text + "\n" + result, buddy, item);
        lines[2] = Fill(evening, buddy, item);
        if (save != null) save.SaveDayHighlight(Fill(twist.text + " " + result, buddy, item));

        titleText.text = occasion.title;
        buddyCare = FindFirstObjectByType<BuddyCare>();
        if (scene != null) scene.Show(occasion.scene, Species(save));
        onDone = done;
        page = 0;
        overlay.SetActive(true);
        ShowPage();
        return true;
    }

    // Full-screen tap: finish typing first, then go to the next card
    public void Tap()
    {
        if (!IsPlaying) return;
        if (typing)
        {
            FinishTyping();
            return;
        }
        page++;
        if (page >= lines.Length)
        {
            Finish();
            return;
        }
        AudioManager.PlaySound("swish");
        ShowPage();
    }

    // Skip button: straight to the recap (the stat change already happened)
    public void Skip()
    {
        if (!IsPlaying) return;
        Finish();
    }

    private void ShowPage()
    {
        Phase phase = page < phases.Length ? phases[page] : null;
        if (phase != null)
        {
            if (band != null) band.color = phase.colour;
            if (icon != null && phase.icon != null) icon.sprite = phase.icon;
            if (phaseText != null) phaseText.text = phase.label;
        }
        for (int i = 0; i < dots.Length; i++)
        {
            dots[i].color = i <= page ? dotOn : dotOff;
        }
        if (chip != null) chip.gameObject.SetActive(false);
        if (hint != null) hint.SetActive(false);

        // The buddy in AR acts out the card
        if (scene != null)
        {
            scene.SetPhase(page);
            if (page == 1) scene.SetEffect(twistEffect);
        }

        if (page == 0) React("Wave", leaveLine);
        else if (page == 2) React("Hop", homeLine);

        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typeRoutine = StartCoroutine(TypeLine(lines[page]));
    }

    // Typewriter: show one more letter at a time (maxVisibleCharacters)
    private IEnumerator TypeLine(string line)
    {
        typing = true;
        bodyText.text = line;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();
        int total = bodyText.textInfo.characterCount;
        float shown = 0f;
        while (shown < total)
        {
            shown += lettersPerSecond * Time.deltaTime;
            bodyText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
            yield return null;
        }
        FinishTyping();
    }

    private void FinishTyping()
    {
        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typeRoutine = null;
        typing = false;
        bodyText.maxVisibleCharacters = 99999;
        if (hint != null) hint.SetActive(true);
        if (page == 1) ShowChip();
    }

    // Midday: the stat change pops in, green if the outfit helped, red if not
    private void ShowChip()
    {
        if (scene != null) scene.React(twistPassed);
        if (twistPassed)
        {
            AudioManager.PlaySound("buddyHappy");
            React("Hop", goodLine);
        }
        else
        {
            AudioManager.PlaySound("nope");
            StartCoroutine(Wobble());
            React(null, badLine);
        }
        if (chip == null || string.IsNullOrEmpty(chipLine)) return;
        chipText.text = chipLine;
        if (chipBackground != null) chipBackground.color = twistPassed ? goodChip : badChip;
        chip.gameObject.SetActive(true);
        StartCoroutine(Pop(chip));
    }

    private void Finish()
    {
        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typeRoutine = null;
        typing = false;
        overlay.SetActive(false);
        Action done = onDone;
        onDone = null;
        done?.Invoke();
    }

    // A random twist from the event; events without twists get one built from their first tag
    private static StoryTwist PickTwist(OccasionData occasion)
    {
        if (occasion.twists != null && occasion.twists.Length > 0)
        {
            return occasion.twists[UnityEngine.Random.Range(0, occasion.twists.Length)];
        }
        string tag = occasion.requirements != null && occasion.requirements.Length > 0 ? occasion.requirements[0] : "Casual";
        return new StoryTwist
        {
            text = occasion.title + " time!",
            tag = tag,
            good = "The {item} was just right.",
            bad = "{buddy} wasn't dressed for it...",
            stat = "comfort",
            amount = 10
        };
    }

    private static string Fill(string line, string buddy, WardrobeItemData item)
    {
        if (string.IsNullOrEmpty(line)) return "";
        string itemName = item != null && !string.IsNullOrEmpty(item.name) ? item.name : "outfit";
        return line.Replace("{buddy}", buddy).Replace("{item}", itemName);
    }

    // Which buddy the player has (Mochi / Boba / Matcha): the visible model's name, else the save
    private string Species(CloudSave save)
    {
        Transform body = buddyCare != null ? buddyCare.ActiveBody() : null;
        for (Transform t = body; t != null; t = t.parent)
        {
            if (t.name.Contains("Mochi") || t.name.Contains("Boba") || t.name.Contains("Matcha")) return t.name;
        }
        return save != null ? save.BuddyName : "";
    }

    private void React(string trigger, string line)
    {
        if (buddyCare == null) return;
        buddyCare.React(trigger, line);
    }

    // Little "pop" when the chip appears
    private IEnumerator Pop(RectTransform target)
    {
        float t = 0f;
        while (t < 0.25f)
        {
            t += Time.deltaTime;
            float k = t / 0.25f;
            target.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        target.localScale = Vector3.one;
    }

    // Sad side-to-side wobble on the buddy (on the parent so the Animator doesn't undo it)
    private IEnumerator Wobble()
    {
        Transform body = buddyCare != null ? buddyCare.ActiveBody() : null;
        if (body == null) yield break;
        Quaternion start = body.localRotation;
        float t = 0f;
        while (t < 0.6f)
        {
            t += Time.deltaTime;
            float angle = Mathf.Sin(t * 30f) * 12f * (1f - t / 0.6f);
            body.localRotation = start * Quaternion.Euler(0f, 0f, angle);
            yield return null;
        }
        body.localRotation = start;
    }
}
