// Gen-AI generated code (Claude, Anthropic). References: REFERENCES.md
using System;
using System.Collections;
using System.Collections.Generic;
using Firebase.Database;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// The admin website writes gifts and edits into users/{uid}/inbox.
// While a player is logged in this listens there, applies each new entry
// once (coins, snacks, clothes, stats, week day), marks it claimed and
// pops up a short note so the player knows what changed.
public class GiftInbox : MonoBehaviour
{
    [Header("Pop-up")]
    [SerializeField]
    private GameObject popup;

    [SerializeField]
    private TextMeshProUGUI popupTitle;

    [SerializeField]
    private TextMeshProUGUI popupText;

    [SerializeField]
    private Image popupIcon;

    [SerializeField]
    private Sprite giftIcon;

    [SerializeField]
    private Sprite coinIcon;

    [SerializeField]
    private Sprite editIcon;

    [SerializeField]
    private float popupSeconds = 4f;

    [Header("Plays when something arrives (e.g. a buddy sound)")]
    [SerializeField]
    private UnityEvent onReceived;

    private static readonly string[] Stats = { "hunger", "happiness", "comfort", "confidence", "freshness" };

    private DatabaseReference inboxReference;
    private string listeningUserId;
    private readonly List<string> handled = new List<string>();
    private readonly Queue<Note> notes = new Queue<Note>();
    private Coroutine popupRoutine;

    private struct Note
    {
        public string title;
        public string text;
        public Sprite icon;
    }

    private void OnEnable()
    {
        if (popup != null) popup.SetActive(false);
        StartCoroutine(HookUpWhenReady());
    }

    private IEnumerator HookUpWhenReady()
    {
        while (CloudSave.Instance == null) yield return null;
        CloudSave.Instance.PlayerLoaded += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.PlayerLoaded -= Refresh;
        StopListening();
    }

    // Listen only while a player's save is fully loaded, so an edit can't be
    // applied and then overwritten by the save that is still loading
    private void Refresh()
    {
        FirebaseManager manager = FirebaseManager.Instance;
        bool ready = CloudSave.Instance != null && CloudSave.Instance.IsLoaded &&
                     manager != null && manager.IsSignedIn && manager.IsDatabaseReady;
        string userId = ready ? manager.UserId : null;
        if (userId == listeningUserId) return;

        StopListening();
        if (string.IsNullOrEmpty(userId)) return;

        listeningUserId = userId;
        inboxReference = manager.Database.GetReference("users").Child(userId).Child("inbox");
        inboxReference.ChildAdded += HandleEntryAdded;
    }

    private void StopListening()
    {
        if (inboxReference != null) inboxReference.ChildAdded -= HandleEntryAdded;
        inboxReference = null;
        listeningUserId = null;
        handled.Clear();
    }

    private void HandleEntryAdded(object sender, ChildChangedEventArgs args)
    {
        if (args.DatabaseError != null)
        {
            Debug.LogWarning("GiftInbox: " + args.DatabaseError.Message);
            return;
        }

        DataSnapshot entry = args.Snapshot;
        if (entry == null || !entry.Exists || handled.Contains(entry.Key)) return;
        if (entry.Child("claimed").Value is bool claimed && claimed) return;
        CloudSave save = CloudSave.Instance;
        if (save == null || !save.IsLoaded) return;

        handled.Add(entry.Key);
        // Mark it claimed first so it can never be applied twice
        entry.Reference.Child("claimed").SetValueAsync(true);

        string type = Text(entry, "type");
        Note note;
        switch (type)
        {
            case "coins":
            case "food":
                note = ApplyGift(save, entry, type);
                break;
            case "edit":
                note = ApplyEdit(save, entry);
                break;
            case "add_clothing":
                note = ApplyAddClothing(save, entry);
                break;
            case "remove_clothing":
                note = ApplyRemoveClothing(save, entry);
                break;
            default:
                Debug.LogWarning("GiftInbox: unknown entry type " + type);
                return;
        }
        if (string.IsNullOrEmpty(note.text)) return;

        string message = Text(entry, "message");
        if (!string.IsNullOrWhiteSpace(message)) note.text += "\n\"" + message.Trim() + "\"";
        Debug.Log("GiftInbox: " + note.title + " - " + note.text);

        notes.Enqueue(note);
        if (popupRoutine == null) popupRoutine = StartCoroutine(ShowPopups());
        onReceived?.Invoke();
    }

    // ---------- Each kind of entry ----------

    private Note ApplyGift(CloudSave save, DataSnapshot entry, string type)
    {
        string item = Text(entry, "item");
        int amount = (int)Number(entry, "amount", 0);
        string line = save.ReceiveGift(type, item, amount);
        Sprite icon = type == "food" ? FoodIcon(item) : coinIcon;
        return new Note { title = "A present for " + save.BuddyName + "!", text = line, icon = icon != null ? icon : giftIcon };
    }

