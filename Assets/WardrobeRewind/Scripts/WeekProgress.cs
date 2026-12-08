// Gen-AI code (Claude, Anthropic) - credited in README.
// Keeps track of the Style Week (Day 1-5): updates the HUD, shows the
// "Outfit complete" pop-up after Ready, moves to the next day, and opens
// the Week Complete screen after Friday. Buttons call these methods
// through their OnClick events in the Inspector. Each outfit gives coins,
// Style Points and comfort, saved through CloudSave; the HUD shows the totals
// and the saved day is restored after logging in.
using UnityEngine;
using UnityEngine.UI;
using TMPro;


public class WeekProgress : MonoBehaviour
{
    [SerializeField]
    private GameObject hud;

    [SerializeField]
    private TextMeshProUGUI dayText;

    [SerializeField]
    private Image[] dayDots;

    [SerializeField]
    private GameObject outfitCompletePopup;

    [SerializeField]
    private TextMeshProUGUI completeTitleText;

    [SerializeField]
    private TextMeshProUGUI completeMessageText;

    [SerializeField]
    private Image[] progressBars;

    [SerializeField]
    private TextMeshProUGUI nextButtonText;

    [SerializeField]
    private GameObject endScreen;

    [Header("Rewards (per outfit)")]
    [SerializeField]
    private int coinsPerOutfit = 10;

    [SerializeField]
    private int stylePointsPerOutfit = 30;

    [SerializeField]
    private int comfortPerOutfit = 20;

    [SerializeField]
    private TextMeshProUGUI hudCoinsText;

    [SerializeField]
    private TextMeshProUGUI hudStylePointsText;

    [SerializeField]
    private TextMeshProUGUI chipStylePointsText;

    [SerializeField]
    private TextMeshProUGUI chipCoinsText;

    [SerializeField]
    private TextMeshProUGUI chipComfortText;

    [SerializeField]
    private TextMeshProUGUI endStylePointsText;

    [SerializeField]
    private Image[] starImages;

    [SerializeField]
    private Color starOffColor = new Color(0.85f, 0.82f, 0.8f, 0.45f);

    [SerializeField]
    private Color doneColor = new Color(1f, 0.42f, 0.36f);

    [SerializeField]
    private Color currentColor = new Color(1f, 0.82f, 0.4f);

    [SerializeField]
    private Color todoColor = new Color(0.91f, 0.87f, 0.83f);

