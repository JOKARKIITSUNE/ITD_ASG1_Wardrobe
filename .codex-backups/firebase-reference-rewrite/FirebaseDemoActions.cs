using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

/// <summary>
/// Small Unity Button bridge for trying the Firebase data methods in the Inspector.
/// Replace these sample actions with the real Start, Wardrobe, and Save buttons later.
/// </summary>
public class FirebaseDemoActions : MonoBehaviour
{
    [SerializeField] private TMP_InputField buddyNameInput;
    [SerializeField] private TMP_Text statusLabel;

    private FirebaseManager manager;
    private WardrobeFirebaseData data;

    private void Awake()
    {
        manager = FirebaseManager.Instance;
        data = FindFirstObjectByType<WardrobeFirebaseData>();
    }

    public async void SaveStarterProfile()
    {
        if (!CanUseFirebase())
            return;

        string buddyName = buddyNameInput != null
            ? buddyNameInput.text.Trim()
            : "Mochi";

        if (string.IsNullOrWhiteSpace(buddyName))
            buddyName = "Mochi";

        try
        {
            PlayerProfileData profile = await data.LoadProfileAsync();
            if (profile == null)
            {
                profile = new PlayerProfileData
                {
                    playerName = "Guest",
                    buddyName = buddyName,
                    furColorHex = "#F4C7B8",
                    ears = "Round",
                    createdAtUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                };
            }
            else
            {
                profile.buddyName = buddyName;
            }

            await data.SaveProfileAsync(profile);
            SetStatus("Buddy profile saved.");
        }
        catch (Exception exception)
        {
            ShowError("Profile save failed", exception);
        }
    }

    public async void SaveSampleTop()
    {
        if (!CanUseFirebase())
            return;

        try
        {
            WardrobeItemData item = new WardrobeItemData
            {
                name = "Blue everyday tee",
                slot = "Top",
                template = "BasicTee",
                colorHex = "#76A8D7",
                fabric = "Cotton",
                pattern = "Plain",
                tags = new List<string> { "Casual", "Light" },
                timesWorn = 0,
                lastWornWeekId = ""
            };

            string itemId = await data.SaveWardrobeItemAsync(item);
            SetStatus("Sample top saved. ID: " + itemId);
        }
        catch (Exception exception)
        {
            ShowError("Wardrobe save failed", exception);
        }
    }

    public async void LoadAndShowSummary()
    {
        if (!CanUseFirebase())
            return;

        try
        {
            PlayerProfileData profile = await data.LoadProfileAsync();
            List<WardrobeItemData> wardrobe = await data.LoadWardrobeAsync();
            string name = profile != null ? profile.buddyName : "No profile yet";
            SetStatus(name + " · " + wardrobe.Count + " wardrobe item(s)");
        }
        catch (Exception exception)
        {
            ShowError("Load failed", exception);
        }
    }

    private bool CanUseFirebase()
    {
        if (manager == null)
            manager = FirebaseManager.Instance;

        if (data == null)
            data = FindFirstObjectByType<WardrobeFirebaseData>();

        if (manager == null || !manager.IsReady || data == null)
        {
            SetStatus(manager != null && !string.IsNullOrEmpty(manager.LastError)
                ? manager.LastError
                : "Firebase is still connecting. Try again in a moment.");
            return false;
        }

        return true;
    }

    private void ShowError(string title, Exception exception)
    {
        Debug.LogException(exception, this);
        SetStatus(title + ". Check the Unity Console and Firebase rules.");
    }

    private void SetStatus(string message)
    {
        if (statusLabel != null)
            statusLabel.text = message;

        Debug.Log(message, this);
    }
}
