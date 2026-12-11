// Gen-AI-assisted code (Claude, Anthropic): the "Needs" panel on the HUD. Shows the
// buddy's comfort, confidence, happiness, freshness and hunger (from CloudSave) as
// bars that glide to their new value whenever the stats change.
using UnityEngine;
using UnityEngine.UI;


public class BuddyStatsView : MonoBehaviour
{
    // Order: comfort, confidence, happiness, freshness, hunger
    [SerializeField]
    private RectTransform[] fills;

    [SerializeField]
    private float glideSpeed = 3f;

    private float[] shown = { 1f, 1f, 1f, 1f, 1f };
    private float[] target = { 1f, 1f, 1f, 1f, 1f };

    private void OnEnable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed += ReadStats;
        ReadStats();
        for (int i = 0; i < shown.Length; i++) shown[i] = target[i];
    }

    private void OnDisable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed -= ReadStats;
    }

    private void ReadStats()
    {
        var save = CloudSave.Instance;
        if (save == null || save.Buddy == null) return;
        target[0] = save.Buddy.comfort / 100f;
        target[1] = save.Buddy.confidence / 100f;
        target[2] = save.Buddy.happiness / 100f;
        target[3] = save.Buddy.freshness / 100f;
        target[4] = save.Buddy.hunger / 100f;
    }

    private void Update()
    {
        for (int i = 0; i < fills.Length && i < shown.Length; i++)
        {
            shown[i] = Mathf.MoveTowards(shown[i], target[i], glideSpeed * Time.deltaTime);
            fills[i].anchorMax = new Vector2(shown[i], 1f);
        }
    }
}
