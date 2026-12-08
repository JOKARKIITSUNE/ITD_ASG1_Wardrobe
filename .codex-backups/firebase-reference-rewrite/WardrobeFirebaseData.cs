using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Database;
using UnityEngine;

[Serializable]
public class PlayerProfileData
{
    public string playerName;
    public string buddyName;
    public string furColorHex;
    public string ears;
    public long createdAtUnixMs;
}

[Serializable]
public class BuddyStateData
{
    public int level = 1;
    public int stylePoints;
    public int coins;
    public float comfort = 100f;
    public float confidence = 100f;
    public float happiness = 100f;
    public float freshness = 100f;
    public long lastSeenUnixMs;
}

[Serializable]
public class WardrobeItemData
{
    public string itemId;
    public string name;
    public string slot;
    public string template;
    public string colorHex;
    public string fabric;
    public string pattern;
    public List<string> tags = new List<string>();
    public int timesWorn;
    public string lastWornWeekId;
}

[Serializable]
public class StyleWeekData
{
    public string weekId;
    public int day = 1;
    public List<string> occasionsDone = new List<string>();
    public List<string> wornItemIds = new List<string>();
    public int stylePoints;
    public bool completed;
}

[Serializable]
public class OccasionData
{
    public string cardId;
    public string day;
    public string title;
    public string story;
    public string[] requirements;
}

/// <summary>
/// Saves and loads Wardrobe Rewind data under the signed-in player's own UID.
/// Add this component to the same persistent GameObject as FirebaseManager.
/// </summary>
public class WardrobeFirebaseData : MonoBehaviour
{
    private FirebaseManager manager;

    private void Awake()
    {
        manager = GetComponent<FirebaseManager>();
        if (manager == null)
            manager = FirebaseManager.Instance;
    }

    public async Task SaveProfileAsync(PlayerProfileData profile)
    {
        Validate(profile, "profile");
        await UserReference("profile").SetRawJsonValueAsync(JsonUtility.ToJson(profile));
    }

    public async Task<PlayerProfileData> LoadProfileAsync()
    {
        DataSnapshot snapshot = await UserReference("profile").GetValueAsync();
        return snapshot.Exists
            ? JsonUtility.FromJson<PlayerProfileData>(snapshot.GetRawJsonValue())
            : null;
    }

    public async Task SaveBuddyAsync(BuddyStateData buddy)
    {
        Validate(buddy, "buddy state");
        await UserReference("buddy").SetRawJsonValueAsync(JsonUtility.ToJson(buddy));
    }

    public async Task<BuddyStateData> LoadBuddyAsync()
    {
        DataSnapshot snapshot = await UserReference("buddy").GetValueAsync();
        return snapshot.Exists
            ? JsonUtility.FromJson<BuddyStateData>(snapshot.GetRawJsonValue())
            : null;
    }

    public async Task<string> SaveWardrobeItemAsync(WardrobeItemData item)
    {
        Validate(item, "wardrobe item");

        DatabaseReference wardrobe = UserReference("wardrobe");
        if (string.IsNullOrWhiteSpace(item.itemId))
            item.itemId = wardrobe.Push().Key;

        await wardrobe.Child(item.itemId).SetRawJsonValueAsync(JsonUtility.ToJson(item));
        return item.itemId;
    }

    public async Task<List<WardrobeItemData>> LoadWardrobeAsync()
    {
        DataSnapshot snapshot = await UserReference("wardrobe").GetValueAsync();
        List<WardrobeItemData> items = new List<WardrobeItemData>();

        foreach (DataSnapshot child in snapshot.Children)
        {
            WardrobeItemData item = JsonUtility.FromJson<WardrobeItemData>(child.GetRawJsonValue());
            if (item != null)
            {
                item.itemId = child.Key;
                items.Add(item);
            }
        }

        return items;
    }

    public async Task SaveWeekAsync(StyleWeekData week)
    {
        Validate(week, "week progress");
        if (string.IsNullOrWhiteSpace(week.weekId) || week.weekId.Contains("/"))
            throw new ArgumentException("weekId must be set and cannot contain '/'.");

        await UserReference("progress")
            .Child(week.weekId)
            .SetRawJsonValueAsync(JsonUtility.ToJson(week));
    }

    public async Task<StyleWeekData> LoadWeekAsync(string weekId)
    {
        if (string.IsNullOrWhiteSpace(weekId) || weekId.Contains("/"))
            throw new ArgumentException("weekId must be set and cannot contain '/'.");

        DataSnapshot snapshot = await UserReference("progress").Child(weekId).GetValueAsync();
        return snapshot.Exists
            ? JsonUtility.FromJson<StyleWeekData>(snapshot.GetRawJsonValue())
            : null;
    }

    private DatabaseReference UserReference(string path)
    {
        if (manager == null)
            manager = FirebaseManager.Instance;

        if (manager == null || !manager.IsReady || manager.Database == null)
            throw new InvalidOperationException("Firebase is not ready yet.");

        if (string.IsNullOrWhiteSpace(manager.UserId))
            throw new InvalidOperationException("There is no signed-in Firebase user.");

        return manager.Database
            .GetReference("users")
            .Child(manager.UserId)
            .Child(path);
    }

    private static void Validate(object value, string label)
    {
        if (value == null)
            throw new ArgumentNullException(label);
    }
}
