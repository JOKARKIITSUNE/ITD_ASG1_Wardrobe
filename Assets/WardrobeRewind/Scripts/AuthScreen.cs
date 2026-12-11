// Gen-AI-assisted code (Claude, Anthropic): connects the Log In and Sign Up screens to
// FirebaseManager. Put one on each screen, drag in its input fields and status
// text, and wire its buttons to LogIn / SignUp / PlayAsGuest / ForgotPassword.
// "On Success" (set in the Inspector) only runs when Firebase says it worked.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;


public class AuthScreen : MonoBehaviour
{
    [SerializeField]
    private TMP_InputField nameInput;          // Sign Up only, can stay empty

    [SerializeField]
    private TMP_InputField emailInput;

    [SerializeField]
    private TMP_InputField passwordInput;

    [SerializeField]
    private TMP_Text statusText;

    // Buttons to lock while Firebase is working (stops double taps)
    [SerializeField]
    private Button[] buttons;

    [SerializeField]
    private Color errorColor = new Color(0.898f, 0.282f, 0.302f);

    [SerializeField]
    private Color infoColor = new Color(0.478f, 0.447f, 0.565f);

    // e.g. hide this screen + GameManager.StartWeek
    [SerializeField]
    private UnityEvent onSuccess;

    public UnityEvent OnSuccess => onSuccess;

    private void OnEnable()
    {
        ShowStatus("", false);
        SetBusy(false);
    }

    public async void LogIn()
    {
        if (!Ready()) return;
        SetBusy(true);
        ShowStatus("Logging in...", false);
        try
        {
            await FirebaseManager.Instance.SignInWithEmailAsync(Read(emailInput), Password());
            Done();
        }
        catch (Exception e) { Fail(e); }
    }

    public async void SignUp()
    {
        if (!Ready()) return;
        SetBusy(true);
        ShowStatus("Creating your account...", false);
        try
        {
            await FirebaseManager.Instance.RegisterOrUpgradeGuestAsync(Read(emailInput), Password());
            await SaveName();
            Done();
        }
        catch (Exception e) { Fail(e); }
    }

    public async void PlayAsGuest()
    {
        if (!Ready()) return;
        SetBusy(true);
        ShowStatus("Starting as a guest...", false);
        try
        {
            await FirebaseManager.Instance.ContinueAsGuestAsync();
            Done();
        }
        catch (Exception e) { Fail(e); }
    }

    public async void ForgotPassword()
    {
        if (!Ready()) return;
        SetBusy(true);
        try
        {
            await FirebaseManager.Instance.SendPasswordResetEmailAsync(Read(emailInput));
            ShowStatus("Reset link sent. Check your email.", false);
        }
        catch (Exception e) { ShowStatus(Message(e), true); }
        SetBusy(false);
    }

    // Saves the name typed on Sign Up to the player's profile in the database
    private async System.Threading.Tasks.Task SaveName()
    {
        string playerName = Read(nameInput);
        var data = FindFirstObjectByType<WardrobeFirebaseData>();
        if (string.IsNullOrEmpty(playerName) || data == null || !FirebaseManager.Instance.IsDatabaseReady)
        {
            return;
        }

        try
        {
            PlayerProfileData profile = await data.LoadProfileAsync();
            if (profile == null)
            {
                profile = new PlayerProfileData { buddyName = "" };   // buddy comes from the blind box
            }
            profile.playerName = playerName;
            await data.SaveProfileAsync(profile);
        }
        catch (Exception e)
        {
            // The account still works if the profile save fails
            Debug.LogWarning("Could not save player name: " + e.Message);
        }
    }

    private bool Ready()
    {
        var manager = FirebaseManager.Instance;
        if (manager == null || !manager.FirebaseInitialized)
        {
            ShowStatus(manager != null && !string.IsNullOrEmpty(manager.LastError)
                ? manager.LastError : "Still connecting... try again in a moment.", true);
            return false;
        }
        return true;
    }

    private void Done()
    {
        SetBusy(false);
        ShowStatus("", false);
        AudioManager.PlaySound("loginOk");
        onSuccess.Invoke();
    }

    private void Fail(Exception e)
    {
        SetBusy(false);
        AudioManager.PlaySound("loginFail");
        ShowStatus(Message(e), true);
    }

    // FirebaseManager's messages look like "Sign-in failed: The password is incorrect."
    private string Message(Exception e)
    {
        string text = e.Message;
        int colon = text.IndexOf(": ");
        return colon >= 0 ? text.Substring(colon + 2) : text;
    }

    private string Read(TMP_InputField field)
    {
        return field != null ? field.text.Trim() : "";
    }

    // Passwords are not trimmed: spaces can be part of them
    private string Password()
    {
        return passwordInput != null ? passwordInput.text : "";
    }

    private void ShowStatus(string message, bool isError)
    {
        if (statusText == null) return;
        statusText.text = message;
        statusText.color = isError ? errorColor : infoColor;
    }

    private void SetBusy(bool busy)
    {
        if (buttons == null) return;
        foreach (Button b in buttons)
        {
            if (b != null) b.interactable = !busy;
        }
    }
}
