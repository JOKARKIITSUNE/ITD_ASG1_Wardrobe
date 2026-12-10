// Gen-AI-assisted code (Claude, Anthropic), adapted from these references:
// - Filling a ScrollRect by instantiating a UI prefab into its Content
//   (Unity Discussions) https://discussions.unity.com/t/code-that-adds-an-object-to-the-scroll-rect-during-runtime/655612
//   and the UGUI Scroll View tutorial https://hisimpson1.github.io/unity/tutorial06.html
// - Instantiate(original, parent) keeps UI scale correct (Unity Scripting API)
//   https://docs.unity3d.com/ScriptReference/Object.Instantiate.html
//
// The Wardrobe tab: every piece the player snapped, by category. Tapping a
// piece puts it on / takes it off its hanger card (max 3 per category).
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WardrobeScreen : MonoBehaviour
{
    [Serializable]
    public class Section
    {
        public string slot;          // Top, Outer, Bottom, Shoes
        public string title;         // "Tops"
        public TMP_Text header;
        public RectTransform content; // ScrollRect content (has a HorizontalLayoutGroup)
        public GameObject emptyText;
    }

    [Serializable]
    public class Template
    {
        public string id;            // Tee, Jeans ...
        public Texture pixelArt;     // Tex_<id>_16
    }

    [SerializeField] private Section[] sections;
    [SerializeField] private Template[] templates;
    [SerializeField] private GameObject tilePrefab;  // Button + "Art" RawImage + "Name" text + "OnCard" badge
    [SerializeField] private TMP_Text message;

    [SerializeField] private Color onCardColour = new Color32(0xFF, 0xE2, 0xDD, 0xFF);
    [SerializeField] private Color offCardColour = Color.white;

    private void OnEnable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed += Rebuild;
        if (message != null) message.text = "Tap a piece to put it on its hanger card (max " + CloudSave.MaxLoadedPerCategory + ").";
        Rebuild();
    }

    private void OnDisable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed -= Rebuild;
    }

    private void Rebuild()
    {
        if (CloudSave.Instance == null) return;
        foreach (Section section in sections)
        {
            foreach (Transform old in section.content) Destroy(old.gameObject);

            List<WardrobeItemData> items = CloudSave.Instance.SnappedItems(section.slot);
            int loaded = items.FindAll(i => i.loaded).Count;
            section.header.text = section.title + "  <color=#7A7290>" + loaded + "/" + CloudSave.MaxLoadedPerCategory + " on card</color>";
            if (section.emptyText != null) section.emptyText.SetActive(items.Count == 0);

            foreach (WardrobeItemData item in items) AddTile(section, item);
            LayoutRebuilder.ForceRebuildLayoutImmediate(section.content);
        }
    }

    private void AddTile(Section section, WardrobeItemData item)
    {
        GameObject tile = Instantiate(tilePrefab, section.content);
        tile.GetComponent<Image>().color = item.loaded ? onCardColour : offCardColour;
        tile.transform.Find("Name").GetComponent<TMP_Text>().text = item.name;
        tile.transform.Find("OnCard").gameObject.SetActive(item.loaded);

        Template t = Array.Find(templates, x => x.id == item.template);
        if (t != null && t.pixelArt != null && ColorUtility.TryParseHtmlString(item.colorHex, out Color colour))
            tile.transform.Find("Art").GetComponent<RawImage>().texture = GarmentColour.Art(t.pixelArt, colour, item.fabric);

        tile.GetComponent<Button>().onClick.AddListener(() => Toggle(section, item));
    }

    private void Toggle(Section section, WardrobeItemData item)
    {
        if (!CloudSave.Instance.SetLoaded(item, !item.loaded) && message != null)
            message.text = section.title + " card is full - tap a piece on it to take it off first.";
    }
}
