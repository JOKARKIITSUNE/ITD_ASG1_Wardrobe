// The Week tab: a scrapbook of this Style Week. One row per day (Mon-Fri) with
// the event, the stars it got and what happened in that day's story.
// Finished days are filled in, today is outlined in coral, later days wait.
// Open() / Close() are wired to buttons in the Inspector.
//
// Adapted from these references:
// - Unity UI manual: Image (colour tint)
//   https://docs.unity3d.com/Packages/com.unity.ugui@1.0/manual/script-Image.html
// - TextMeshPro manual
//   https://docs.unity3d.com/Packages/com.unity.textmeshpro@3.0/manual/index.html
// - Unity Scripting API: GameObject.SetActive (show / hide the sheet and rows)
//   https://docs.unity3d.com/ScriptReference/GameObject.SetActive.html
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeekScreen : MonoBehaviour
{
    [Serializable]
    public class DayRow
    {
        public Image card;
        public Image outline;
        public Image badge;
        public TMP_Text badgeText;
        public TMP_Text title;
        public TMP_Text note;
        public Image[] stars;
    }

    [SerializeField]
    private GameObject sheet;

    [SerializeField]
    private TMP_Text subtitle;

    [SerializeField]
    private DayRow[] rows;

    [Header("Totals")]
    [SerializeField]
    private TMP_Text starsTotal;

    [SerializeField]
    private TMP_Text pointsTotal;

    [SerializeField]
    private TMP_Text reWornTotal;

    [Header("Look")]
    [SerializeField]
    private string[] dayNames = { "MON", "TUE", "WED", "THU", "FRI" };

    [SerializeField]
    private Color doneBadge = new Color(1f, 0.82f, 0.4f);

    [SerializeField]
    private Color todayBadge = new Color(1f, 0.42f, 0.36f);

    [SerializeField]
    private Color laterBadge = new Color(0.91f, 0.87f, 0.83f);

    [SerializeField]
    private Color starOff = new Color(0.85f, 0.82f, 0.8f, 0.45f);

    [SerializeField]
    private Color darkText = new Color(0.17f, 0.14f, 0.25f);

    [SerializeField]
    private Color softText = new Color(0.64f, 0.61f, 0.69f);

    public void Open()
    {
        Refresh();
        sheet.SetActive(true);
    }

    public void Close()
    {
        sheet.SetActive(false);
    }

    private void Refresh()
    {
        CloudSave save = CloudSave.Instance;
        StyleWeekData week = save != null ? save.Week : null;
        string buddy = save != null ? save.BuddyName : "Your buddy";
        int done = week != null ? week.dayStars.Count : 0;
        int today = week != null && !week.completed ? done : -1;

        for (int i = 0; i < rows.Length; i++)
        {
            DayRow row = rows[i];
            row.badgeText.text = i < dayNames.Length ? dayNames[i] : "DAY " + (i + 1);

            if (i < done)
            {
                // Finished day: event, stars and the story's highlight
                OccasionData occasion = save.FindOccasion(Item(week.dayEvents, i));
                string highlight = Item(week.dayHighlights, i);
                row.title.text = occasion != null ? occasion.title : "Day " + (i + 1);
                row.note.text = !string.IsNullOrEmpty(highlight) ? highlight : buddy + " got dressed and headed out.";
                SetLook(row, doneBadge, false, darkText);
                ShowStars(row, week.dayStars[i]);
            }
            else if (i == today)
            {
                OccasionData occasion = save != null ? save.TodayOccasion : null;
                row.title.text = occasion != null ? occasion.title : "Today";
                row.note.text = occasion != null ? "Dress " + buddy + " up, then tap Ready!" : "Roll today's event on the Home card.";
                SetLook(row, todayBadge, true, darkText);
                ShowStars(row, -1);
            }
            else
            {
                row.title.text = "Coming up";
                row.note.text = "A surprise event";
                SetLook(row, laterBadge, false, softText);
                ShowStars(row, -1);
            }
        }

        // Totals for the week so far
        int stars = 0;
        if (week != null) foreach (int s in week.dayStars) stars += s;
        if (subtitle != null) subtitle.text = week == null ? "Start a week to fill this in" : (week.completed ? "Week complete!" : "Day " + Mathf.Min(done + 1, 5) + " of 5") + "  ·  " + buddy + "'s week so far";
        if (starsTotal != null) starsTotal.text = stars + "/" + rows.Length * 3;
        if (pointsTotal != null) pointsTotal.text = week != null ? week.stylePoints.ToString() : "0";
        if (reWornTotal != null) reWornTotal.text = week != null ? week.wornItemIds.Count.ToString() : "0";
    }

    private void SetLook(DayRow row, Color badge, bool outlined, Color titleColour)
    {
        row.badge.color = badge;
        row.badgeText.color = badge == laterBadge ? softText : Color.white;
        if (row.outline != null) row.outline.gameObject.SetActive(outlined);
        row.title.color = titleColour;
    }

    // count < 0 hides the stars (day not played yet)
    private void ShowStars(DayRow row, int count)
    {
        for (int i = 0; i < row.stars.Length; i++)
        {
            row.stars[i].gameObject.SetActive(count >= 0);
            row.stars[i].color = i < count ? Color.white : starOff;
        }
    }

    private static string Item(System.Collections.Generic.List<string> list, int i)
    {
        return list != null && i < list.Count ? list[i] : "";
    }
}
