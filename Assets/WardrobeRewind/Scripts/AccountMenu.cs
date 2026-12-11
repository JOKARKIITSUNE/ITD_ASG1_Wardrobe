// Gen-AI-assisted code (Claude, Anthropic): the Buddy tab's account sheet.
// Open() shows who is logged in; LogOut() signs them out and resets the buddy.
// The Log Out button's On Click (set in the Inspector) then hides the HUD
// and shows the Start screen.
using TMPro;
using UnityEngine;


public class AccountMenu : MonoBehaviour
{
    [SerializeField]
    private GameObject sheet;

    [SerializeField]
    private TMP_Text subtitle;

    [SerializeField]
    private TMP_Text note;

    [SerializeField]
    [TextArea]
    private string guestNote = "Guest progress is only on this account. If you log out, you can't get it back.";

    [SerializeField]
    [TextArea]
    private string accountNote = "Your progress is saved. Log in again any time to carry on.";

    public void Open()
    {
        CloudSave save = CloudSave.Instance;
        bool guest = FirebaseManager.Instance != null && FirebaseManager.Instance.IsGuest;
        string player = save != null && save.Profile != null && !string.IsNullOrEmpty(save.Profile.playerName) ? save.Profile.playerName : "Player";
        string buddy = save != null ? save.BuddyName : "Your buddy";

        if (subtitle != null) subtitle.text = (guest ? "Playing as a guest" : "Logged in as " + player) + " with " + buddy;
        if (note != null) note.text = guest ? guestNote : accountNote;
        sheet.SetActive(true);
    }

    public void Close()
    {
        sheet.SetActive(false);
    }

    public void LogOut()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.LogOut();
        else if (FirebaseManager.Instance != null && FirebaseManager.Instance.IsSignedIn) FirebaseManager.Instance.SignOut();
        sheet.SetActive(false);
    }
}
