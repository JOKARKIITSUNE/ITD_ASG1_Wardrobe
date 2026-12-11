// Gen-AI-assisted code (Claude, Anthropic), adapted from these references:
// - MaterialPropertyBlock.SetColor / Renderer.SetPropertyBlock (Unity Scripting API):
//   one colour per object without changing the shared material
//   https://docs.unity3d.com/ScriptReference/MaterialPropertyBlock.SetColor.html
// - Texture2D.ReadPixels (Unity Scripting API): copying a texture we can't read
//   through a RenderTexture https://docs.unity3d.com/ScriptReference/Texture2D.ReadPixels.html
// - Palette swapping with GetPixels/SetPixels (Unity Discussions)
//   https://forum.unity.com/threads/palette-swapping-not-working.1325496/
// - URP Lit "Smoothness" (Unity Manual) for the leather shine
//   https://docs.unity3d.com/Manual/urp/lit-shader.html
//
// Sits on each Garment_<id> on the hanger cards and each <Buddy>_Worn_<id>.
// A garment on a card is one of the player's pieces of that type at a time:
// the starter piece or a piece they snapped. Next() (the colour button on the
// card) moves to the next piece; the card and the worn mesh repaint to match.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GarmentColour : MonoBehaviour
{
    [SerializeField]
    private string garmentId = "Tee";

    [Header("Hanger card only (optional)")]
    [SerializeField] private TMP_Text nameLabel;      // Name_x on the card's picker
    [SerializeField] private GameObject colourButton; // shown when there's more than one piece
    [SerializeField] private Image colourDot;
    [SerializeField] private TMP_Text colourCount;    // e.g. "2/3"

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

    // Which piece each garment type is showing right now (template -> itemId)
    private static readonly Dictionary<string, string> current = new Dictionary<string, string>();
    private static event Action CurrentChanged;

    // Recoloured pixel textures, shared by every copy with the same look
    private static readonly Dictionary<string, Texture2D> recoloured = new Dictionary<string, Texture2D>();

    private MaterialPropertyBlock block;
    private string applied;
    private string starterLabel;
    private string labelSuffix = "";

    public static string CurrentItemId(string template)
    {
        return current.TryGetValue(template, out string id) ? id : template;
    }

    // Shows a piece on its card (used after Save so the new piece appears)
    public static void Show(string template, string itemId)
    {
        current[template] = itemId;
        CurrentChanged?.Invoke();
    }

    // Back to the starter pieces (used when a different player logs in)
    public static void ShowStarters()
    {
        current.Clear();
        CurrentChanged?.Invoke();
    }

    private void Awake()
    {
        if (nameLabel != null)
        {
            // "Tee  1/2" -> keep "Tee" for the starter and "  1/2" for every piece
            starterLabel = nameLabel.text;
            int gap = starterLabel.LastIndexOf("  ", StringComparison.Ordinal);
            if (gap > 0)
            {
                labelSuffix = starterLabel.Substring(gap);
                starterLabel = starterLabel.Substring(0, gap);
            }
        }
    }

    private void OnEnable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed += Apply;
        CurrentChanged += Apply;
        applied = null;
        Apply();
    }

    private void OnDisable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed -= Apply;
        CurrentChanged -= Apply;
    }

    // Colour button on the card: next piece of this type
    public void Next()
    {
        if (CloudSave.Instance == null) return;
        List<WardrobeItemData> pieces = CloudSave.Instance.CardItems(garmentId);
        if (pieces.Count == 0) return;
        int index = pieces.FindIndex(p => p.itemId == CurrentItemId(garmentId));
        Show(garmentId, pieces[(index + 1) % pieces.Count].itemId);
    }

    private void Apply()
    {
        if (CloudSave.Instance == null) return;
        List<WardrobeItemData> pieces = CloudSave.Instance.CardItems(garmentId);

        // If the piece was taken off the card, fall back to the starter
        int index = pieces.FindIndex(p => p.itemId == CurrentItemId(garmentId));
        if (index < 0)
        {
            current.Remove(garmentId);
            index = pieces.FindIndex(p => p.itemId == garmentId);
        }
        WardrobeItemData item = index >= 0 ? pieces[index] : null;

        UpdateCardLabel(item, index, pieces.Count);

        string look = item != null && item.colourCaptured ? item.colorHex + item.fabric : "starter";
        if (look == applied) return;
        applied = look;

        if (look == "starter") ClearPaint();
        else if (ColorUtility.TryParseHtmlString(item.colorHex, out Color colour)) Paint(colour, item.fabric);
    }

    private void UpdateCardLabel(WardrobeItemData item, int index, int count)
    {
        if (nameLabel != null)
        {
            string name = item != null && item.colourCaptured ? item.name : starterLabel;
            nameLabel.text = name + labelSuffix;
        }
        if (colourButton != null) colourButton.SetActive(count > 1);
        if (colourCount != null) colourCount.text = (index + 1) + "/" + count;
        if (colourDot != null && item != null && ColorUtility.TryParseHtmlString(item.colorHex, out Color c))
            colourDot.color = item.colourCaptured ? c : Color.white;
    }

    private void Paint(Color colour, string fabric)
    {
        if (block == null) block = new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool painted = false;

            // Worn meshes: only the main cloth material changes (trims, zips stay).
            // Fabric shows as shine: leather is glossy, the rest matte.
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                if (mats[i].name.Contains("_Main") || mats[i].name.Contains("_Upper"))
                {
                    block.Clear();
                    block.SetColor(BaseColor, colour);
                    block.SetFloat(Smoothness, fabric == "Leather" ? 0.8f : 0.15f);
                    r.SetPropertyBlock(block, i);
                    painted = true;
                }
            }

            // Hanger garments: swap the colours in the 16x16 pixel texture
            if (!painted && mats.Length > 0 && mats[0] != null && mats[0].HasProperty(BaseMap)
                && mats[0].GetTexture(BaseMap) is Texture source)
            {
                block.Clear();
                block.SetTexture(BaseMap, Art(source, colour, fabric));
                r.SetPropertyBlock(block);
            }
        }
    }

    // Back to the original look (empty blocks = no overrides)
    private void ClearPaint()
    {
        if (block == null) block = new MaterialPropertyBlock();
        block.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.SetPropertyBlock(block);
            for (int i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(block, i);
        }
    }

    // Cached recoloured pixel art (also used by the Edit and Wardrobe screens)
    public static Texture2D Art(Texture source, Color colour, string fabric)
    {
        string key = source.GetInstanceID() + ColorUtility.ToHtmlStringRGB(colour) + fabric;
        if (!recoloured.TryGetValue(key, out Texture2D tex) || tex == null)
        {
            tex = Recolour(source, colour, fabric);
            recoloured[key] = tex;
        }
        return tex;
    }

    // Repaints a pixel-art texture: the garment's main colour (and its lighter /
    // darker shades) become the new colour, keeping the same shading steps.
    // Outlines, white and accent colours (pockets, zips) are left alone.
    // Fabric adds a small 8-bit pattern on top.
    public static Texture2D Recolour(Texture source, Color colour, string fabric = "Cotton")
    {
        // The textures aren't Read/Write enabled, so copy them through a RenderTexture
        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        tex.filterMode = FilterMode.Point;

        Color32[] pixels = tex.GetPixels32();

        // Main colour = the most used colour that isn't outline-dark or white-ish
        Dictionary<Color32, int> counts = new Dictionary<Color32, int>();
        Color32 main = default;
        int best = 0;
        foreach (Color32 p in pixels)
        {
            if (!IsCloth(p)) continue;
            counts.TryGetValue(p, out int n);
            counts[p] = ++n;
            if (n > best) { best = n; main = p; }
        }

        Color.RGBToHSV(main, out float mainH, out float mainS, out float mainV);
        Color.RGBToHSV(colour, out float newH, out float newS, out float newV);

        int w = tex.width;
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            if (!IsCloth(p)) continue;
            Color.RGBToHSV(p, out float h, out float s, out float v);
            float hueGap = Mathf.Abs(h - mainH);
            if (Mathf.Min(hueGap, 1f - hueGap) > 0.07f) continue;   // a different colour (accent)

            // Same shading step as before, moved onto the new colour
            float ns = newS + (s - mainS);
            float nv = newV + (v - mainV) + FabricShade(fabric, i % w, i / w, v - mainV);
            Color c = Color.HSVToRGB(newH, Mathf.Clamp01(ns), Mathf.Clamp01(nv));
            c.a = p.a / 255f;
            pixels[i] = c;
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    // Tiny 8-bit fabric patterns (brightness change per pixel)
    private static float FabricShade(string fabric, int x, int y, float shadeStep)
    {
        switch (fabric)
        {
            case "Denim": return (x + y) % 3 == 0 ? -0.08f : 0f;            // diagonal twill
            case "Knit": return y % 2 == 0 ? -0.07f : 0f;                   // ribbed rows
            case "Leather": return shadeStep > 0.05f ? 0.18f : -0.06f;      // darker, shinier highlights
            default: return 0f;                                             // cotton: plain
        }
    }

    private static bool IsCloth(Color32 p)
    {
        if (p.a < 128) return false;
        Color.RGBToHSV(p, out _, out float s, out float v);
        return v >= 0.3f && s >= 0.15f;
    }
}
