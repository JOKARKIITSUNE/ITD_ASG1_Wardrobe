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
    public long createdAtUtcMs;
    public long updatedAtUtcMs;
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
    public float hunger = 100f;      // drops over real time, food fills it back up
    public int petCoinsToday;        // Pet gives +1 coin, a few times a day
    public string petCoinDay;        // the day petCoinsToday counts for (yyyy-MM-dd)
    public int fetchBest;            // best Fetch score
    public int fetchRoundsToday;     // Fetch rounds that paid coins today
    public string fetchDay;          // the day fetchRoundsToday counts for (yyyy-MM-dd)
    public long updatedAtUtcMs;
}

// One kind of food the player owns, e.g. Strawberry x5
[Serializable]
public class FoodStack
{
    public string id;
    public int count;
}

// users/{uid}/inventory: the snacks bought in the shop
[Serializable]
public class InventoryData
{
    public List<FoodStack> food = new List<FoodStack>();
    public long updatedAtUtcMs;
}

// users/{uid}/purchases/{pushId}: one record per shop purchase
[Serializable]
public class PurchaseData
{
    public string itemId;
    public int price;
    public int coinsLeft;
    public long createdAtUtcMs;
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
    public bool colourCaptured;   // true for clothes the player snapped with the camera
    public bool loaded;           // snapped clothes on their hanger card (max 3 per category)
    public long createdAtUtcMs;
    public long updatedAtUtcMs;
}

[Serializable]
public class StyleWeekData
{
    public string weekId;
    public int day = 1;
    public string occasionId;   // today's rolled event from /occasions (empty until rolled)
    public int rerolls;         // paid rerolls used today
    public List<string> occasionsDone = new List<string>();
    public List<string> wornItemIds = new List<string>();
    public List<int> dayStars = new List<int>();   // 1-3 stars per finished day
    public List<string> dayOutfits = new List<string>();   // item ids worn each day, comma separated
    public List<string> dayHighlights = new List<string>();   // what happened in each day's story
    public List<string> dayEvents = new List<string>();   // the event id each finished day had (for the Week tab)
    public int stylePoints;
    public bool completed;
    public long updatedAtUtcMs;
}

[Serializable]
public class OccasionData
{
    public string cardId;
    public string day;
    public string title;
    public string story;
    public string[] requirements;
    public int coins = 10;
    public int stylePoints = 30;
    public string rarity = "common";
    public int weight = 10;
    public bool active = true;
    // How the event changes the buddy's stats (scaled by the outfit's stars)
    public int happiness;
    public int comfort;
    public int confidence;
    public int freshness;
    // The day story after Ready: morning line, a midday twist that checks the outfit, evening line
    public string morning;
    public string evening;
    public StoryTwist[] twists;
    public string scene;   // which drawn place the day story shows: School, Gym, Beach, Park, Street, City
}

// One thing that can happen in the middle of the day, e.g. "Scorching sun!".
// If the buddy wears something with this tag the "good" line plays and the stat
// goes up by amount, otherwise the "bad" line plays and it goes down.
[Serializable]
public class StoryTwist
{
    public string text;
    public string tag;
    public string good;
    public string bad;
    public string stat = "comfort";   // comfort / happiness / confidence / freshness
    public int amount = 10;
    public string fx;   // effect over the scene at midday: rain, wind, heat (or empty)
}

/// <summary>Stores player data under /users/{uid}; do not store private data at a shared root.</summary>
public class WardrobeFirebaseData : MonoBehaviour
{
    private FirebaseManager manager;

    private void Awake()
    {
        manager = GetComponent<FirebaseManager>();
        if (manager == null) manager = FirebaseManager.Instance;
    }

    public async Task SaveProfileAsync(PlayerProfileData profile)
    {
        Validate(profile, "profile");
        long now = UtcNowMs();
        if (profile.createdAtUtcMs <= 0) profile.createdAtUtcMs = now;
        profile.updatedAtUtcMs = now;
        await UserReference("profile").SetRawJsonValueAsync(JsonUtility.ToJson(profile));
    }

