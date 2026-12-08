// Gen-AI code (Claude, Anthropic): saves the player's progress to Firebase
// through WardrobeFirebaseData. Sits on FirebaseServices. AuthScreen's
// On Success calls SetUpPlayer, which loads (or creates) the player's
// profile, buddy (coins/SP/stats) and current week under users/{uid}.
// WeekProgress calls AddRewards (Ready), SetDay (Next) and CompleteWeek.
using System;
using System.Threading.Tasks;
using UnityEngine;


public class CloudSave : MonoBehaviour
{
    public static CloudSave Instance { get; private set; }

    [SerializeField]
    private WardrobeFirebaseData data;

    // Same key and names BlindBox uses for the buddy it picked
    [SerializeField]
    private string chosenBuddyKey = "ChosenBuddy";

    [SerializeField]
    private string[] buddyNames = new string[] { "Mochi", "Boba", "Matcha" };

    public PlayerProfileData Profile { get; private set; }
    public BuddyStateData Buddy { get; private set; }
    public StyleWeekData Week { get; private set; }
    public bool IsLoaded { get; private set; }

    // Fires when the player's data is loaded or changes (HUD listens to this)
    public event Action Changed;

    // The week in progress is always saved under progress/current
    private const string CurrentWeekId = "current";

    private void Awake()
    {
        Instance = this;
        if (data == null)
        {
            data = GetComponent<WardrobeFirebaseData>();
        }
    }

    // Called after Log In / Sign Up / Play as Guest succeeds
    public async void SetUpPlayer()
    {
        await SetUpPlayerAsync();
    }

    public async Task SetUpPlayerAsync()
    {
        IsLoaded = false;
        if (!CanSave())
        {
            return;
        }

        try
        {
            Profile = await data.LoadProfileAsync();
            if (Profile == null)
            {
                Profile = new PlayerProfileData { playerName = "Guest", buddyName = ChosenBuddyName() };
                await data.SaveProfileAsync(Profile);
                Debug.Log("CloudSave: new profile created");
            }

            Buddy = await data.LoadBuddyAsync();
            if (Buddy == null)
            {
                Buddy = new BuddyStateData();   // level 1, 0 coins, 0 SP, stats at 100
                await data.SaveBuddyAsync(Buddy);
                Debug.Log("CloudSave: new buddy created");
            }

            Week = await data.LoadWeekAsync(CurrentWeekId);
            if (Week == null)
            {
                Week = NewWeek();
                await data.SaveWeekAsync(Week);
            }

            IsLoaded = true;
            Debug.Log("CloudSave: loaded " + Profile.playerName + " / " + Profile.buddyName +
                      " - " + Buddy.coins + " coins, " + Buddy.stylePoints + " SP, day " + Week.day);
            Changed?.Invoke();
        }
        catch (Exception e)
        {
            // The game still runs without the cloud; it just won't save
            Debug.LogWarning("CloudSave: could not load player - " + e.Message);
        }
    }

    // Ready: adds the day's rewards and marks the occasion as done
    public void AddRewards(int coins, int stylePoints, float comfort, string occasion)
    {
        if (Buddy == null) Buddy = new BuddyStateData();   // offline: keep counting locally
        if (Week == null) Week = NewWeek();

        Buddy.coins += coins;
        Buddy.stylePoints += stylePoints;
        Buddy.comfort = Mathf.Min(100f, Buddy.comfort + comfort);
        Week.stylePoints += stylePoints;
        if (!Week.occasionsDone.Contains(occasion))
        {
            Week.occasionsDone.Add(occasion);
        }

        Changed?.Invoke();
        SaveBuddy();
        SaveWeek();
        SaveChosenBuddy();
    }

    // Next: remembers which day the player is on
    public void SetDay(int day)
    {
        if (Week == null) Week = NewWeek();
        Week.day = day;
        SaveWeek();
    }

    // After Friday: keeps a copy of the finished week and starts a fresh one
    public async void CompleteWeek()
    {
        if (Week == null) return;
        Week.completed = true;

        if (CanSave())
        {
            try
            {
                StyleWeekData finished = JsonUtility.FromJson<StyleWeekData>(JsonUtility.ToJson(Week));
                finished.weekId = "week-" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                await data.SaveWeekAsync(finished);
            }
            catch (Exception e)
            {
                Debug.LogWarning("CloudSave: could not save finished week - " + e.Message);
            }
        }

        Week = NewWeek();
        SaveWeek();
        Changed?.Invoke();
    }

    // Saves the buddy record (coins, SP, stats) as it is now
    public async void SaveBuddy()
    {
        if (!CanSave() || Buddy == null)
        {
            return;
        }

        try
        {
            await data.SaveBuddyAsync(Buddy);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not save buddy - " + e.Message);
        }
    }

    private async void SaveWeek()
    {
        if (!CanSave() || Week == null)
        {
            return;
        }

        try
        {
            await data.SaveWeekAsync(Week);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not save week - " + e.Message);
        }
    }

    private StyleWeekData NewWeek()
    {
        return new StyleWeekData { weekId = CurrentWeekId, day = 1 };
    }

    // Writes the blind-box pick into the profile (Mochi / Boba / Matcha)
    public async void SaveChosenBuddy()
    {
        if (!CanSave() || Profile == null)
        {
            return;
        }

        string name = ChosenBuddyName();
        if (Profile.buddyName == name)
        {
            return;
        }

        Profile.buddyName = name;
        try
        {
            await data.SaveProfileAsync(Profile);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not save buddy name - " + e.Message);
        }
    }

    private string ChosenBuddyName()
    {
        int pick = PlayerPrefs.GetInt(chosenBuddyKey, 0);
        if (pick < 0 || pick >= buddyNames.Length)
        {
            pick = 0;
        }
        return buddyNames[pick];
    }

    private bool CanSave()
    {
        var manager = FirebaseManager.Instance;
        return data != null && manager != null && manager.IsDatabaseReady && manager.IsSignedIn;
    }
}
