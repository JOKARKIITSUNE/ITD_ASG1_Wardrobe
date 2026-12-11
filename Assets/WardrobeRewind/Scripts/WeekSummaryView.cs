// Gen-AI-assisted code (Claude, Anthropic): fills in the Week Complete screen with the
// week the player actually had. WeekProgress calls Show() after Friday.
// - Ribbon: Gold / Silver / Bronze from the average stars
// - Lookbook: each day's top and bottom, in the colours of the pieces worn
// - Stats: how many of their own pieces were re-worn this week
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


public class WeekSummaryView : MonoBehaviour
{
    [System.Serializable]
    public class DayTile
    {
        public GameObject top;
        public Image topTint;
        public Image topDetail;
        public GameObject bottom;
        public Image bottomTint;
        public Image bottomDetail;
    }

    // Pixel-art pieces used in the lookbook (tint layer + white detail layer)
    [System.Serializable]
    public class GarmentSprite
    {
        public string template;
        public Sprite tint;
        public Sprite detail;
    }

    [Header("Ribbon")]
    [SerializeField]
    private TMP_Text ribbonLabel;

    [SerializeField]
    private Image glow;

    [SerializeField]
    private Image trophy;

    [Header("Lookbook")]
    [SerializeField]
    private TMP_Text outfitCountText;

    [SerializeField]
    private DayTile[] days;

    [SerializeField]
    private GarmentSprite[] garmentSprites;

    [Header("Stats")]
    [SerializeField]
    private TMP_Text reWornValue;

    [SerializeField]
    private TMP_Text reWornLabel;

    [Header("Look")]
    [SerializeField]
    private Color goldGlow = new Color(1f, 0.906f, 0.659f);

    [SerializeField]
    private Color silverGlow = new Color(0.89f, 0.9f, 0.93f);

    [SerializeField]
    private Color bronzeGlow = new Color(0.965f, 0.824f, 0.69f);

    [SerializeField]
    private Color silverTrophy = new Color(0.78f, 0.8f, 0.85f);

    [SerializeField]
    private Color bronzeTrophy = new Color(0.86f, 0.6f, 0.42f);

    public void Show(StyleWeekData week)
    {
        if (week == null) return;

        // Ribbon from the average stars (3 = perfect week)
        float average = 0f;
        foreach (int s in week.dayStars) average += s;
        average = week.dayStars.Count > 0 ? average / week.dayStars.Count : 0f;

        string ribbon = "BRONZE RIBBON";
        Color glowColour = bronzeGlow;
        Color trophyColour = bronzeTrophy;
        if (average >= 2.5f)
        {
            ribbon = "GOLD RIBBON";
            glowColour = goldGlow;
            trophyColour = Color.white;
        }
        else if (average >= 1.75f)
        {
            ribbon = "SILVER RIBBON";
            glowColour = silverGlow;
            trophyColour = silverTrophy;
        }
        if (ribbonLabel != null) ribbonLabel.text = ribbon;
        if (glow != null) glow.color = glowColour;
        if (trophy != null) trophy.color = trophyColour;

        int outfits = week.dayOutfits.Count;
        if (outfitCountText != null) outfitCountText.text = outfits + (outfits == 1 ? " outfit" : " outfits");

        // Lookbook: one tile per day
        for (int i = 0; i < days.Length; i++)
        {
            List<WardrobeItemData> worn = i < week.dayOutfits.Count ? ItemsFrom(week.dayOutfits[i]) : new List<WardrobeItemData>();
            WardrobeItemData top = Find(worn, "Top") ?? Find(worn, "Outer");
            WardrobeItemData bottom = Find(worn, "Bottom");
            ShowPiece(days[i].top, days[i].topTint, days[i].topDetail, top, "LongSleeve");
            ShowPiece(days[i].bottom, days[i].bottomTint, days[i].bottomDetail, bottom, "Jeans");
        }

        // Different pieces of the player's own clothes worn this week
        int reWorn = week.wornItemIds.Count;
        if (reWornValue != null) reWornValue.text = reWorn.ToString();
        if (reWornLabel != null) reWornLabel.text = reWorn == 1 ? "own piece re-worn" : "own pieces re-worn";
    }

    private List<WardrobeItemData> ItemsFrom(string ids)
    {
        var items = new List<WardrobeItemData>();
        if (string.IsNullOrEmpty(ids) || CloudSave.Instance == null) return items;
        foreach (string id in ids.Split(','))
        {
            WardrobeItemData item = CloudSave.Instance.GetItem(id);
            if (item != null) items.Add(item);
        }
        return items;
    }

    private WardrobeItemData Find(List<WardrobeItemData> items, string slot)
    {
        return items.Find(i => i.slot == slot);
    }

    // Shows the piece in its own colour, or hides that half of the tile
    private void ShowPiece(GameObject root, Image tint, Image detail, WardrobeItemData item, string fallback)
    {
        if (root == null) return;
        root.SetActive(item != null);
        if (item == null) return;

        GarmentSprite art = Sprites(item.template) ?? Sprites(fallback);
        if (art != null)
        {
            tint.sprite = art.tint;
            detail.sprite = art.detail;
        }
        if (ColorUtility.TryParseHtmlString(item.colorHex, out Color colour)) tint.color = colour;
    }

    private GarmentSprite Sprites(string template)
    {
        foreach (GarmentSprite g in garmentSprites)
        {
            if (g.template == template) return g;
        }
        return null;
    }
}
