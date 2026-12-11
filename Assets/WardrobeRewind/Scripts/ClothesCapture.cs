// Gen-AI-assisted code (Claude, Anthropic), adapted from these references:
// - ScreenCapture.CaptureScreenshotAsTexture (Unity Scripting API): wait for
//   WaitForEndOfFrame before reading the screen
//   https://docs.unity3d.com/ScriptReference/ScreenCapture.CaptureScreenshotAsTexture.html
// - Texture2D.ReadPixels (Unity Scripting API): read a Rect of the screen
//   https://docs.unity3d.com/ScriptReference/Texture2D.ReadPixels.html
// - NativeGallery README "TakeScreenshotAndSave" example (yasirkula, MIT):
//   coroutine -> WaitForEndOfFrame -> ReadPixels https://github.com/yasirkula/UnityNativeGallery
// - Nearest colour by Euclidean RGB distance (CodeProject)
//   https://www.codeproject.com/Tips/1046574/OctTree-Based-Nearest-Color-Search
//
// Figma 09 "Capture Your Clothes" + 10 "Edit & Save Item". Reads the colour
// inside the capture box, snaps it to the 8-bit palette, and lets the player
// pick the garment, fabric, tags and name before saving it to the wardrobe.
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ClothesCapture : MonoBehaviour
{
    [Serializable]
    public class Garment
    {
        public string id;          // Tee, LongSleeve ... (same as Garment_<id>)
        public string label;       // shown in the default name, e.g. "tee"
        public string slot;
        public Texture pixelArt;   // Tex_<id>_16, recoloured for the preview
        public Image tile;         // its button on the Edit screen
    }

    [Serializable]
    public class PaletteColour
    {
        public string name;
        public Color colour;
    }

    [Header("Capture screen (Figma 09)")]
    [SerializeField] private GameObject captureScreen;
    [SerializeField] private RectTransform captureBox;
    [SerializeField] private Image detectedDot;
    [SerializeField] private TMP_Text detectedText;
    [SerializeField] private float secondsBetweenReads = 0.25f;

    [Header("Edit screen (Figma 10)")]
    [SerializeField] private RawImage preview;
    [SerializeField] private Image[] swatches;          // detected colour + 3 closest
    [SerializeField] private Image[] paletteTiles;      // the full palette (Adjust)
    [SerializeField] private Image[] fabricChips;
    [SerializeField] private Image[] tagChips;
    [SerializeField] private TMP_InputField nameInput;

    [Header("After saving")]
    [SerializeField] private GameObject toast;
    [SerializeField] private TMP_Text toastText;

    [Header("Data")]
    [SerializeField] private Garment[] garments;
    [SerializeField] private PaletteColour[] palette;
    [SerializeField] private string[] fabrics = { "Cotton", "Denim", "Knit", "Leather" };
    [SerializeField] private string[] tags = { "Casual", "Formal", "Light", "Warm", "Sporty" };

    [Header("Look")]
    [SerializeField] private Color chipOn = new Color32(0x2B, 0x23, 0x40, 0xFF);
    [SerializeField] private Color chipOff = Color.white;
    [SerializeField] private Color tileOn = new Color32(0xFF, 0xE2, 0xDD, 0xFF);

    private Texture2D readTexture;
    private int detected;            // palette index read from the camera
    private int colourIndex;         // palette index chosen on the Edit screen
    private int garmentIndex;
    private int fabricIndex;
    private readonly HashSet<string> chosenTags = new HashSet<string>();
    private bool nameTyped;
    private Texture2D previewTexture;

    private void Start()
    {
        if (nameInput != null) nameInput.onValueChanged.AddListener(_ => nameTyped = true);
        StartCoroutine(ReadBoxColour());
    }

    // ---------- Capture screen ----------

    // Every few frames, after the frame has finished drawing, read the box
    private IEnumerator ReadBoxColour()
    {
        WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();
        while (true)
        {
            yield return endOfFrame;
            if (captureScreen != null && captureScreen.activeInHierarchy)
            {
                detected = Nearest(AverageColourInBox(), 1)[0];
                ShowDetected();
            }
            yield return new WaitForSeconds(secondsBetweenReads);
        }
    }

    // Average colour of the middle of the box (Screen Space Overlay: corners = screen pixels)
    private Color AverageColourInBox()
    {
        Vector3[] corners = new Vector3[4];
        captureBox.GetWorldCorners(corners);
        Rect box = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);

        // Use the middle 60% so the corner brackets and edges aren't counted
        float w = box.width * 0.6f, h = box.height * 0.6f;
        Rect read = new Rect(box.center.x - w / 2f, box.center.y - h / 2f, w, h);
        read.xMin = Mathf.Max(0, read.xMin); read.yMin = Mathf.Max(0, read.yMin);
        read.xMax = Mathf.Min(Screen.width, read.xMax); read.yMax = Mathf.Min(Screen.height, read.yMax);

        int rw = Mathf.Max(1, (int)read.width), rh = Mathf.Max(1, (int)read.height);
        if (readTexture == null || readTexture.width != rw || readTexture.height != rh)
        {
            if (readTexture != null) Destroy(readTexture);
            readTexture = new Texture2D(rw, rh, TextureFormat.RGB24, false);
        }
        readTexture.ReadPixels(new Rect(read.x, read.y, rw, rh), 0, 0);

        // Averaging smooths out fabric texture and shadows
        long r = 0, g = 0, b = 0;
        Color32[] pixels = readTexture.GetPixels32();
        foreach (Color32 p in pixels) { r += p.r; g += p.g; b += p.b; }
        int n = Mathf.Max(1, pixels.Length);
        return new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
    }

    private void ShowDetected()
    {
        PaletteColour c = palette[detected];
        if (detectedDot != null) detectedDot.color = c.colour;
        if (detectedText != null) detectedText.text = c.name + " · #" + ColorUtility.ToHtmlStringRGB(c.colour);
    }

    // Shutter: keep the detected colour and open the Edit screen
    public void TakeCapture()
    {
        AudioManager.PlaySound("shutter");
        OpenEdit(detected);
    }

    // "Skip photo, pick colour manually": open the Edit screen with the garment's own colour
    public void PickManually()
    {
        WardrobeItemData item = CloudSave.Instance != null ? CloudSave.Instance.GetItem(garments[garmentIndex].id) : null;
        int start = 0;
        if (item != null && ColorUtility.TryParseHtmlString(item.colorHex, out Color c)) start = Nearest(c, 1)[0];
        OpenEdit(start);
    }

    // ---------- Edit screen ----------

    private void OpenEdit(int paletteIndex)
    {
        detected = paletteIndex;
        colourIndex = paletteIndex;
        PickGarment(garmentIndex);
    }

    public void PickGarment(int index)
    {
        garmentIndex = Mathf.Clamp(index, 0, garments.Length - 1);
        Garment g = garments[garmentIndex];

        // Start from the starter piece of that type (its fabric and tags)
        WardrobeItemData item = CloudSave.Instance != null ? CloudSave.Instance.GetItem(g.id) : null;
        fabricIndex = Mathf.Max(0, Array.IndexOf(fabrics, item != null ? item.fabric : "Cotton"));
        chosenTags.Clear();
        if (item != null && item.tags != null) foreach (string t in item.tags) chosenTags.Add(t);
        nameTyped = false;
        Refresh();
    }

    // The 4 swatches: detected colour first, then the 3 closest to it
    public void PickSwatch(int index)
    {
        List<int> near = Nearest(palette[detected].colour, swatches.Length);
        if (index < near.Count) colourIndex = near[index];
        Refresh();
    }

    public void PickPaletteColour(int index)
    {
        colourIndex = Mathf.Clamp(index, 0, palette.Length - 1);
        Refresh();
    }

    public void PickFabric(int index)
    {
        fabricIndex = index;
        Refresh();
    }

    public void ToggleTag(int index)
    {
        if (!chosenTags.Remove(tags[index])) chosenTags.Add(tags[index]);
        Refresh();
    }

    // Save to Wardrobe: adds the snapped piece as a NEW item (the starter stays)
    public async void Save()
    {
        Garment g = garments[garmentIndex];
        WardrobeItemData item = new WardrobeItemData
        {
            template = g.id,
            slot = g.slot,
            pattern = "Plain",
            colorHex = "#" + ColorUtility.ToHtmlStringRGB(palette[colourIndex].colour),
            fabric = fabrics[fabricIndex],
            tags = new List<string>(chosenTags),
            name = nameInput != null && nameInput.text.Trim().Length > 0 ? nameInput.text.Trim() : DefaultName()
        };
        if (CloudSave.Instance == null) return;

        await CloudSave.Instance.AddSnappedItem(item);
        if (item.loaded)
        {
            GarmentColour.Show(g.id, item.itemId);   // show it on its card straight away
            AudioManager.PlaySound("saved");
            ShowToast(item.name + " added to your " + CardName(g.slot) + " card!");
        }
        else
        {
            AudioManager.PlaySound("saved");
            ShowToast("Saved! Your " + CardName(g.slot) + " card is full (3/3). Swap it in from Wardrobe.");
        }
    }

    private static string CardName(string slot)
    {
        switch (slot)
        {
            case "Top": return "Tops";
            case "Bottom": return "Bottoms";
            default: return slot;
        }
    }

    private void ShowToast(string message)
    {
        if (toast == null) return;
        toastText.text = message;
        StopCoroutine(nameof(HideToast));
        toast.SetActive(true);
        StartCoroutine(nameof(HideToast));
    }

    private IEnumerator HideToast()
    {
        yield return new WaitForSeconds(3f);
        toast.SetActive(false);
    }

    private string DefaultName()
    {
        return palette[colourIndex].name + " " + garments[garmentIndex].label;
    }

    private void Refresh()
    {
        Color colour = palette[colourIndex].colour;

        // Preview: the garment's pixel art in the chosen colour
        if (preview != null && garments[garmentIndex].pixelArt != null)
        {
            if (previewTexture != null) Destroy(previewTexture);
            previewTexture = GarmentColour.Recolour(garments[garmentIndex].pixelArt, colour, fabrics[fabricIndex]);
            preview.texture = previewTexture;
        }

        for (int i = 0; i < garments.Length; i++)
            if (garments[i].tile != null) garments[i].tile.color = i == garmentIndex ? tileOn : chipOff;

        List<int> near = Nearest(palette[detected].colour, swatches.Length);
        for (int i = 0; i < swatches.Length; i++)
        {
            bool shown = i < near.Count;
            swatches[i].gameObject.SetActive(shown);
            if (!shown) continue;
            swatches[i].color = palette[near[i]].colour;
            SetRing(swatches[i], near[i] == colourIndex);
        }
        for (int i = 0; i < paletteTiles.Length && i < palette.Length; i++)
        {
            paletteTiles[i].color = palette[i].colour;
            SetRing(paletteTiles[i], i == colourIndex);
        }

        for (int i = 0; i < fabricChips.Length; i++) SetChip(fabricChips[i], i == fabricIndex);
        for (int i = 0; i < tagChips.Length && i < tags.Length; i++) SetChip(tagChips[i], chosenTags.Contains(tags[i]));

        if (nameInput != null && !nameTyped) nameInput.SetTextWithoutNotify(DefaultName());
    }

    // Chosen chip = dark with white text (Figma 10)
    private void SetChip(Image chip, bool on)
    {
        chip.color = on ? chipOn : chipOff;
        TMP_Text label = chip.GetComponentInChildren<TMP_Text>();
        if (label != null) label.color = on ? chipOff : chipOn;
    }

    // Chosen swatch = thick dark ring
    private void SetRing(Image swatch, bool on)
    {
        Outline ring = swatch.GetComponent<Outline>();
        if (ring == null) return;
        ring.effectColor = on ? chipOn : new Color32(0xEA, 0xDF, 0xD3, 0xFF);
        ring.effectDistance = on ? new Vector2(3, -3) : new Vector2(1.5f, -1.5f);
    }

    // Palette indexes sorted by distance to the colour (smallest RGB distance first)
    private List<int> Nearest(Color colour, int count)
    {
        List<int> order = new List<int>();
        for (int i = 0; i < palette.Length; i++) order.Add(i);
        order.Sort((a, b) => Distance(palette[a].colour, colour).CompareTo(Distance(palette[b].colour, colour)));
        return order.GetRange(0, Mathf.Min(count, order.Count));
    }

    private static float Distance(Color a, Color b)
    {
        float r = a.r - b.r, g = a.g - b.g, bl = a.b - b.b;
        return r * r + g * g + bl * bl;
    }
}
