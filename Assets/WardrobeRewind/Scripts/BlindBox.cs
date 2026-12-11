// Blind box: when the box opens, picks 1 of the 3 buddies at random
// (1/3 chance each), shows only that buddy and remembers the pick so
// through an Animation Event.
// Gen-AI code (Claude, Anthropic): the pick is saved on the player's account
// (CloudSave) instead of the phone, so every account gets its own buddy.
// When a player logs in, the box shows their buddy, or closes again
// if this account hasn't opened it yet.
using UnityEngine;
using TMPro;


public class BlindBox : MonoBehaviour
{
    [SerializeField]
    private Animator boxAnimator;

    [SerializeField]
    private GameObject[] buddies;

    [SerializeField]
    private string[] buddyNames = new string[] { "Mochi", "Boba", "Matcha" };

    [SerializeField]
    private TextMeshProUGUI speechText;

    // For the demo video: 0 = Mochi, 1 = Boba, 2 = Matcha, -1 = random
    [SerializeField]
    private int forceBuddy = -1;

    // Hint shown while the box is still closed (taken from the speech bubble)
    private string closedHint;

    private void Awake()
    {
        closedHint = speechText.text;
        if (CloudSave.Instance != null) CloudSave.Instance.PlayerLoaded += ShowSavedBuddy;
    }

    private void OnDestroy()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.PlayerLoaded -= ShowSavedBuddy;
    }

    private void OnEnable()
    {
        ShowSavedBuddy();
    }

    // Shows this player's buddy, or closes the box if they haven't opened it yet
    private void ShowSavedBuddy()
    {
        int saved = SavedPick();
        if (saved >= 0)
        {
            ShowBuddy(saved);
            if (boxAnimator.isActiveAndEnabled) boxAnimator.Play("Opened");
            return;
        }

        foreach (GameObject buddy in buddies)
        {
            buddy.SetActive(false);
        }
        speechText.text = closedHint;
        if (boxAnimator.isActiveAndEnabled)
        {
            boxAnimator.ResetTrigger("Tap");
            boxAnimator.Play("Closed", 0, 0f);
        }
    }

    // The buddy saved on this account, or -1 if the box hasn't been opened
    private int SavedPick()
    {
        CloudSave save = CloudSave.Instance;
        if (save == null || !save.HasBuddy) return -1;
        return System.Array.IndexOf(buddyNames, save.BuddyName);
    }

    // Called by the Animation Event at the start of the Open animation
    public void RevealBuddy()
    {
        // lid creaks open, magic sparkle, then a happy jingle
        AudioManager.PlaySound("boxOpen");
        AudioManager.PlaySound("reveal", 0.25f);
        AudioManager.PlaySound("revealJingle", 0.9f);
        AudioManager.PlaySound("buddyHappy", 1.4f);

        int pick = Random.Range(0, buddies.Length);

        if (forceBuddy >= 0 && forceBuddy < buddies.Length)
        {
            pick = forceBuddy;
        }

        // No reroll: once picked, always the same buddy
        int saved = SavedPick();
        if (saved >= 0)
        {
            pick = saved;
        }

        // Save the buddy's name to the player's account so every screen uses it
        if (CloudSave.Instance != null) CloudSave.Instance.SaveChosenBuddy(buddyNames[pick]);

        ShowBuddy(pick);
        Debug.Log("Blind box revealed: " + buddyNames[pick]);
    }

    private void ShowBuddy(int index)
    {
        for (int i = 0; i < buddies.Length; i++)
        {
            buddies[i].SetActive(i == index);
        }

        speechText.text = "Hi! I'm " + buddyNames[index] + "!";
    }
}
