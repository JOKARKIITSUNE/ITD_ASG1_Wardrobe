using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Connect these public methods to Unity UI Buttons for a small Firebase demo.</summary>
public class FirebaseDemoActions : MonoBehaviour
{
    [Header("Optional UI")]
    [SerializeField] private TMP_InputField buddyNameInput;
    [SerializeField] private TMP_InputField emailInput;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private TMP_Text statusLabel;

    private FirebaseManager manager;
    private WardrobeFirebaseData data;

    private void Awake()
    {
        manager = FirebaseManager.Instance;
        data = FindFirstObjectByType<WardrobeFirebaseData>();
    }

    private void OnEnable()
    {
        if (FirebaseManager.Instance != null)
            FirebaseManager.Instance.StatusChanged += SetStatus;
    }

    private void OnDisable()
    {
        if (FirebaseManager.Instance != null)
            FirebaseManager.Instance.StatusChanged -= SetStatus;
    }

    public async void ContinueAsGuest()
    {
        if (!CanUseAuth()) return;
        try { await manager.ContinueAsGuestAsync(); }
        catch (Exception e) { ShowError(e); }
    }

    public async void CreateAccountOrUpgradeGuest()
    {
        if (!CanUseAuth()) return;
        try { await manager.RegisterOrUpgradeGuestAsync(ReadEmail(), ReadPassword()); }
        catch (Exception e) { ShowError(e); }
    }

    public async void SignInWithEmail()
    {
        if (!CanUseAuth()) return;
        try { await manager.SignInWithEmailAsync(ReadEmail(), ReadPassword()); }
        catch (Exception e) { ShowError(e); }
    }

    public async void SendPasswordReset()
    {
        if (!CanUseAuth()) return;
        try { await manager.SendPasswordResetEmailAsync(ReadEmail()); }
        catch (Exception e) { ShowError(e); }
    }

    public void SignOut()
    {
        if (!CanUseAuth()) return;
        try { manager.SignOut(); }
        catch (Exception e) { ShowError(e); }
    }

    public async void SaveStarterProfile()
    {
        if (!CanUseDatabase()) return;
        string buddyName = buddyNameInput != null ? buddyNameInput.text.Trim() : "Mochi";
        if (string.IsNullOrWhiteSpace(buddyName)) buddyName = "Mochi";
        try
        {
            PlayerProfileData profile = await data.LoadProfileAsync();
            if (profile == null)
                profile = new PlayerProfileData { playerName = "Guest", buddyName = buddyName,
                    furColorHex = "#F4C7B8", ears = "Round" };
            else profile.buddyName = buddyName;
            await data.SaveProfileAsync(profile);
            SetStatus("Buddy profile saved to your account.");
        }
        catch (Exception e) { ShowError(e); }
    }

    public async void SaveSampleTop()
    {
        if (!CanUseDatabase()) return;
        try
        {
            string id = await data.CreateWardrobeItemAsync(new WardrobeItemData
            {
                name = "Blue everyday tee", slot = "Top", template = "BasicTee",
                colorHex = "#76A8D7", fabric = "Cotton", pattern = "Plain",
                tags = new List<string> { "Casual", "Light" }, timesWorn = 0
            });
            SetStatus("Sample top saved. ID: " + id);
        }
        catch (Exception e) { ShowError(e); }
    }

    public async void LoadAndShowSummary()
    {
        if (!CanUseDatabase()) return;
        try
        {
            PlayerProfileData profile = await data.LoadProfileAsync();
            List<WardrobeItemData> wardrobe = await data.LoadWardrobeAsync();
            SetStatus((profile != null ? profile.buddyName : "No buddy profile") +
                " · " + wardrobe.Count + " wardrobe item(s)");
        }
        catch (Exception e) { ShowError(e); }
    }

    private string ReadEmail() { return emailInput != null ? emailInput.text.Trim() : string.Empty; }
    private string ReadPassword() { return passwordInput != null ? passwordInput.text : string.Empty; }

    private bool CanUseAuth()
    {
        if (manager == null) manager = FirebaseManager.Instance;
        if (manager == null || !manager.FirebaseInitialized)
        {
            SetStatus(manager != null && !string.IsNullOrEmpty(manager.LastError)
                ? manager.LastError : "Firebase is still starting. Try again in a moment.");
            return false;
        }
        return true;
    }

    private bool CanUseDatabase()
    {
        if (!CanUseAuth()) return false;
        if (data == null) data = FindFirstObjectByType<WardrobeFirebaseData>();
        if (!manager.IsDatabaseReady || data == null)
        {
            SetStatus("Add the Realtime Database URL in Firebase Manager and check Firebase Console setup.");
            return false;
        }
        if (!manager.IsSignedIn)
        {
            SetStatus("Sign in as a guest or with email before saving player data.");
            return false;
        }
        return true;
    }

    private void ShowError(Exception exception)
    {
        Debug.LogException(exception, this);
        SetStatus(exception.GetBaseException().Message);
    }

    private void SetStatus(string message)
    {
        if (statusLabel != null) statusLabel.text = message;
        Debug.Log(message, this);
    }
}