    public async Task<PlayerProfileData> LoadProfileAsync()
    {
        DataSnapshot snapshot = await UserReference("profile").GetValueAsync();
        return snapshot.Exists ? JsonUtility.FromJson<PlayerProfileData>(snapshot.GetRawJsonValue()) : null;
    }

    public async Task SaveBuddyAsync(BuddyStateData buddy)
    {
        Validate(buddy, "buddy state");
        buddy.updatedAtUtcMs = UtcNowMs();
        await UserReference("buddy").SetRawJsonValueAsync(JsonUtility.ToJson(buddy));
    }

    public async Task<BuddyStateData> LoadBuddyAsync()
    {
        DataSnapshot snapshot = await UserReference("buddy").GetValueAsync();
        return snapshot.Exists ? JsonUtility.FromJson<BuddyStateData>(snapshot.GetRawJsonValue()) : null;
    }

    /// <summary>Creates a new wardrobe record and returns its Firebase push ID.</summary>
    public async Task<string> CreateWardrobeItemAsync(WardrobeItemData item)
    {
        Validate(item, "wardrobe item");
        DatabaseReference collection = UserReference("wardrobe");
        item.itemId = collection.Push().Key;
        item.createdAtUtcMs = UtcNowMs();
        item.updatedAtUtcMs = item.createdAtUtcMs;
        await collection.Child(item.itemId).SetRawJsonValueAsync(JsonUtility.ToJson(item));
        return item.itemId;
    }

    /// <summary>Updates an existing wardrobe record without replacing its other fields.</summary>
    public async Task UpdateWardrobeItemAsync(WardrobeItemData item)
    {
        Validate(item, "wardrobe item");
        ValidateKey(item.itemId, "itemId");
        item.updatedAtUtcMs = UtcNowMs();
        await UserReference("wardrobe").Child(item.itemId)
            .UpdateChildrenAsync(ToDictionary(item));
    }

    public async Task DeleteWardrobeItemAsync(string itemId)
    {
        ValidateKey(itemId, "itemId");
        await UserReference("wardrobe").Child(itemId).RemoveValueAsync();
    }

    public async Task<WardrobeItemData> LoadWardrobeItemAsync(string itemId)
    {
        ValidateKey(itemId, "itemId");
        DataSnapshot snapshot = await UserReference("wardrobe").Child(itemId).GetValueAsync();
        return snapshot.Exists ? ParseWardrobeItem(snapshot) : null;
    }

    public async Task<List<WardrobeItemData>> LoadWardrobeAsync()
    {
        DataSnapshot snapshot = await UserReference("wardrobe").GetValueAsync();
        return ParseWardrobeItems(snapshot);
    }

    /// <summary>Queries one wardrobe slot. Add slot to the RTDB .indexOn rules.</summary>
    public async Task<List<WardrobeItemData>> LoadWardrobeBySlotAsync(string slot)
    {
        if (string.IsNullOrWhiteSpace(slot)) throw new ArgumentException("slot is required.");
        DataSnapshot snapshot = await UserReference("wardrobe").OrderByChild("slot").EqualTo(slot).GetValueAsync();
        return ParseWardrobeItems(snapshot);
    }

    /// <summary>Queries highest wear counts first. Add timesWorn to RTDB .indexOn rules.</summary>
    public async Task<List<WardrobeItemData>> LoadMostWornWardrobeAsync(int limit = 20)
    {
        if (limit < 1) throw new ArgumentOutOfRangeException("limit");
        DataSnapshot snapshot = await UserReference("wardrobe").OrderByChild("timesWorn")
            .LimitToLast(limit).GetValueAsync();
        List<WardrobeItemData> items = ParseWardrobeItems(snapshot);
        items.Sort((a, b) => b.timesWorn.CompareTo(a.timesWorn));
        return items;
    }

