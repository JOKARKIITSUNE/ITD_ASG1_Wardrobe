// Gen-AI assisted code (Claude, Anthropic). References: REFERENCES.md
using TMPro;
using UnityEngine;


[RequireComponent(typeof(TMP_Text))]
public class BuddyNameText : MonoBehaviour
{
    [SerializeField]
    [TextArea]
    private string template = "{buddy}";

    private TMP_Text label;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (CloudSave.Instance != null) CloudSave.Instance.Changed -= Refresh;
    }

    private void Refresh()
    {
        string buddy = CloudSave.Instance != null ? CloudSave.Instance.BuddyName : "Mochi";
        label.text = template.Replace("{buddy}", buddy);
    }
}
