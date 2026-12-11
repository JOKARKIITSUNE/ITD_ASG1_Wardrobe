// Gen-AI code (Claude, Anthropic): the Snack Shop and "Mochi's Snacks" (Feed)
// sheets from the Figma mockups (18 Snack Shop, 19/19b/19c Feed).
// - Shop: buy snacks with coins (coins never buy clothes).
// - Feed: shows the snacks you own (e.g. Strawberry x5). Tap one, then Feed:
//   the buddy eats it (BuddyCare hops + says a line), hunger and happiness go up.
// - Hunger slowly drops while playing (and while away, see CloudSave).
// All buttons are wired in the Inspector (OnClick -> Buy / Select / FeedSelected ...).
// Data and saving live in CloudSave (users/{uid}/buddy, /inventory, /purchases).
//
// References:
// - Coddy, "Shop and Inventory" (shop button per item, coins + saved inventory)
//   https://coddy.tech/learn/unity/building_real_games/shop_and_inventory
// - StackSkills, "Create a Virtual Pet Game with Unity and C#" (needs bars, food shop,
//   food restores a stat) https://stackskills.com/courses/627805
// - Unity Manual: Button OnClick events and CanvasGroup (fading empty snacks)
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


public class BuddyShop : MonoBehaviour
{
    public static BuddyShop Instance { get; private set; }

    // A snack was eaten (BuddyCare on the Home card listens and plays the eat reaction)
    public static event Action<string> Fed;

    [Serializable]
    public class Food
    {
        public string id = "Strawberry";
        public int price = 8;
        public int hunger = 15;
        public int happiness = 5;
        public Sprite icon;
        public string eatLine = "Yum! Thank you!";
    }

    // One card in the Snack Shop
    [Serializable]
    public class ShopCard
    {
        public GameObject ownedBadge;
        public TextMeshProUGUI ownedText;
        public Image buyButton;
        public TextMeshProUGUI priceText;
        public Image coinIcon;
    }

    // One tile in Mochi's Snacks
    [Serializable]
    public class FeedTile
    {
        public CanvasGroup group;
        public Image countBadge;
        public TextMeshProUGUI countText;
        public GameObject selectedRing;
    }

    [SerializeField]
    private Food[] foods;

    [Header("Snack Shop")]
    [SerializeField]
    private GameObject shopScreen;

    [SerializeField]
    private TextMeshProUGUI shopCoinsText;

    [SerializeField]
    private ShopCard[] shopCards;

    [Header("Mochi's Snacks (Feed)")]
    [SerializeField]
    private GameObject feedScreen;

    [SerializeField]
    private TextMeshProUGUI feedCoinsText;

    [SerializeField]
    private TextMeshProUGUI feedSubtitle;

    [SerializeField]
    private FeedTile[] feedTiles;

    [SerializeField]
    private RectTransform hungerFill;

    [SerializeField]
    private TextMeshProUGUI hungerText;

    [SerializeField]
    private RectTransform happinessFill;

    [SerializeField]
    private TextMeshProUGUI happinessText;

    [SerializeField]
    private TextMeshProUGUI selectedInfo;

    [SerializeField]
    private Image feedButton;

    [SerializeField]
    private Image feedButtonIcon;

    [SerializeField]
    private TextMeshProUGUI feedButtonText;

    [Header("Toast")]
    [SerializeField]
    private GameObject toast;

    [SerializeField]
    private TextMeshProUGUI toastText;

    [SerializeField]
    private Image toastIcon;

    [SerializeField]
    private float toastSeconds = 2.5f;

    [Header("Look")]
    [SerializeField]
    private Color buttonColour = new Color32(0xFF, 0x6B, 0x5B, 0xFF);

    [SerializeField]
    private Color disabledColour = new Color32(0xEA, 0xDF, 0xD3, 0xFF);

    [SerializeField]
    private Color badgeColour = new Color32(0x2B, 0x23, 0x40, 0xFF);

    [SerializeField]
    private Color emptyBadgeColour = new Color32(0xA8, 0x9F, 0xB8, 0xFF);

    [SerializeField]
    private Color whiteText = Color.white;

    [SerializeField]
    private Color greyText = new Color32(0x7A, 0x72, 0x90, 0xFF);

