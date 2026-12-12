// Gen-AI generated code (Claude, Anthropic). References: REFERENCES.md
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Auth;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;


public class CloudSave : MonoBehaviour
{
    public static CloudSave Instance { get; private set; }

    [SerializeField]
    private WardrobeFirebaseData data;


    public PlayerProfileData Profile { get; private set; }
    public BuddyStateData Buddy { get; private set; }
    public StyleWeekData Week { get; private set; }
    public bool IsLoaded { get; private set; }

    // A UID plus generation number prevents an older account's asynchronous
    // reads from replacing the current player's in-memory state.
    private string activeUserId;
    private string loadingUserId;
    private int loadGeneration;
    private bool isLoadingPlayer;
    private FirebaseManager subscribedAuthManager;

    // The buddy the blind box gave this player (Mochi / Boba / Matcha).
    // Saved on the account, so each player on the same phone has their own.
    public string BuddyName => HasBuddy ? Profile.buddyName : "Your buddy";

    // False until this account has opened its blind box
    public bool HasBuddy => Profile != null && !string.IsNullOrEmpty(Profile.buddyName);

    // A player finished logging in (or logged out). BlindBox listens so it
    // shows this player's buddy, not the last player's
    public event Action PlayerLoaded;

    // Fires when the player's data is loaded or changes (HUD listens to this)
    public event Action Changed;

    // The week in progress is always saved under progress/current
    private const string CurrentWeekId = "current";

    // The 9 garments on the hanger cards: id (= Garment_<id>), slot, colour, tags
    private static readonly string[,] Garments = new string[,]
    {
        { "Tee",        "T-shirt",     "Top",    "#6C9BEA", "Casual,Light" },
        { "LongSleeve", "Long sleeve", "Top",    "#F4F1EC", "Casual,Warm" },
        { "Jeans",      "Jeans",       "Bottom", "#3E6FC2", "Casual" },
        { "Shorts",     "Shorts",      "Bottom", "#3A3550", "Light,Sporty" },
        { "Skirt",      "Skirt",       "Bottom", "#FF9FB0", "Formal,Light" },
        { "Hoodie",     "Hoodie",      "Outer",  "#A897FA", "Warm,Casual" },
        { "Jacket",     "Jacket",      "Outer",  "#FFD166", "Formal,Warm" },
        { "Sneakers",   "Sneakers",    "Shoes",  "#E5484D", "Casual,Sporty" },
        { "Boots",      "Boots",       "Shoes",  "#2B2340", "Warm,Formal" },
    };

    private readonly Dictionary<string, WardrobeItemData> wardrobe = new Dictionary<string, WardrobeItemData>();

    // ---------- Events (live from /occasions) ----------
    [SerializeField]
    private FirebaseOccasionFeed occasionFeed;

    private List<OccasionData> occasionPool = new List<OccasionData>();

    // Today's event in the Style Week (null until the pool has loaded)
    public OccasionData TodayOccasion
    {
        get
        {
            if (Week == null || string.IsNullOrEmpty(Week.occasionId)) return null;
            return occasionPool.Find(o => o.cardId == Week.occasionId);
        }
    }

    private void OnEnable()
    {
        if (occasionFeed != null) occasionFeed.OccasionsChanged += OnOccasionsChanged;
        SubscribeToAuthChanges();
    }

    private void OnDisable()
    {
        if (occasionFeed != null) occasionFeed.OccasionsChanged -= OnOccasionsChanged;
        UnsubscribeFromAuthChanges();
        if (occasionFeed != null) occasionFeed.StopListening();
    }

    private void Start()
    {
        // OnEnable may run before FirebaseManager.Awake on another object.
        SubscribeToAuthChanges();
        if (subscribedAuthManager != null && subscribedAuthManager.HasCompletedAuthInitialization)
            HandleAuthInitializationCompleted(subscribedAuthManager.InitialUser);
    }

    private void SubscribeToAuthChanges()
    {
        if (subscribedAuthManager != null) return;
        subscribedAuthManager = FirebaseManager.Instance;
        if (subscribedAuthManager == null) return;
        subscribedAuthManager.AuthStateChanged += HandleAuthStateChanged;
        subscribedAuthManager.AuthInitializationCompleted += HandleAuthInitializationCompleted;
    }

    private void UnsubscribeFromAuthChanges()
    {
        if (subscribedAuthManager == null) return;
        subscribedAuthManager.AuthStateChanged -= HandleAuthStateChanged;
        subscribedAuthManager.AuthInitializationCompleted -= HandleAuthInitializationCompleted;
        subscribedAuthManager = null;
    }