    public async Task SaveInventoryAsync(InventoryData inventory)
    {
        Validate(inventory, "inventory");
        inventory.updatedAtUtcMs = UtcNowMs();
        await UserReference("inventory").SetRawJsonValueAsync(JsonUtility.ToJson(inventory));
    }

    public async Task<InventoryData> LoadInventoryAsync()
    {
        DataSnapshot snapshot = await UserReference("inventory").GetValueAsync();
        return snapshot.Exists ? JsonUtility.FromJson<InventoryData>(snapshot.GetRawJsonValue()) : null;
    }

    /// <summary>Adds a purchase record with its own push ID (a simple shop history).</summary>
    public async Task LogPurchaseAsync(PurchaseData purchase)
    {
        Validate(purchase, "purchase");
        purchase.createdAtUtcMs = UtcNowMs();
        DatabaseReference record = UserReference("purchases").Push();
        await record.SetRawJsonValueAsync(JsonUtility.ToJson(purchase));
    }

    public async Task SaveWeekAsync(StyleWeekData week)
    {
        Validate(week, "week progress");
        ValidateKey(week.weekId, "weekId");
        week.updatedAtUtcMs = UtcNowMs();
        await UserReference("progress").Child(week.weekId).SetRawJsonValueAsync(JsonUtility.ToJson(week));
    }

    public async Task<StyleWeekData> LoadWeekAsync(string weekId)
    {
        ValidateKey(weekId, "weekId");
        DataSnapshot snapshot = await UserReference("progress").Child(weekId).GetValueAsync();
        return snapshot.Exists ? JsonUtility.FromJson<StyleWeekData>(snapshot.GetRawJsonValue()) : null;
    }

    private DatabaseReference UserReference(string path)
    {
        if (manager == null) manager = FirebaseManager.Instance;
        if (manager == null || !manager.IsDatabaseReady || manager.Database == null)
            throw new InvalidOperationException("Firebase Realtime Database is not ready. Check the Inspector URL and Firebase status.");
        if (string.IsNullOrWhiteSpace(manager.UserId))
            throw new InvalidOperationException("Sign in before loading or saving player data.");
        return manager.Database.GetReference("users").Child(manager.UserId).Child(path);
    }

    private static List<WardrobeItemData> ParseWardrobeItems(DataSnapshot snapshot)
    {
        List<WardrobeItemData> items = new List<WardrobeItemData>();
        foreach (DataSnapshot child in snapshot.Children)
        {
            WardrobeItemData item = ParseWardrobeItem(child);
            if (item != null) items.Add(item);
        }
        return items;
    }

    private static WardrobeItemData ParseWardrobeItem(DataSnapshot snapshot)
    {
        if (!snapshot.Exists || snapshot.GetRawJsonValue() == "null") return null;
        WardrobeItemData item = JsonUtility.FromJson<WardrobeItemData>(snapshot.GetRawJsonValue());
        if (item != null) item.itemId = snapshot.Key;
        return item;
    }

    private static Dictionary<string, object> ToDictionary(WardrobeItemData item)
    {
        return new Dictionary<string, object>
        {
            { "itemId", item.itemId }, { "name", item.name }, { "slot", item.slot },
            { "template", item.template }, { "colorHex", item.colorHex }, { "fabric", item.fabric },
            { "pattern", item.pattern }, { "tags", item.tags ?? new List<string>() },
            { "timesWorn", item.timesWorn }, { "lastWornWeekId", item.lastWornWeekId },
            { "colourCaptured", item.colourCaptured }, { "loaded", item.loaded },
            { "createdAtUtcMs", item.createdAtUtcMs }, { "updatedAtUtcMs", item.updatedAtUtcMs }
        };
    }

    private static long UtcNowMs() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }
    private static void Validate(object value, string label)
    {
        if (value == null) throw new ArgumentNullException(label);
    }
    private static void ValidateKey(string value, string label)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains(".") || value.Contains("#") ||
            value.Contains("$") || value.Contains("[") || value.Contains("]") || value.Contains("/"))
            throw new ArgumentException(label + " must be set and cannot contain Firebase key characters.");
    }
}