    // Several changes at once, only the fields the admin filled in
    private Note ApplyEdit(CloudSave save, DataSnapshot entry)
    {
        List<string> changes = new List<string>();

        if (entry.HasChild("coins"))
        {
            save.AdminSetCoins((int)Number(entry, "coins", 0));
            changes.Add("Coins " + save.Buddy.coins);
        }
        if (entry.HasChild("stylePoints"))
        {
            save.AdminSetStylePoints((int)Number(entry, "stylePoints", 0));
            changes.Add("Style points " + save.Buddy.stylePoints + " (Lv " + save.Buddy.level + ")");
        }
        DataSnapshot stats = entry.Child("stats");
        foreach (string stat in Stats)
        {
            if (!stats.HasChild(stat)) continue;
            float value = (float)Number(stats, stat, 100);
            if (save.AdminSetStat(stat, value)) changes.Add(Capitalise(stat) + " " + Mathf.RoundToInt(value));
        }
        foreach (DataSnapshot food in entry.Child("food").Children)
        {
            int count = (int)ToNumber(food.Value, 0);
            save.AdminSetFood(food.Key, count);
            changes.Add(food.Key + " x" + count);
        }
        if (entry.Child("resetWeek").Value is bool reset && reset)
        {
            save.AdminResetWeek();
            changes.Add("New Style Week");
        }
        if (entry.HasChild("day"))
        {
            int day = Mathf.Clamp((int)Number(entry, "day", 1), 1, 5);
            save.AdminSetDay(day);
            changes.Add("Day " + day);
        }

        if (changes.Count == 0) return new Note();
        save.SaveAdminEdits();
        return new Note { title = "Your save was updated", text = string.Join(", ", changes), icon = editIcon != null ? editIcon : giftIcon };
    }

    private Note ApplyAddClothing(CloudSave save, DataSnapshot entry)
    {
        string name = save.AdminAddClothing(Text(entry, "template"), Text(entry, "colorHex"), Text(entry, "name"), Text(entry, "tags"));
        if (name == null) return new Note();
        return new Note { title = "New clothes for " + save.BuddyName + "!", text = name + " is in the wardrobe", icon = giftIcon };
    }

    private Note ApplyRemoveClothing(CloudSave save, DataSnapshot entry)
    {
        string name = save.AdminRemoveClothing(Text(entry, "itemId"));
        if (name == null) return new Note();
        save.SaveAdminEdits();
        return new Note { title = "Your save was updated", text = name + " was taken out of the wardrobe", icon = editIcon != null ? editIcon : giftIcon };
    }

    // ---------- Helpers ----------

    private static string Text(DataSnapshot snapshot, string key)
    {
        return snapshot.Child(key).Value as string;
    }

    private static double Number(DataSnapshot snapshot, string key, double fallback)
    {
        return ToNumber(snapshot.Child(key).Value, fallback);
    }

    // Firebase gives numbers back as long or double
    private static double ToNumber(object value, double fallback)
    {
        if (value == null) return fallback;
        try
        {
            return Convert.ToDouble(value);
        }
        catch (Exception)
        {
            return fallback;
        }
    }

    private static string Capitalise(string word)
    {
        return string.IsNullOrEmpty(word) ? word : char.ToUpperInvariant(word[0]) + word.Substring(1);
    }

    // The shop already knows each snack's icon
    private Sprite FoodIcon(string id)
    {
        BuddyShop shop = FindFirstObjectByType<BuddyShop>(FindObjectsInactive.Include);
        return shop != null ? shop.IconFor(id) : null;
    }

    private IEnumerator ShowPopups()
    {
        while (notes.Count > 0)
        {
            Note note = notes.Dequeue();
            if (popup != null)
            {
                if (popupTitle != null) popupTitle.text = note.title;
                if (popupText != null) popupText.text = note.text;
                if (popupIcon != null)
                {
                    popupIcon.gameObject.SetActive(note.icon != null);
                    popupIcon.sprite = note.icon;
                }
                popup.SetActive(true);
            }
            yield return new WaitForSeconds(popupSeconds);
            if (popup != null) popup.SetActive(false);
            yield return new WaitForSeconds(0.25f);
        }
        popupRoutine = null;
    }

    // ---------- Testing without the website ----------
    // Puts an entry in your own inbox, the same way the admin website does.
    public void SendTestEntry(string json)
    {
        FirebaseManager manager = FirebaseManager.Instance;
        if (manager == null || !manager.IsSignedIn || !manager.IsDatabaseReady) return;
        manager.Database.GetReference("users").Child(manager.UserId).Child("inbox").Push().SetRawJsonValueAsync(json);
    }

    // Right-click the component in Play mode > Send test gift
    [ContextMenu("Send test gift")]
    private void SendTestGift()
    {
        SendTestEntry("{\"type\":\"coins\",\"item\":\"coins\",\"amount\":20,\"message\":\"Test gift\",\"from\":\"Wardrobe team\",\"sentAtUtcMs\":" +
                      DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + ",\"claimed\":false}");
    }

    // Close button on the pop-up
    public void ClosePopup()
    {
        if (popupRoutine != null) StopCoroutine(popupRoutine);
        popupRoutine = null;
        if (popup != null) popup.SetActive(false);
        if (notes.Count > 0) popupRoutine = StartCoroutine(ShowPopups());
    }
}