    private void HandleAuthStateChanged(FirebaseUser user)
    {
        string nextUserId = user != null ? user.UserId : null;
        if (string.Equals(activeUserId, nextUserId, StringComparison.Ordinal)) return;

        activeUserId = nextUserId;
        InvalidatePendingLoad();
        ClearPlayerState();
    }

    private void HandleAuthInitializationCompleted(FirebaseUser user)
    {
        HandleAuthStateChanged(user);
        if (user != null && subscribedAuthManager != null && subscribedAuthManager.IsDatabaseReady)
            SetUpPlayer();
    }

    private void InvalidatePendingLoad()
    {
        loadGeneration++;
        isLoadingPlayer = false;
        loadingUserId = null;
    }

    /// <summary>Clears all account-owned memory and visible avatar state.</summary>
    private void ClearPlayerState()
    {
        if (occasionFeed != null) occasionFeed.StopListening();
        occasionPool.Clear();
        TakeOffClothes();
        GarmentColour.ShowStarters();

        Profile = null;
        Buddy = null;
        Week = null;
        Inventory = new InventoryData();
        foreach (string food in StarterFood) AddFood(food, 1);
        wardrobe.Clear();
        IsLoaded = false;

        Changed?.Invoke();
        PlayerLoaded?.Invoke();
    }

    // Called whenever /occasions changes (also when edited on the web)
    private void OnOccasionsChanged(List<OccasionData> occasions)
    {
        occasionPool = occasions.FindAll(o => o.active);
        Debug.Log("CloudSave: " + occasionPool.Count + " events in the pool");
        Changed?.Invoke();
    }

    public const int RerollCost = 5;

    public bool HasRolled => TodayOccasion != null;

    public List<OccasionData> Pool => occasionPool;

    // ROLL on the occasion card: first roll of the day is free, rerolls cost coins.
    // Returns null if it worked, or a message to show on the card.
    public string Roll()
    {
        if (Week == null) Week = NewWeek();
        if (occasionPool.Count == 0) return "Events are still loading... try again!";

        if (HasRolled)
        {
            if (Buddy == null || Buddy.coins < RerollCost) return "You need " + RerollCost + " coins to reroll.";
            Buddy.coins -= RerollCost;
            Week.rerolls++;
            SaveBuddy();
        }

        DrawOccasion();
        SaveWeek();
        Changed?.Invoke();
        return null;
    }

    // Weighted random pick, never the same event twice in a row
    private void DrawOccasion()
    {
        if (occasionPool.Count == 0 || Week == null) return;

        string last = Week.occasionId;
        int total = 0;
        foreach (OccasionData o in occasionPool)
        {
            if (o.cardId != last || occasionPool.Count == 1) total += Mathf.Max(1, o.weight);
        }

        int roll = UnityEngine.Random.Range(0, total);
        foreach (OccasionData o in occasionPool)
        {
            if (o.cardId == last && occasionPool.Count > 1) continue;
            roll -= Mathf.Max(1, o.weight);
            if (roll < 0)
            {
                Week.occasionId = o.cardId;
                break;
            }
        }
        Debug.Log("CloudSave: today's event is " + Week.occasionId);
    }

