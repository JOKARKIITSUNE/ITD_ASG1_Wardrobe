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
        AudioManager.PlaySound("pet");   // happy squeak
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

    // Day story: the buddy plays an animation (Hop / Wave) and says a line
    public void React(string trigger, string line)
    {
        foreach (Animator model in models)
        {
            if (model != null && model.isActiveAndEnabled && !string.IsNullOrEmpty(trigger)) model.SetTrigger(trigger);
        }
        if (speechText != null && !string.IsNullOrEmpty(line)) speechText.text = line;
    }

    // The visible buddy's body (parent of its Model), for code-driven wiggles
    public Transform ActiveBody()
    {
        foreach (Animator model in models)
        {
            if (model != null && model.isActiveAndEnabled) return model.transform.parent;
        }
        return null;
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
