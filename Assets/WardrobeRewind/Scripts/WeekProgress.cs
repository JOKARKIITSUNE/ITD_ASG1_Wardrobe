// Gen-AI code (Claude, Anthropic) - credited in README.
// Keeps track of the Style Week (Day 1-5): updates the HUD, shows the
// "Outfit complete" pop-up after Ready, moves to the next day, and opens
// the Week Complete screen after Friday. Buttons call these methods
// through their OnClick events in the Inspector.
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
            hud.SetActive(false);
            endScreen.SetActive(true);
            Debug.Log("Style Week complete");
        }
        else
        {
            currentDay++;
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