    [Header("Timing")]
    [SerializeField]
    private float munchSeconds = 1.5f;

    // How often hunger is lowered while playing
    [SerializeField]
    private float hungerTickSeconds = 10f;

    private int selected = -1;
    private bool munching;
    private float hungerTimer;
    private Coroutine toastRoutine;
    private bool listening;

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        Listen();
    }

    private void Start()
    {
        Listen();
        Refresh();
    }

    private void OnDisable()
    {
        if (listening && CloudSave.Instance != null) CloudSave.Instance.Changed -= Refresh;
        listening = false;
    }

    private void Listen()
    {
        if (listening || CloudSave.Instance == null) return;
        CloudSave.Instance.Changed += Refresh;
        listening = true;
    }

    private void Update()
    {
        hungerTimer += Time.deltaTime;
        if (hungerTimer >= hungerTickSeconds)
        {
            hungerTimer = 0f;
            if (CloudSave.Instance != null) CloudSave.Instance.DropHunger(hungerTickSeconds / 3600f);
        }
    }

    // ---------- Opening and closing (Inspector OnClick) ----------

    public void OpenFeed()
    {
        if (shopScreen != null) shopScreen.SetActive(false);
        if (feedScreen != null) feedScreen.SetActive(true);
        if (selected < 0 || Count(selected) == 0) selected = FirstOwned();
        Refresh();
    }

    public void OpenShop()
    {
        if (feedScreen != null) feedScreen.SetActive(false);
        if (shopScreen != null) shopScreen.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        if (feedScreen != null) feedScreen.SetActive(false);
        if (shopScreen != null) shopScreen.SetActive(false);
    }

    // ---------- Shop ----------

    // Buy button on shop card i
    public void Buy(int i)
    {
        if (i < 0 || i >= foods.Length || CloudSave.Instance == null) return;
        Food food = foods[i];

        if (CloudSave.Instance.BuyFood(food.id, food.price))
        {
            AudioManager.PlaySound("coins");
            ShowToast("Bought a " + food.id + "! (x" + Count(i) + ")", food.icon);
            if (selected < 0) selected = i;
        }
        else
        {
            AudioManager.PlaySound("nope");
            ShowToast("Not enough coins - dress " + BuddyName() + " for an occasion to earn more!", null);
        }
    }

    // ---------- Feed ----------

    // Tap on snack tile i
    public void Select(int i)
    {
        if (munching || i < 0 || i >= foods.Length || Count(i) == 0) return;
        selected = i;
        Refresh();
    }

    // The big Feed button
    public void FeedSelected()
    {
        if (munching || selected < 0 || CloudSave.Instance == null) return;
        Food food = foods[selected];
        if (!CloudSave.Instance.Feed(food.id, food.hunger, food.happiness)) return;

        Fed?.Invoke(food.eatLine);
        // chomp, chomp, then a happy squeak
        AudioManager.PlaySound("chomp");
        AudioManager.PlaySound("chomp", 0.45f);
        AudioManager.PlaySound("buddyHappy", 1.0f);
        StartCoroutine(Munch());
    }

    // "Munching..." for a moment so the same snack isn't fed twice by accident
    private IEnumerator Munch()
    {
        munching = true;
        Refresh();
        yield return new WaitForSeconds(munchSeconds);
        munching = false;
        if (Count(selected) == 0) selected = FirstOwned();
        Refresh();
    }

    // ---------- Showing it all ----------

    private void Refresh()
    {
        CloudSave save = CloudSave.Instance;
        int coins = save != null && save.Buddy != null ? save.Buddy.coins : 0;
        if (shopCoinsText != null) shopCoinsText.text = coins.ToString();
        if (feedCoinsText != null) feedCoinsText.text = coins.ToString();

        // Snack Shop cards
        for (int i = 0; i < shopCards.Length && i < foods.Length; i++)
        {
            ShopCard card = shopCards[i];
            int owned = Count(i);
            bool canBuy = coins >= foods[i].price;
            if (card.ownedBadge != null) card.ownedBadge.SetActive(owned > 0);
            if (card.ownedText != null) card.ownedText.text = "x" + owned;
            if (card.priceText != null)
            {
                card.priceText.text = foods[i].price.ToString();
                card.priceText.color = canBuy ? whiteText : greyText;
            }
            if (card.buyButton != null)
            {
                card.buyButton.color = canBuy ? buttonColour : disabledColour;
                SetShadow(card.buyButton, canBuy);
            }
            if (card.coinIcon != null) card.coinIcon.color = new Color(1f, 1f, 1f, canBuy ? 1f : 0.5f);
        }

        // Mochi's Snacks tiles
        int total = 0;
        for (int i = 0; i < feedTiles.Length && i < foods.Length; i++)
        {
            FeedTile tile = feedTiles[i];
            int owned = Count(i);
            total += owned;
            if (tile.group != null) tile.group.alpha = owned > 0 ? 1f : 0.45f;
            if (tile.countText != null) tile.countText.text = "x" + owned;
            if (tile.countBadge != null) tile.countBadge.color = owned > 0 ? badgeColour : emptyBadgeColour;
            if (tile.selectedRing != null) tile.selectedRing.SetActive(i == selected && owned > 0);
        }
        if (feedSubtitle != null) feedSubtitle.text = total + (total == 1 ? " snack" : " snacks") + " - tap one, then feed";

        // Needs bars
        float hunger = save != null && save.Buddy != null ? save.Buddy.hunger : 100f;
        float happy = save != null && save.Buddy != null ? save.Buddy.happiness : 100f;
        SetBar(hungerFill, hungerText, hunger);
        SetBar(happinessFill, happinessText, happy);

        // Feed button follows the pick
        bool hasPick = selected >= 0 && selected < foods.Length && Count(selected) > 0;
        if (selectedInfo != null)
        {
            if (munching && selected >= 0) selectedInfo.text = BuddyName() + " ate a " + foods[selected].id + "!";
            else if (hasPick) selectedInfo.text = foods[selected].id + ":  Hunger +" + foods[selected].hunger + "   Happy +" + foods[selected].happiness;
            else selectedInfo.text = "No snacks left - buy some in the Shop!";
        }
        if (feedButtonText != null)
        {
            feedButtonText.text = munching ? "Munching..." : hasPick ? "Feed " + foods[selected].id : "No snacks";
            feedButtonText.color = munching || !hasPick ? greyText : whiteText;
        }
        if (feedButton != null)
        {
            feedButton.color = munching || !hasPick ? disabledColour : buttonColour;
            SetShadow(feedButton, !munching && hasPick);
        }
        if (feedButtonIcon != null)
        {
            feedButtonIcon.gameObject.SetActive(selected >= 0);
            if (selected >= 0) feedButtonIcon.sprite = foods[selected].icon;
            feedButtonIcon.color = new Color(1f, 1f, 1f, munching || !hasPick ? 0.6f : 1f);
        }
    }

    // The coral "pressable" edge under a button only shows when it can be pressed
    private void SetShadow(Image button, bool on)
    {
        Shadow edge = button.GetComponent<Shadow>();
        if (edge != null) edge.enabled = on;
    }

    private void SetBar(RectTransform fill, TextMeshProUGUI label, float value)
    {
        if (fill != null) fill.anchorMax = new Vector2(Mathf.Clamp01(value / 100f), 1f);
        if (label != null) label.text = Mathf.RoundToInt(value) + "%";
    }

    private int Count(int i)
    {
        if (i < 0 || i >= foods.Length || CloudSave.Instance == null) return 0;
        return CloudSave.Instance.FoodCount(foods[i].id);
    }

    private int FirstOwned()
    {
        for (int i = 0; i < foods.Length; i++)
        {
            if (Count(i) > 0) return i;
        }
        return -1;
    }

    private string BuddyName()
    {
        return CloudSave.Instance != null ? CloudSave.Instance.BuddyName : "Your buddy";
    }

    private void ShowToast(string message, Sprite icon)
    {
        if (toast == null) return;
        if (toastText != null) toastText.text = message;
        if (toastIcon != null)
        {
            toastIcon.gameObject.SetActive(icon != null);
            toastIcon.sprite = icon;
        }
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(HideToast());
    }

    private IEnumerator HideToast()
    {
        toast.SetActive(true);
        yield return new WaitForSeconds(toastSeconds);
        toast.SetActive(false);
    }
}