    private string[] dayNames = new string[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" };

    private string[] completeMessages = new string[]
    {
        "Comfy and casual, Mochi is ready for class.",
        "Light and sporty, perfect for the gym.",
        "Perfect for the rain, Mochi feels cosy and confident.",
        "Sharp and smart, Mochi nailed the interview look.",
        "Dressed up and breezy for dinner out!"
    };

    private int currentDay = 1;

    private void Start()
    {
        UpdateHud();
        if (CloudSave.Instance != null)
        {
            CloudSave.Instance.Changed += OnCloudChanged;
        }
    }

    private void OnDestroy()
    {
        if (CloudSave.Instance != null)
        {
            CloudSave.Instance.Changed -= OnCloudChanged;
        }
    }

    // Player data loaded from Firebase: continue on the saved day
    private void OnCloudChanged()
    {
        var save = CloudSave.Instance;
        if (save.Week != null && hud.activeSelf && !outfitCompletePopup.activeSelf)
        {
            currentDay = Mathf.Clamp(save.Week.day, 1, 5);
        }
        UpdateHud();
    }

    // Get Started button
    public void StartWeek()
    {
        currentDay = 1;
        hud.SetActive(true);
        outfitCompletePopup.SetActive(false);
        UpdateHud();
        Debug.Log("Style Week started: Day " + currentDay);
    }

    // Ready! button on the buddy
    public void CompleteDay()
    {
        if (outfitCompletePopup.activeSelf)
        {
            return;
        }

        completeTitleText.text = "Outfit " + currentDay + "/5 complete!";
        completeMessageText.text = completeMessages[currentDay - 1];

        // Today's random event (from Firebase) sets the message and rewards
        var save = CloudSave.Instance;
        OccasionData occasion = save != null ? save.TodayOccasion : null;
        int coins = occasion != null ? occasion.coins : coinsPerOutfit;
        int stylePoints = occasion != null ? occasion.stylePoints : stylePointsPerOutfit;

        // Stars: does the outfit match the event's tags?
        int stars = 3;
        if (occasion != null && save != null)
        {
            var missing = new System.Collections.Generic.List<string>();
            stars = save.ScoreOutfit(occasion, missing);
            string buddy = save.Profile != null && !string.IsNullOrEmpty(save.Profile.buddyName) ? save.Profile.buddyName : "Your buddy";

            if (stars == 3)
            {
                coins += coins / 2;   // perfect match bonus
                completeMessageText.text = "Perfect fit! " + buddy + " is all set for " + occasion.title + ".";
            }
            else if (stars == 2)
            {
                completeMessageText.text = "Nice! " + occasion.title + " also wanted something " + string.Join(" + ", missing) + ".";
            }
            else
            {
                coins /= 2;
                stylePoints /= 2;
                completeMessageText.text = "Hmm, " + occasion.title + " needed something " + string.Join(" + ", missing) + ".";
            }
            save.SaveDayStars(stars);
        }

        for (int i = 0; i < starImages.Length; i++)
        {
            starImages[i].color = i < stars ? Color.white : starOffColor;
        }

        // The event changes the buddy's stats (shown on the third chip)
        string effect = save != null ? save.ApplyEventEffects(occasion, stars) : null;

        // Rewards: shown on the pop-up and saved to Firebase
        if (chipStylePointsText != null) chipStylePointsText.text = "+" + stylePoints + " SP";
        if (chipCoinsText != null) chipCoinsText.text = "+" + coins + " coins";
        if (chipComfortText != null) chipComfortText.text = effect ?? "+" + comfortPerOutfit + " Comfort";
        if (save != null)
        {
            save.RecordOutfit();
            save.AddRewards(coins, stylePoints, occasion != null ? 0 : comfortPerOutfit, occasion != null ? occasion.cardId : dayNames[currentDay - 1]);
        }

        for (int i = 0; i < progressBars.Length; i++)
        {
            if (i < currentDay)
            {
                progressBars[i].color = doneColor;
            }
            else
            {
                progressBars[i].color = todoColor;
            }
        }

        if (currentDay < 5)
        {
            nextButtonText.text = "Next: " + dayNames[currentDay];
        }
        else
        {
            nextButtonText.text = "See my week!";
        }

        outfitCompletePopup.SetActive(true);
        Debug.Log("Day " + currentDay + " complete");
    }

    // Next button on the pop-up
    public void NextDay()
    {
        outfitCompletePopup.SetActive(false);

        if (currentDay >= 5)
        {
            if (CloudSave.Instance != null)
            {
                if (endStylePointsText != null && CloudSave.Instance.Week != null)
                {
                    endStylePointsText.text = "+" + CloudSave.Instance.Week.stylePoints;
                }
                CloudSave.Instance.CompleteWeek();
            }
            hud.SetActive(false);
            endScreen.SetActive(true);
            Debug.Log("Style Week complete");
        }
        else
        {
            currentDay++;
            if (CloudSave.Instance != null)
            {
                CloudSave.Instance.SetDay(currentDay);
            }
            UpdateHud();
            Debug.Log("Now on Day " + currentDay);
        }
    }

    // Back to Start button
    public void ResetWeek()
    {
        currentDay = 1;
        hud.SetActive(false);
        outfitCompletePopup.SetActive(false);
        UpdateHud();
    }

    private void UpdateHud()
    {
        dayText.text = "Day " + currentDay + "/5";

        var save = CloudSave.Instance;
        int coins = save != null && save.Buddy != null ? save.Buddy.coins : 0;
        int sp = save != null && save.Buddy != null ? save.Buddy.stylePoints : 0;
        if (hudCoinsText != null) hudCoinsText.text = coins.ToString();
        if (hudStylePointsText != null) hudStylePointsText.text = sp.ToString();

        for (int i = 0; i < dayDots.Length; i++)
        {
            if (i < currentDay - 1)
            {
                dayDots[i].color = doneColor;
            }
            else if (i == currentDay - 1)
            {
                dayDots[i].color = currentColor;
            }
            else
            {
                dayDots[i].color = todoColor;
            }
        }
    }
}