    private void Awake()
    {
        Instance = this;

        // Starter snacks so Feed works before (or without) logging in
        Inventory = new InventoryData();
        foreach (string food in StarterFood) AddFood(food, 1);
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
        FirebaseManager manager = FirebaseManager.Instance;
        if (!CanSave() || manager == null || string.IsNullOrWhiteSpace(manager.UserId)) return;

        string userId = manager.UserId;
        if (!string.Equals(activeUserId, userId, StringComparison.Ordinal))
        {
            activeUserId = userId;
            InvalidatePendingLoad();
            ClearPlayerState();
        }

        if (IsLoaded || (isLoadingPlayer && loadingUserId == userId)) return;

        int generation = ++loadGeneration;
        isLoadingPlayer = true;
        loadingUserId = userId;
        ClearPlayerState();
        try
        {
            PlayerProfileData profile = await data.LoadProfileAsync();
            if (!IsCurrentLoad(userId, generation)) return;
            if (profile == null)
            {
                profile = new PlayerProfileData { playerName = "Guest", buddyName = "" };
                await data.SaveProfileAsync(profile);
                if (!IsCurrentLoad(userId, generation)) return;
                Debug.Log("CloudSave: new profile created");
            }
            Profile = profile;

            BuddyStateData buddy = await data.LoadBuddyAsync();
            if (!IsCurrentLoad(userId, generation)) return;
            if (buddy == null)
            {
                buddy = new BuddyStateData();
                await data.SaveBuddyAsync(buddy);
                if (!IsCurrentLoad(userId, generation)) return;
                Debug.Log("CloudSave: new buddy created");
            }
            Buddy = buddy;

            // Hunger kept dropping while the app was closed
            if (Buddy.updatedAtUtcMs > 0)
            {
                double hoursAway = (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - Buddy.updatedAtUtcMs) / 3600000.0;
                Buddy.hunger = Mathf.Clamp(Buddy.hunger - (float)hoursAway * HungerPerHour, 0f, 100f);
            }

            InventoryData inventory = await data.LoadInventoryAsync();
            if (!IsCurrentLoad(userId, generation)) return;
            if (inventory == null)
            {
                inventory = new InventoryData();
                foreach (string food in StarterFood)
                {
                    FoodStack stack = inventory.food.Find(item => item.id == food);
                    if (stack == null)
                    {
                        stack = new FoodStack { id = food };
                        inventory.food.Add(stack);
                    }
                    stack.count++;
                }
                await data.SaveInventoryAsync(inventory);
                if (!IsCurrentLoad(userId, generation)) return;
                Debug.Log("CloudSave: starter snacks added");
            }
            Inventory = inventory;

            StyleWeekData week = await data.LoadWeekAsync(CurrentWeekId);
            if (!IsCurrentLoad(userId, generation)) return;
            if (week == null)
            {
                week = NewWeek();
                await data.SaveWeekAsync(week);
                if (!IsCurrentLoad(userId, generation)) return;
            }
            Week = week;

            if (!await LoadWardrobe(userId, generation)) return;

            // Start listening to /occasions; the first update draws today's event
            if (!IsCurrentLoad(userId, generation)) return;
            if (occasionFeed != null) occasionFeed.StartListening();

            IsLoaded = true;
            Debug.Log("CloudSave: loaded " + Profile.playerName + " / " + Profile.buddyName +
                      " - " + Buddy.coins + " coins, " + Buddy.stylePoints + " SP, day " + Week.day);
            Changed?.Invoke();
            PlayerLoaded?.Invoke();
        }
        catch (Exception e)
        {
            if (IsCurrentLoad(userId, generation))
            {
                ClearPlayerState();
                Debug.LogWarning("CloudSave: could not load player - " + e.Message);
            }
        }
        finally
        {
            if (generation == loadGeneration)
            {
                isLoadingPlayer = false;
                loadingUserId = null;
            }
        }
    }

    private bool IsCurrentLoad(string userId, int generation)
    {
        FirebaseManager manager = FirebaseManager.Instance;
        return generation == loadGeneration && manager != null && manager.IsSignedIn &&
               string.Equals(manager.UserId, userId, StringComparison.Ordinal);
    }

    // Ready: adds the day's rewards and marks the occasion as done
    public void AddRewards(int coins, int stylePoints, float comfort, string occasion)
    {
        if (Buddy == null) Buddy = new BuddyStateData();   // offline: keep counting locally
        if (Week == null) Week = NewWeek();

        Buddy.coins += coins;
        Buddy.stylePoints += stylePoints;
        Buddy.level = LevelFor(Buddy.stylePoints);
        Buddy.comfort = Mathf.Min(100f, Buddy.comfort + comfort);
        Week.stylePoints += stylePoints;
        if (!Week.occasionsDone.Contains(occasion))
        {
            Week.occasionsDone.Add(occasion);
        }

        Changed?.Invoke();
        SaveBuddy();
        SaveWeek();
    }

    // Snapped clothes on a hanger card, per category (Top, Outer, Bottom, Shoes)
    public const int MaxLoadedPerCategory = 3;

    // The saved record for a garment (null if not loaded yet)
    public WardrobeItemData GetItem(string id)
    {
        return id != null && wardrobe.TryGetValue(id, out WardrobeItemData item) ? item : null;
    }

    // What a hanger garment can cycle through: the starter piece first,
    // then the snapped pieces of that type that are loaded on the card
    public List<WardrobeItemData> CardItems(string template)
    {
        List<WardrobeItemData> list = new List<WardrobeItemData>();
        WardrobeItemData starter = GetItem(template);
        if (starter != null) list.Add(starter);
        foreach (WardrobeItemData item in SnappedItems(null))
            if (item.template == template && item.loaded) list.Add(item);
        return list;
    }

