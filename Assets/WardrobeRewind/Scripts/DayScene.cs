// The little 8-bit place at the top of the day story card (drawn in Figma,
// page "Day Story Scenes"). Layers from back to front:
// sky -> sun / moon -> clouds -> far -> ground -> buddy -> front -> effect -> reaction.
// Morning: the sky is peach, the sun rises and the buddy walks in.
// Midday: the twist's effect plays (rain, wind, heat), then the buddy is happy
// (sparkles) or sad (rain cloud). Evening: purple sky, the moon comes up and the
// buddy walks off. The far / ground / front layers slide at different speeds (parallax).
//
// Adapted from these references:
// - Unity Scripting API: UI.RawImage.uvRect (offset the texture to scroll it)
//   https://docs.unity3d.com/cn/2017.1/ScriptReference/UI.RawImage-uvRect.html
// - Unity UI manual: Raw Image (texture shown with uvRect, wrap mode Repeat for tiling)
//   https://docs.unity3d.com/Packages/com.unity.ugui@2.6/manual/script-RawImage.html
// - rimurudev/backgroundscrolling (scroll a RawImage background, texture Wrap Mode = Repeat)
//   https://awesome.ecosyste.ms/projects/github.com%2Frimurudev%2Fbackgroundscrolling
// - 2-REC/unity-parallax-scrolling (layers further back move less)
//   https://github.com/2-REC/unity-parallax-scrolling
// - Unity Manual: Coroutines; Scripting API: Vector2.Lerp, Color.Lerp, Mathf.SmoothStep
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class DayScene : MonoBehaviour
{
    [Serializable]
    public class Place
    {
        public string id;
        public Sprite far;
        public Sprite ground;
        public Sprite front;
    }

    [Serializable]
    public class BuddyLook
    {
        public string species;
        public Sprite walk1;
        public Sprite walk2;
        public Sprite happy;
        public Sprite sad;
    }

    [Serializable]
    public class Effect
    {
        public string id;
        public Texture texture;
        public Vector2 scroll;   // uv per second, e.g. rain falls (0, 0.8)
    }

    [Header("Layers (back to front)")]
    [SerializeField]
    private RectTransform view;

    [SerializeField]
    private Image sky;

    [SerializeField]
    private RectTransform sun;

    [SerializeField]
    private RectTransform moon;

    [SerializeField]
    private RawImage clouds;

    [SerializeField]
    private Image far;

    [SerializeField]
    private Image ground;

    [SerializeField]
    private Image buddy;

    [SerializeField]
    private Image front;

    [SerializeField]
    private RawImage effect;

    [SerializeField]
    private RawImage reaction;

    [Header("Art")]
    [SerializeField]
    private Sprite morningSky;

    [SerializeField]
    private Sprite middaySky;

    [SerializeField]
    private Sprite eveningSky;

    [SerializeField]
    private Place[] places;

    [SerializeField]
    private BuddyLook[] buddies;

    [SerializeField]
    private Effect[] effects;

    [SerializeField]
    private string goodReaction = "sparkles";

    [SerializeField]
    private string badReaction = "gloom";

    [Header("Time of day tint")]
    [SerializeField]
    private Color morningTint = new Color(1f, 0.93f, 0.86f);

    [SerializeField]
    private Color middayTint = Color.white;

    [SerializeField]
    private Color eveningTint = new Color(0.74f, 0.7f, 0.95f);

    [Header("Motion")]
    [SerializeField]
    private float walkSeconds = 1.8f;

    [SerializeField]
    private float frameSeconds = 0.16f;

    [SerializeField]
    private float cloudSpeed = 0.012f;

    [SerializeField]
    private float panSeconds = 14f;     // the whole day slowly pans across

    [SerializeField]
    private float feetHeight = 0.09f;   // where the buddy stands (0 = bottom of the view)

    private BuddyLook look;
    private Effect activeEffect;
    private Effect activeReaction;
    private bool walking;
    private float frameTimer;
    private float panTimer;
    private Coroutine buddyRoutine;
    private Coroutine skyRoutine;
    private Coroutine tintRoutine;

    // One art pixel in UI units (the art is 96 x 48)
    private float Pixel => view.rect.height / 48f;

    // A new day: pick the place and the player's buddy, put the buddy off screen
    public void Show(string placeId, string species)
    {
        Place place = Array.Find(places, p => string.Equals(p.id, placeId, StringComparison.OrdinalIgnoreCase));
        if (place == null && places.Length > 0) place = places[0];
        if (place != null)
        {
            far.sprite = place.far;
            ground.sprite = place.ground;
            front.sprite = place.front;
        }

        look = Array.Find(buddies, b => !string.IsNullOrEmpty(species) && species.IndexOf(b.species, StringComparison.OrdinalIgnoreCase) >= 0);
        if (look == null && buddies.Length > 0) look = buddies[0];

        float px = Pixel;
        buddy.rectTransform.sizeDelta = new Vector2(16f * px, 20f * px);
        sun.sizeDelta = new Vector2(16f * px, 16f * px);
        moon.sizeDelta = new Vector2(16f * px, 16f * px);
        buddy.sprite = look != null ? look.walk1 : null;
        buddy.rectTransform.localScale = Vector3.one;
        PlaceAt(buddy.rectTransform, -0.12f, feetHeight);
        PlaceAt(sun, 0.1f, -0.25f);
        PlaceAt(moon, 0.6f, -0.25f);

        SetEffect(null);
        SetReaction(null);
        panTimer = 0f;
        ApplyTint(morningTint);
    }

    // 0 = morning, 1 = midday, 2 = evening
    public void SetPhase(int phase)
    {
        if (phase == 0)
        {
            sky.sprite = morningSky;
            MoveSky(sun, new Vector2(0.14f, 0.8f));
            WalkTo(0.5f);
            FadeTint(morningTint);
        }
        else if (phase == 1)
        {
            sky.sprite = middaySky;
            MoveSky(sun, new Vector2(0.44f, 0.82f));
            StandAt(0.5f);
            FadeTint(middayTint);
        }
        else
        {
            sky.sprite = eveningSky;
            SetEffect(null);
            SetReaction(null);
            MoveSky(sun, new Vector2(0.75f, -0.25f), moon, new Vector2(0.56f, 0.8f));
            WalkTo(1.15f);
            FadeTint(eveningTint);
        }
    }

    // Midday twist effect over the scene: "rain", "wind", "heat" (empty = none)
    public void SetEffect(string id)
    {
        activeEffect = FindEffect(id);
        effect.gameObject.SetActive(activeEffect != null);
        if (activeEffect != null)
        {
            effect.texture = activeEffect.texture;
            effect.uvRect = new Rect(0f, 0f, 1f, 1f);
        }
    }

    // The outfit passed (happy hop + sparkles) or failed (sad + rain cloud)
    public void React(bool good)
    {
        if (look != null) buddy.sprite = good ? look.happy : look.sad;
        SetReaction(good ? goodReaction : badReaction);
        if (buddyRoutine != null) StopCoroutine(buddyRoutine);
        walking = false;
        buddyRoutine = StartCoroutine(good ? Hop() : Droop());
    }

    private void Update()
    {
        // Clouds drift, effects scroll (uvRect offset)
        Rect c = clouds.uvRect;
        c.x = Mathf.Repeat(c.x + cloudSpeed * Time.deltaTime, 1f);
        clouds.uvRect = c;
        if (activeEffect != null)
        {
            Rect e = effect.uvRect;
            e.x = Mathf.Repeat(e.x + activeEffect.scroll.x * Time.deltaTime, 1f);
            e.y = Mathf.Repeat(e.y + activeEffect.scroll.y * Time.deltaTime, 1f);
            effect.uvRect = e;
        }
        if (activeReaction != null)
        {
            // Twinkle / bob a little
            Color col = reaction.color;
            col.a = 0.75f + 0.25f * Mathf.Sin(Time.time * 8f);
            reaction.color = col;
        }

        // Parallax: each layer is wider than the view and slides across it
        panTimer += Time.deltaTime;
        float t = Mathf.Clamp01(panTimer / panSeconds);
        Pan(far, t);
        Pan(ground, t);
        Pan(front, t);

        // Walk cycle: swap between the two walk frames
        if (walking && look != null)
        {
            frameTimer += Time.deltaTime;
            if (frameTimer >= frameSeconds)
            {
                frameTimer = 0f;
                buddy.sprite = buddy.sprite == look.walk1 ? look.walk2 : look.walk1;
            }
        }
    }

    private void Pan(Image layer, float t)
    {
        RectTransform rt = layer.rectTransform;
        float extra = rt.rect.width - view.rect.width;
        Vector2 p = rt.anchoredPosition;
        p.x = Mathf.Lerp(extra * 0.5f, -extra * 0.5f, t);
        rt.anchoredPosition = p;
    }

    private void WalkTo(float x)
    {
        if (buddyRoutine != null) StopCoroutine(buddyRoutine);
        buddyRoutine = StartCoroutine(Walk(x));
    }

    private void StandAt(float x)
    {
        if (buddyRoutine != null) StopCoroutine(buddyRoutine);
        walking = false;
        if (look != null) buddy.sprite = look.walk1;
        PlaceAt(buddy.rectTransform, x, feetHeight);
    }

    private IEnumerator Walk(float toX)
    {
        RectTransform rt = buddy.rectTransform;
        float fromX = rt.anchoredPosition.x / view.rect.width;
        rt.localScale = new Vector3(toX < fromX ? -1f : 1f, 1f, 1f);   // face the way it walks
        walking = true;
        float time = 0f;
        while (time < walkSeconds)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / walkSeconds);
            float bob = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 6f)) * 0.02f;
            PlaceAt(rt, Mathf.Lerp(fromX, toX, k), feetHeight + bob);
            yield return null;
        }
        walking = false;
        rt.localScale = Vector3.one;
        if (look != null) buddy.sprite = look.walk1;
        PlaceAt(rt, toX, feetHeight);
    }

    private IEnumerator Hop()
    {
        RectTransform rt = buddy.rectTransform;
        float x = rt.anchoredPosition.x / view.rect.width;
        for (int i = 0; i < 3; i++)
        {
            float time = 0f;
            while (time < 0.3f)
            {
                time += Time.deltaTime;
                PlaceAt(rt, x, feetHeight + Mathf.Sin(Mathf.Clamp01(time / 0.3f) * Mathf.PI) * 0.12f);
                yield return null;
            }
        }
        PlaceAt(rt, x, feetHeight);
    }

    private IEnumerator Droop()
    {
        RectTransform rt = buddy.rectTransform;
        float time = 0f;
        while (time < 0.4f)
        {
            time += Time.deltaTime;
            rt.localScale = new Vector3(1f + 0.08f * (time / 0.4f), 1f - 0.08f * (time / 0.4f), 1f);
            yield return null;
        }
    }

    private void MoveSky(RectTransform a, Vector2 aTo, RectTransform b = null, Vector2 bTo = default)
    {
        if (skyRoutine != null) StopCoroutine(skyRoutine);
        skyRoutine = StartCoroutine(SkyMove(a, aTo, b, bTo));
    }

    private IEnumerator SkyMove(RectTransform a, Vector2 aTo, RectTransform b, Vector2 bTo)
    {
        Vector2 aFrom = Normalised(a);
        Vector2 bFrom = b != null ? Normalised(b) : Vector2.zero;
        float time = 0f;
        while (time < 1.6f)
        {
            time += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, time / 1.6f);
            Vector2 pa = Vector2.Lerp(aFrom, aTo, k);
            PlaceAt(a, pa.x, pa.y);
            if (b != null)
            {
                Vector2 pb = Vector2.Lerp(bFrom, bTo, k);
                PlaceAt(b, pb.x, pb.y);
            }
            yield return null;
        }
    }

    private void FadeTint(Color to)
    {
        if (tintRoutine != null) StopCoroutine(tintRoutine);
        tintRoutine = StartCoroutine(Tint(to));
    }

    private IEnumerator Tint(Color to)
    {
        Color from = far.color;
        float time = 0f;
        while (time < 0.8f)
        {
            time += Time.deltaTime;
            ApplyTint(Color.Lerp(from, to, time / 0.8f));
            yield return null;
        }
        ApplyTint(to);
    }

    private void ApplyTint(Color c)
    {
        far.color = c;
        ground.color = c;
        front.color = c;
        buddy.color = c;
    }

    private void SetReaction(string id)
    {
        activeReaction = FindEffect(id);
        reaction.gameObject.SetActive(activeReaction != null);
        if (activeReaction != null)
        {
            reaction.texture = activeReaction.texture;
            reaction.uvRect = new Rect(0f, 0f, 1f, 1f);
        }
    }

    private Effect FindEffect(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        return Array.Find(effects, e => string.Equals(e.id, id, StringComparison.OrdinalIgnoreCase));
    }

    // Position from 0-1 fractions of the view (anchors are at the bottom-left)
    private void PlaceAt(RectTransform rt, float x, float y)
    {
        rt.anchoredPosition = new Vector2(x * view.rect.width, y * view.rect.height);
    }

    private Vector2 Normalised(RectTransform rt)
    {
        return new Vector2(rt.anchoredPosition.x / view.rect.width, rt.anchoredPosition.y / view.rect.height);
    }
}
