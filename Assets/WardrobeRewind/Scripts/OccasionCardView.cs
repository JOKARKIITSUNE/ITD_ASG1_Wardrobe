// Gen-AI-assisted code (Claude, Anthropic): the occasion card in AR. Before rolling it
// shows "???" and a ROLL button; pressing it spins through the event names
// like a slot machine, lands on a random event from Firebase (rare events
// flash gold) and pops the card. Rerolls cost coins (see CloudSave.Roll).
// Updates live when the event changes or is edited in /occasions.
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


public class OccasionCardView : MonoBehaviour
{
    [SerializeField]
    private TMP_Text dayLabel;

    [SerializeField]
    private TMP_Text titleText;

    [SerializeField]
    private TMP_Text storyText;

    // One label per tag chip (the chip object is hidden when unused)
    [SerializeField]
    private TMP_Text[] tagLabels;

    [SerializeField]
    private RectTransform rollButton;

    [SerializeField]
    private TMP_Text rollLabel;

    // 8-bit coin shown after the reroll price
    [SerializeField]
    private GameObject rollCoinIcon;

    [SerializeField]
    private Color rareColor = new Color(0.9f, 0.62f, 0.05f);

    [SerializeField]
    private float spinTime = 1.6f;

    private Color normalDayColor;
    private Vector3 baseScale;
    private bool spinning;

    private void Awake()
    {
        normalDayColor = dayLabel.color;
        baseScale = transform.localScale;
    }

    private void OnEnable()
    {
        spinning = false;
        transform.localScale = baseScale;
        if (CloudSave.Instance != null)
        {
            CloudSave.Instance.Changed += Refresh;
        }
        Refresh();
    }

    private void OnDisable()
    {
        if (CloudSave.Instance != null)
        {
            CloudSave.Instance.Changed -= Refresh;
        }
    }

    // ROLL / REROLL button
    public void Roll()
    {
        var save = CloudSave.Instance;
        if (save == null || spinning) return;

        spinning = true;
        string problem = save.Roll();
        if (problem != null)
        {
            spinning = false;
            AudioManager.PlaySound("nope");
            storyText.text = problem;
            return;
        }
        StartCoroutine(Spin());
    }

    private IEnumerator Spin()
    {
        var pool = CloudSave.Instance.Pool;
        dayLabel.color = normalDayColor;
        dayLabel.text = "ROLLING...";
        storyText.text = "";
        ShowTags(null);

        // Flick through names, slowing down towards the end
        float t = 0f;
        float step = 0.05f;
        while (t < spinTime)
        {
            titleText.text = pool[Random.Range(0, pool.Count)].title;
            AudioManager.PlaySound("rollTick");   // slot-machine ticks
            yield return new WaitForSeconds(step);
            t += step;
            step *= 1.12f;
        }

        spinning = false;
        Refresh();
        // ding when it lands, extra shimmer for a rare event
        bool rareRoll = CloudSave.Instance.TodayOccasion != null && CloudSave.Instance.TodayOccasion.rarity == "rare";
        AudioManager.PlaySound(rareRoll ? "rollRare" : "rollLand");
        yield return Pop(CloudSave.Instance.TodayOccasion != null && CloudSave.Instance.TodayOccasion.rarity == "rare");
    }

    // Quick scale punch (bigger for rare events)
    private IEnumerator Pop(bool rare)
    {
        float peak = rare ? 1.18f : 1.08f;
        float time = 0f;
        while (time < 0.35f)
        {
            time += Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(time / 0.35f) * Mathf.PI);
            transform.localScale = baseScale * Mathf.Lerp(1f, peak, k);
            yield return null;
        }
        transform.localScale = baseScale;
    }

    private void Refresh()
    {
        if (spinning) return;
        var save = CloudSave.Instance;
        if (save == null) return;

        int day = save.Week != null ? save.Week.day : 1;
        OccasionData occasion = save.TodayOccasion;

        if (occasion == null)
        {
            // Not rolled yet today
            string buddy = save.Profile != null && !string.IsNullOrEmpty(save.Profile.buddyName) ? save.Profile.buddyName : "your buddy";
            dayLabel.color = normalDayColor;
            dayLabel.text = "DAY " + day + "  ·  TODAY'S EVENT";
            titleText.text = "???";
            storyText.text = "Tap ROLL to see what " + buddy + " gets up to today!";
            ShowTags(null);
            SetRollButton(true, "ROLL");
            return;
        }

        bool rare = occasion.rarity == "rare";
        dayLabel.color = rare ? rareColor : normalDayColor;
        dayLabel.text = "DAY " + day + "  ·  " + (rare ? "RARE  ·  " : "") + "+" + occasion.coins + " COINS";
        titleText.text = occasion.title;
        storyText.text = occasion.story;
        ShowTags(occasion.requirements);
        SetRollButton(false, "REROLL " + CloudSave.RerollCost);
    }

    private void ShowTags(string[] tags)
    {
        for (int i = 0; i < tagLabels.Length; i++)
        {
            bool used = tags != null && i < tags.Length;
            tagLabels[i].transform.parent.gameObject.SetActive(used);
            if (used) tagLabels[i].text = "+  " + tags[i];
        }
    }

    // Big button across the row before rolling, small pill on the right after
    private void SetRollButton(bool big, string label)
    {
        if (rollButton == null) return;
        rollButton.anchoredPosition = big ? new Vector2(48, -360) : new Vector2(520, -360);
        rollButton.sizeDelta = big ? new Vector2(624, 84) : new Vector2(152, 84);
        rollLabel.text = label;
        rollLabel.fontSize = big ? 40 : 20;

        // Small reroll pill: price text on the left, coin icon on the right
        if (rollCoinIcon != null) rollCoinIcon.SetActive(!big);
        rollLabel.rectTransform.offsetMin = Vector2.zero;
        rollLabel.rectTransform.offsetMin = new Vector2(big ? 0f : 8f, 0f);
        rollLabel.rectTransform.offsetMax = new Vector2(big ? 0f : -40f, 0f);
    }
}