    // Every snapped piece (or only one category), oldest first
    public List<WardrobeItemData> SnappedItems(string slot)
    {
        List<WardrobeItemData> list = new List<WardrobeItemData>();
        foreach (WardrobeItemData item in wardrobe.Values)
            if (item.colourCaptured && item.itemId != item.template && (slot == null || item.slot == slot)) list.Add(item);
        list.Sort((a, b) => a.createdAtUtcMs.CompareTo(b.createdAtUtcMs));
        return list;
    }

    public int LoadedCount(string slot)
    {
        return SnappedItems(slot).FindAll(i => i.loaded).Count;
    }

    // Capture screen Save: adds the snapped piece as a NEW wardrobe item.
    // It goes on its hanger card straight away if that category has room.
    public async Task AddSnappedItem(WardrobeItemData item)
    {
        item.colourCaptured = true;
        item.loaded = LoadedCount(item.slot) < MaxLoadedPerCategory;
        item.createdAtUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        item.itemId = "local_" + Guid.NewGuid().ToString("N");
        if (CanSave())
        {
            try
            {
                await data.CreateWardrobeItemAsync(item);   // gives it a Firebase push ID
            }
            catch (Exception e)
            {
                Debug.LogWarning("CloudSave: could not save snapped item - " + e.Message);
            }
        }
        wardrobe[item.itemId] = item;
        Debug.Log("CloudSave: snapped " + item.name + " (" + item.template + ", " + item.colorHex + ") loaded " + item.loaded);
        Changed?.Invoke();
    }

    // Wardrobe screen: put a snapped piece on / off its card. False if the card is full.
    public bool SetLoaded(WardrobeItemData item, bool loaded)
    {
        if (loaded && !item.loaded && LoadedCount(item.slot) >= MaxLoadedPerCategory) return false;
        item.loaded = loaded;
        Changed?.Invoke();
        SaveItem(item);
        return true;
    }

    private async void SaveItem(WardrobeItemData item)
    {
        if (!CanSave() || item.itemId.StartsWith("local_")) return;
        try
        {
            await data.UpdateWardrobeItemAsync(item);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not save item - " + e.Message);
        }
    }

