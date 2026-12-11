// Gen-AI-assisted code (Claude, Anthropic): sits on the Home card so its buttons can
// reach the player's save (prefabs can't link to scene objects directly).
// Pet gives the buddy a little happiness (and a coin). Feed opens the snack
// sheet (BuddyShop); when a snack is eaten the buddy hops and says thanks.
using TMPro;
using UnityEngine;


public class BuddyCare : MonoBehaviour
{
    [SerializeField]
    private TextMeshProUGUI speechText;

    // Mochi, Boba and Matcha's Animators (only the revealed one is visible)
    [SerializeField]
    private Animator[] models;

    [SerializeField]
    private string eatTrigger = "Hop";

    [SerializeField]
    private string hungryLine = "I'm hungry... snack time?";

    private void OnEnable()
    {
        BuddyShop.Fed += OnFed;
    }

    private void OnDisable()
    {
        BuddyShop.Fed -= OnFed;
    }

    // Pet button
    public void Pet()
    {
        if (CloudSave.Instance != null)
        {
            CloudSave.Instance.Pet();
        }
    }

    // Feed button: opens "Mochi's Snacks"
    public void Feed()
    {
        if (BuddyShop.Instance != null)
        {
            BuddyShop.Instance.OpenFeed();
        }
        if (speechText != null)
        {
            speechText.text = hungryLine;
        }
    }

    // A snack was eaten: hop and say the snack's line
    private void OnFed(string line)
    {
        foreach (Animator model in models)
        {
            if (model != null && model.isActiveAndEnabled)
            {
                model.SetTrigger(eatTrigger);
            }
        }
        if (speechText != null)
        {
            speechText.text = line;
        }
    }
}
