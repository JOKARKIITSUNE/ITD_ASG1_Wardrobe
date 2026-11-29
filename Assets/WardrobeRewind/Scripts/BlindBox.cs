// Blind box: when the box opens, picks 1 of the 3 buddies at random
// (1/3 chance each), shows only that buddy and remembers the pick so
// through an Animation Event.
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

    // For testing: forget the saved buddy so the box can be opened again
    [SerializeField]
    private bool forgetSavedBuddy = false;

    private string saveKey = "ChosenBuddy";

    private void Start()
    {
        if (forgetSavedBuddy)
        {
            PlayerPrefs.DeleteKey(saveKey);
        }

        // Already opened before: skip the box and show the same buddy
        if (PlayerPrefs.HasKey(saveKey))
        {
            ShowBuddy(PlayerPrefs.GetInt(saveKey));
            boxAnimator.Play("Opened");
        }
    }

    // Called by the Animation Event at the start of the Open animation
    public void RevealBuddy()
    {
        int pick = Random.Range(0, buddies.Length);

        if (forceBuddy >= 0 && forceBuddy < buddies.Length)
        {
            pick = forceBuddy;
        }

        // No reroll: once picked, always the same buddy
        if (PlayerPrefs.HasKey(saveKey))
        {
            pick = PlayerPrefs.GetInt(saveKey);
        }

        PlayerPrefs.SetInt(saveKey, pick);
        PlayerPrefs.Save();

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