    // Garments the buddy is wearing right now (sockets holding a garment)
    public List<WardrobeItemData> WornItems()
    {
        List<WardrobeItemData> worn = new List<WardrobeItemData>();
        foreach (XRSocketInteractor socket in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None))
        {
            if (!socket.hasSelection) continue;
            // The garment knows which of the player's pieces it is right now
            string template = socket.interactablesSelected[0].transform.name.Replace("Garment_", "");
            string id = GarmentColour.CurrentItemId(template);
            if (wardrobe.TryGetValue(id, out WardrobeItemData item) && !worn.Contains(item)) worn.Add(item);
        }
        return worn;
    }

    // Ready needs at least a top and a bottom on the buddy
    public bool HasBasicOutfit()
    {
        List<WardrobeItemData> worn = WornItems();
        return worn.Exists(i => i.slot == "Top") && worn.Exists(i => i.slot == "Bottom");
    }

    // tags that work against each other. Wearing the opposite
    // of what the event wants (e.g. Warm boots to a Light beach trip) clashes.
    private static readonly Dictionary<string, string> Opposite = new Dictionary<string, string>
    {
        { "Light", "Warm" }, { "Warm", "Light" },
        { "Formal", "Sporty" }, { "Sporty", "Formal" },
    };

    // Ready: 3 stars if every requirement is met, 2 if some, 1 if none.
    // A requirement is met by a worn garment with that tag (or that slot, e.g. "Outer").
    // each piece that clashes with the event takes off a star
    // (never below 1), so clothes have downsides as well as upsides.
    public int ScoreOutfit(OccasionData occasion, List<string> missing, List<string> clashes = null)
    {
        if (occasion == null || occasion.requirements == null || occasion.requirements.Length == 0) return 3;
        List<WardrobeItemData> worn = WornItems();
        int met = 0;
        foreach (string need in occasion.requirements)
        {
            bool ok = worn.Exists(i => i.slot == need || (i.tags != null && i.tags.Contains(need)));
            if (ok) met++; else missing?.Add(need);
        }
        int stars = met == occasion.requirements.Length ? 3 : (met > 0 ? 2 : 1);

        foreach (WardrobeItemData item in worn)
        {
            if (item.tags == null) continue;
            foreach (string need in occasion.requirements)
            {
                if (Opposite.TryGetValue(need, out string bad) && item.tags.Contains(bad))
                {
                    clashes?.Add(item.name + " (too " + bad + ")");
                    stars--;
                    break;
                }
            }
        }
        return Mathf.Max(1, stars);
    }

    // Ready: the event changes the buddy's stats. Good effects scale with the
    // stars (3 = full); bad effects always apply; a 1-star outfit also upsets them.
    // Returns the biggest change for the pop-up, e.g. "+15 Happiness".
    public string ApplyEventEffects(OccasionData occasion, int stars)
    {
        if (Buddy == null) Buddy = new BuddyStateData();
        if (occasion == null) return null;

        int happy = Scale(occasion.happiness, stars) - (stars == 1 ? 5 : 0);
        int comfort = Scale(occasion.comfort, stars);
        int confidence = Scale(occasion.confidence, stars) - (stars == 1 ? 5 : 0);
        int fresh = Scale(occasion.freshness, stars);

        Buddy.happiness = Mathf.Clamp(Buddy.happiness + happy, 0f, 100f);
        Buddy.comfort = Mathf.Clamp(Buddy.comfort + comfort, 0f, 100f);
        Buddy.confidence = Mathf.Clamp(Buddy.confidence + confidence, 0f, 100f);
        Buddy.freshness = Mathf.Clamp(Buddy.freshness + fresh, 0f, 100f);

        Changed?.Invoke();
        SaveBuddy();

        // Pick the biggest change to show on the pop-up chip
        string[] names = { "Happiness", "Comfort", "Confidence", "Freshness" };
        int[] values = { happy, comfort, confidence, fresh };
        int best = 0;
        for (int i = 1; i < values.Length; i++) if (Mathf.Abs(values[i]) > Mathf.Abs(values[best])) best = i;
        return (values[best] >= 0 ? "+" : "") + values[best] + " " + names[best];
    }

    private static int Scale(int effect, int stars)
    {
        return effect > 0 ? Mathf.RoundToInt(effect * stars / 3f) : effect;
    }

    // Day story: the worn piece with this tag (or in this slot, e.g. "Outer"), or null
    public WardrobeItemData WornItemWithTag(string tag)
    {
        return WornItems().Find(i => i.slot == tag || (i.tags != null && i.tags.Contains(tag)));
    }

    // Day story: the midday twist moves one need up or down. Returns e.g. "+10 Comfort"
    public string ChangeStat(string stat, int amount)
    {
        if (Buddy == null) Buddy = new BuddyStateData();
        string label;
        switch ((stat ?? "").ToLower())
        {
            case "happiness":
                Buddy.happiness = Mathf.Clamp(Buddy.happiness + amount, 0f, 100f);
                label = "Happiness";
                break;
            case "confidence":
                Buddy.confidence = Mathf.Clamp(Buddy.confidence + amount, 0f, 100f);
                label = "Confidence";
                break;
            case "freshness":
                Buddy.freshness = Mathf.Clamp(Buddy.freshness + amount, 0f, 100f);
                label = "Freshness";
                break;
            default:
                Buddy.comfort = Mathf.Clamp(Buddy.comfort + amount, 0f, 100f);
                label = "Comfort";
                break;
        }
        Changed?.Invoke();
        SaveBuddy();
        return (amount >= 0 ? "+" : "") + amount + " " + label;
    }

    // Day story: remembers what happened today (saved with the week on Ready).
    // Blank entries keep it lined up with the days if a story was skipped.
    public void SaveDayHighlight(string line)
    {
        if (Week == null) return;
        if (Week.dayHighlights == null) Week.dayHighlights = new List<string>();
        while (Week.dayHighlights.Count < Week.dayStars.Count - 1) Week.dayHighlights.Add("");
        Week.dayHighlights.Add(line);
    }

    // Style Points needed for each level (Lv 1 starts at 0)
    public static readonly int[] LevelSteps = { 0, 100, 250, 450, 700 };

    public static int LevelFor(int stylePoints)
    {
        int level = 1;
        for (int i = 1; i < LevelSteps.Length; i++)
        {
            if (stylePoints >= LevelSteps[i]) level = i + 1;
        }
        return level;
    }

    // An event from the pool by its id (null if the pool hasn't loaded)
    public OccasionData FindOccasion(string id)
    {
        return occasionPool.Find(o => o.cardId == id);
    }

    // Pet button: a little happiness boost, plus +1 coin a few times a day
    public const int PetCoinsPerDay = 5;

    public void Pet()
    {
        if (Buddy == null) Buddy = new BuddyStateData();
        Buddy.happiness = Mathf.Min(100f, Buddy.happiness + 5f);

        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (Buddy.petCoinDay != today)
        {
            Buddy.petCoinDay = today;
            Buddy.petCoinsToday = 0;
        }
        if (Buddy.petCoinsToday < PetCoinsPerDay)
        {
            Buddy.petCoinsToday++;
            Buddy.coins++;
        }

        Changed?.Invoke();
        SaveBuddy();
    }

    // Fetch: coins for the first few rounds each day, plus the best score
    public const int PaidFetchRoundsPerDay = 3;

    public bool FetchPaysToday()
    {
        if (Buddy == null) return false;
        return Buddy.fetchDay != DateTime.Now.ToString("yyyy-MM-dd") || Buddy.fetchRoundsToday < PaidFetchRoundsPerDay;
    }

    // Returns the coins actually given (0 once today's paid rounds are used up)
    public int FinishFetch(int points, out bool newBest)
    {
        if (Buddy == null) Buddy = new BuddyStateData();
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (Buddy.fetchDay != today)
        {
            Buddy.fetchDay = today;
            Buddy.fetchRoundsToday = 0;
        }

        int coins = 0;
        if (Buddy.fetchRoundsToday < PaidFetchRoundsPerDay)
        {
            Buddy.fetchRoundsToday++;
            coins = points;
            Buddy.coins += coins;
        }

        newBest = points > Buddy.fetchBest;
        if (newBest) Buddy.fetchBest = points;

        Changed?.Invoke();
        SaveBuddy();
        return coins;
    }

    // ---------- Food: hunger, shop and feeding ----------
    public InventoryData Inventory { get; private set; }

    // How fast hunger empties (100 -> 0 in about 8 hours), also while the app is closed
    public const float HungerPerHour = 12f;

    // Snacks every new player starts with
    private static readonly string[] StarterFood = { "Strawberry", "Strawberry", "Strawberry", "Cookie" };

    public int FoodCount(string id)
    {
        if (Inventory == null) return 0;
        FoodStack stack = Inventory.food.Find(f => f.id == id);
        return stack != null ? stack.count : 0;
    }

    private void AddFood(string id, int amount)
    {
        if (Inventory == null) Inventory = new InventoryData();
        FoodStack stack = Inventory.food.Find(f => f.id == id);
        if (stack == null)
        {
            stack = new FoodStack { id = id };
            Inventory.food.Add(stack);
        }
        stack.count = Mathf.Max(0, stack.count + amount);
    }

    // Shop: takes the coins and adds one snack. Returns false if there aren't enough coins.
    public bool BuyFood(string id, int price)
    {
        if (Buddy == null) Buddy = new BuddyStateData();
        if (Buddy.coins < price) return false;

        Buddy.coins -= price;
        AddFood(id, 1);
        Debug.Log("CloudSave: bought " + id + " for " + price + " coins (" + Buddy.coins + " left)");

        Changed?.Invoke();
        SaveBuddy();
        SaveInventory();
        LogPurchase(new PurchaseData { itemId = id, price = price, coinsLeft = Buddy.coins });
        return true;
    }

    // A gift from the admin website (GiftInbox): coins or snacks.
    // Returns what was given, e.g. "+20 coins", or null if the gift isn't valid.
    public string ReceiveGift(string type, string item, int amount)
    {
        if (amount <= 0 || amount > 500) return null;
        if (Buddy == null) Buddy = new BuddyStateData();

        string line;
        if (type == "food" && !string.IsNullOrEmpty(item))
        {
            AddFood(item, amount);
            line = "+" + amount + " " + item;
            SaveInventory();
        }
        else
        {
            Buddy.coins += amount;
            line = "+" + amount + " coins";
        }
        Debug.Log("CloudSave: gift received - " + line);

        Changed?.Invoke();
        SaveBuddy();
        return line;
    }

    // ---------- Admin edits from the website (GiftInbox applies them) ----------
    // Each Set... changes the save in memory only; call SaveAdminEdits() once afterwards.

    public void AdminSetCoins(int coins)
    {
        if (Buddy == null) Buddy = new BuddyStateData();
        Buddy.coins = Mathf.Clamp(coins, 0, 99999);
    }

    public void AdminSetStylePoints(int stylePoints)
    {
        if (Buddy == null) Buddy = new BuddyStateData();
        Buddy.stylePoints = Mathf.Clamp(stylePoints, 0, 99999);
        Buddy.level = LevelFor(Buddy.stylePoints);
    }

    // stat: hunger, happiness, comfort, confidence or freshness (0-100)
    public bool AdminSetStat(string stat, float value)
    {
        if (Buddy == null) Buddy = new BuddyStateData();
        value = Mathf.Clamp(value, 0f, 100f);
        switch (stat)
        {
            case "hunger": Buddy.hunger = value; return true;
            case "happiness": Buddy.happiness = value; return true;
            case "comfort": Buddy.comfort = value; return true;
            case "confidence": Buddy.confidence = value; return true;
            case "freshness": Buddy.freshness = value; return true;
        }
        return false;
    }

    public void AdminSetFood(string id, int count)
    {
        if (string.IsNullOrEmpty(id)) return;
        AddFood(id, Mathf.Clamp(count, 0, 999) - FoodCount(id));
    }

    public void AdminSetDay(int day)
    {
        if (Week == null) Week = NewWeek();
        Week.day = Mathf.Clamp(day, 1, 5);
        Week.occasionId = null;
        Week.rerolls = 0;
    }

    // A fresh Style Week from Day 1 (the old one is not kept)
    public void AdminResetWeek()
    {
        Week = NewWeek();
    }

    // A new snapped-style piece of clothing, e.g. a red Hoodie.
    // Returns its display name, or null if the template doesn't exist.
    public string AdminAddClothing(string template, string colorHex, string name, string tags)
    {
        for (int i = 0; i < Garments.GetLength(0); i++)
        {
            if (Garments[i, 0] != template) continue;
            if (string.IsNullOrEmpty(colorHex) || !colorHex.StartsWith("#")) colorHex = "#" + colorHex;
            if (!ColorUtility.TryParseHtmlString(colorHex, out _)) colorHex = Garments[i, 3];
            var item = new WardrobeItemData
            {
                name = string.IsNullOrWhiteSpace(name) ? Garments[i, 1] : name.Trim(),
                slot = Garments[i, 2],
                template = template,
                colorHex = colorHex.ToUpperInvariant(),
                fabric = "Cotton",
                pattern = "Plain",
                tags = new List<string>((string.IsNullOrWhiteSpace(tags) ? Garments[i, 4] : tags).Split(',')).ConvertAll(t => t.Trim()).FindAll(t => t.Length > 0),
            };
            _ = AddSnappedItem(item);
            return item.name;
        }
        return null;
    }

    // Removes a snapped piece (the 9 starter pieces can't be removed). Returns its name.
    public string AdminRemoveClothing(string itemId)
    {
        WardrobeItemData item = GetItem(itemId);
        if (item == null || !item.colourCaptured || item.itemId == item.template) return null;
        wardrobe.Remove(itemId);
        if (CanSave() && !itemId.StartsWith("local_")) _ = DeleteItemQuietly(itemId);
        return item.name;
    }

    private async Task DeleteItemQuietly(string itemId)
    {
        try
        {
            await data.DeleteWardrobeItemAsync(itemId);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not delete item - " + e.Message);
        }
    }

    // Saves everything an admin edit may have touched and refreshes the screens
    public void SaveAdminEdits()
    {
        Changed?.Invoke();
        SaveBuddy();
        SaveInventory();
        SaveWeek();
    }

    // Feed: uses one snack and fills hunger and happiness. Returns false if none are left.
    public bool Feed(string id, float hunger, float happiness)
    {
        if (FoodCount(id) <= 0) return false;
        if (Buddy == null) Buddy = new BuddyStateData();

        AddFood(id, -1);
        Buddy.hunger = Mathf.Min(100f, Buddy.hunger + hunger);
        Buddy.happiness = Mathf.Min(100f, Buddy.happiness + happiness);
        Debug.Log("CloudSave: fed " + id + " - hunger " + Buddy.hunger + ", " + FoodCount(id) + " left");

        Changed?.Invoke();
        SaveBuddy();
        SaveInventory();
        return true;
    }

    // Hunger slowly drops while playing (BuddyShop calls this every few seconds)
    public void DropHunger(float hours)
    {
        if (Buddy == null) return;
        Buddy.hunger = Mathf.Max(0f, Buddy.hunger - hours * HungerPerHour);
        Changed?.Invoke();
    }

    public async void SaveInventory()
    {
        if (!CanSave() || Inventory == null) return;
        try
        {
            await data.SaveInventoryAsync(Inventory);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not save inventory - " + e.Message);
        }
    }

    private async void LogPurchase(PurchaseData purchase)
    {
        if (!CanSave()) return;
        try
        {
            await data.LogPurchaseAsync(purchase);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not log purchase - " + e.Message);
        }
    }

    public void SaveDayStars(int stars)
    {
        if (Week == null) return;
        Week.dayStars.Add(stars);
        if (Week.dayEvents == null) Week.dayEvents = new List<string>();
        Week.dayEvents.Add(Week.occasionId ?? "");
    }

    // Ready: every garment the buddy is wearing gets timesWorn +1
    public async void RecordOutfit()
    {
        if (Week == null) Week = NewWeek();
        List<WardrobeItemData> changed = new List<WardrobeItemData>();

        foreach (WardrobeItemData item in WornItems())
        {
            string id = item.itemId;
            item.timesWorn++;
            item.lastWornWeekId = Week.weekId;
            if (!Week.wornItemIds.Contains(id)) Week.wornItemIds.Add(id);
            changed.Add(item);
        }

        // Remember today's outfit for the lookbook on the Week Complete screen
        Week.dayOutfits.Add(string.Join(",", changed.ConvertAll(i => i.itemId)));

        Debug.Log("CloudSave: outfit worn - " + changed.Count + " item(s)");
        if (!CanSave()) return;
        try
        {
            foreach (WardrobeItemData item in changed)
            {
                await data.UpdateWardrobeItemAsync(item);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not save worn items - " + e.Message);
        }
    }

    // Loads the player's 9 garments, adding any that are missing
    private async Task<bool> LoadWardrobe(string userId, int generation)
    {
        wardrobe.Clear();
        List<WardrobeItemData> items = await data.LoadWardrobeAsync();
        if (!IsCurrentLoad(userId, generation)) return false;
        foreach (WardrobeItemData item in items)
        {
            wardrobe[item.itemId] = item;
        }

        for (int i = 0; i < Garments.GetLength(0); i++)
        {
            string id = Garments[i, 0];

            // Older saves customised the starter itself: keep that look as a
            // snapped piece and put the starter back to how it was
            if (wardrobe.TryGetValue(id, out WardrobeItemData old) && old.colourCaptured)
            {
                var moved = JsonUtility.FromJson<WardrobeItemData>(JsonUtility.ToJson(old));
                moved.loaded = true;
                moved.createdAtUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                await data.CreateWardrobeItemAsync(moved);
                if (!IsCurrentLoad(userId, generation)) return false;
                wardrobe[moved.itemId] = moved;
                wardrobe.Remove(id);
            }
            if (wardrobe.ContainsKey(id)) continue;

            var item = new WardrobeItemData
            {
                itemId = id, name = Garments[i, 1], slot = Garments[i, 2], template = id,
                colorHex = Garments[i, 3], fabric = "Cotton", pattern = "Plain",
                tags = new List<string>(Garments[i, 4].Split(',')), timesWorn = 0,
                createdAtUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            await data.UpdateWardrobeItemAsync(item);
            if (!IsCurrentLoad(userId, generation)) return false;
            wardrobe[id] = item;
        }
        return IsCurrentLoad(userId, generation);
    }

    // Next: remembers which day the player is on
    public void SetDay(int day)
    {
        if (Week == null) Week = NewWeek();
        Week.day = day;
        Week.occasionId = null;   // new day: the card waits for a fresh ROLL
        Week.rerolls = 0;
        SaveWeek();
        Changed?.Invoke();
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

    // Writes the blind-box pick into the profile (Mochi / Boba / Matcha).
    // BlindBox calls this as soon as the box opens.
    public async void SaveChosenBuddy(string name)
    {
        if (Profile == null || Profile.buddyName == name)
        {
            return;
        }

        Profile.buddyName = name;
        Changed?.Invoke();   // labels showing the buddy's name update straight away
        if (!CanSave()) return;
        try
        {
            await data.SaveProfileAsync(Profile);
        }
        catch (Exception e)
        {
            Debug.LogWarning("CloudSave: could not save buddy name - " + e.Message);
        }
    }

    // Log Out: forget this player and put the buddy scene back to how a new
    // player sees it (box closed, no clothes on, starter pieces on the cards)
    public void LogOut()
    {
        activeUserId = null;
        InvalidatePendingLoad();
        ClearPlayerState();
        if (FirebaseManager.Instance != null && FirebaseManager.Instance.IsSignedIn) FirebaseManager.Instance.SignOut();
        Debug.Log("CloudSave: logged out");
    }

    // Sends every garment on the buddy back to its hanger card
    private void TakeOffClothes()
    {
        foreach (XRSocketInteractor socket in FindObjectsByType<XRSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!socket.hasSelection || socket.interactionManager == null) continue;
            foreach (var garment in socket.interactablesSelected.ToArray())
            {
                socket.interactionManager.SelectCancel((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)socket, garment);
            }
        }
    }

    private bool CanSave()
    {
        var manager = FirebaseManager.Instance;
        return data != null && manager != null && manager.IsDatabaseReady && manager.IsSignedIn;
    }
}
