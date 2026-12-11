// Gen-AI code (Claude, Anthropic): the one Wardrobe card. It holds the four
// hanger setups (Top, Bottom, Outer, Shoes) in the same spot and shows one at
// a time. Scanning the card shows the type menu; a type button calls Open()
// (set in the Inspector) and that type's piece pops up; BACK calls ShowMenu().
// Pieces the buddy is wearing stay visible even when their type is closed.
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;


public class WardrobeCard : MonoBehaviour
{
    [System.Serializable]
    public class ClothesType
    {
        public string label;
        public Color colour = Color.white;
        public Color labelColour = Color.white;
        // The hanger setup for this type (slots, garments, < > picker)
        public GameObject root;
        // Its < > picker and name tag
        public Canvas picker;

        [System.NonSerialized] public List<Renderer> renderers = new List<Renderer>();
        [System.NonSerialized] public List<Collider> colliders = new List<Collider>();
        [System.NonSerialized] public List<XRGrabInteractable> garments = new List<XRGrabInteractable>();
    }

    [SerializeField]
    private ClothesType[] types;

    [Header("Menu and BACK")]
    [SerializeField]
    private GameObject menu;

    [SerializeField]
    private GameObject backBar;

    [SerializeField]
    private Image typeChip;

    [SerializeField]
    private TMP_Text typeChipText;

    [Header("Pop up")]
    [SerializeField]
    private float popTime = 0.3f;

    [SerializeField]
    private AnimationCurve popCurve = new AnimationCurve(
        new Keyframe(0f, 0f), new Keyframe(0.6f, 1.12f), new Keyframe(1f, 1f));

    // -1 = the menu is showing
    private int open = -1;

    // Each popped object's normal size, so the pop always ends where it started
    private readonly Dictionary<Transform, Vector3> normalScale = new Dictionary<Transform, Vector3>();

    private void Awake()
    {
        foreach (ClothesType type in types)
        {
            if (type.root == null) continue;
            type.garments.AddRange(type.root.GetComponentsInChildren<XRGrabInteractable>(true));
            type.renderers.AddRange(type.root.GetComponentsInChildren<Renderer>(true));
            type.colliders.AddRange(type.root.GetComponentsInChildren<Collider>(true));
        }
    }

    private void OnEnable()
    {
        // Card scanned (or found again): start at the menu
        ShowMenu();
    }

    private void LateUpdate()
    {
        // A garment can be put on or taken off while its type is closed,
        // so keep checking which closed pieces should still show
        for (int i = 0; i < types.Length; i++)
        {
            if (i != open) ShowType(i, false);
        }
    }

    // Type buttons: 0 = Top, 1 = Bottom, 2 = Outer, 3 = Shoes
    public void Open(int index)
    {
        if (index < 0 || index >= types.Length) return;
        open = index;
        if (menu != null) menu.SetActive(false);
        if (backBar != null) backBar.SetActive(true);

        ClothesType type = types[index];
        if (typeChip != null) typeChip.color = type.colour;
        if (typeChipText != null)
        {
            typeChipText.text = type.label;
            typeChipText.color = type.labelColour;
        }

        for (int i = 0; i < types.Length; i++) ShowType(i, i == index);
        PopGarments(type);
    }

    // BACK: hide the open type and show the menu again
    public void ShowMenu()
    {
        open = -1;
        if (backBar != null) backBar.SetActive(false);
        if (menu != null)
        {
            menu.SetActive(true);
            StopPops();
            StartCoroutine(Pop(menu.transform));
        }
        for (int i = 0; i < types.Length; i++) ShowType(i, false);
    }

    // Shows or hides a type. Hidden types still show any piece that is
    // being worn or held, so the buddy keeps its outfit.
    private void ShowType(int index, bool show)
    {
        ClothesType type = types[index];
        if (type.picker != null) type.picker.enabled = show;
        foreach (Renderer r in type.renderers)
        {
            if (r != null) r.enabled = show || InUse(r.transform);
        }
        foreach (Collider c in type.colliders)
        {
            if (c != null) c.enabled = show || InUse(c.transform);
        }
    }

    private bool InUse(Transform part)
    {
        XRGrabInteractable garment = part.GetComponentInParent<XRGrabInteractable>(true);
        return garment != null && garment.isSelected;
    }

    // Each piece on the card grows in with a little bounce
    private void PopGarments(ClothesType type)
    {
        StopPops();
        foreach (XRGrabInteractable garment in type.garments)
        {
            if (garment == null || garment.isSelected) continue;
            Transform model = garment.transform.Find("Model");
            if (model != null) StartCoroutine(Pop(model));
        }
    }

    // Stops any pop half-way and puts everything back to its normal size
    private void StopPops()
    {
        StopAllCoroutines();
        foreach (KeyValuePair<Transform, Vector3> entry in normalScale)
        {
            if (entry.Key != null) entry.Key.localScale = entry.Value;
        }
    }

    private IEnumerator Pop(Transform target)
    {
        if (!normalScale.TryGetValue(target, out Vector3 size))
        {
            size = target.localScale;
            normalScale[target] = size;
        }

        float time = 0f;
        while (time < popTime)
        {
            time += Time.deltaTime;
            target.localScale = size * popCurve.Evaluate(Mathf.Clamp01(time / popTime));
            yield return null;
        }
        target.localScale = size;
    }
}
