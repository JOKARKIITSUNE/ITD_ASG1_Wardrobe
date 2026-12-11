// Gen-AI-assisted code (Claude, Anthropic): sends a garment back to its spot on the
// hanger card when you let go of it or when another piece swaps it off the
// buddy, unless the buddy caught it first.
// Called by the XR Grab Interactable's Select Exited event (set in the Inspector).
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;


public class SnapBackToCard : MonoBehaviour
{
    [SerializeField]
    private XRGrabInteractable grab;

    // Time the buddy gets to catch the garment before it flies home
    [SerializeField]
    private float waitTime = 0.2f;

    [SerializeField]
    private float glideTime = 0.15f;

    private Transform homeParent;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private bool goHomeLater;

    private void Awake()
    {
        // Remember where the garment sits on its card
        homeParent = transform.parent;
        homePosition = transform.localPosition;
        homeRotation = transform.localRotation;
    }

    private void OnEnable()
    {
        // It was switched off while being sent home: finish the move now
        if (goHomeLater)
        {
            goHomeLater = false;
            GoHomeNow();
        }

        // Card found again after being lost: put a loose garment back in place
        if (homeParent != null && transform.parent == homeParent && !grab.isSelected)
        {
            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
        }
    }

    // Called when the garment is let go (Select Exited, dynamic)
    public void ReturnToCard(SelectExitEventArgs args)
    {
        // Cancelled = the buddy's socket was switched off because another piece
        // for the same slot was put on. Go home at once so the socket can't
        // catch this garment again when it switches back on.
        if (args.isCanceled)
        {
            StopAllCoroutines();
            GoHomeNow();
            return;
        }

        if (gameObject.activeInHierarchy)
        {
            StopAllCoroutines();
            StartCoroutine(GlideHome());
        }
    }

    private void GoHomeNow()
    {
        // Unity can't change the parent while the garment is being switched off
        // (e.g. its card left the camera view), so do it when it is switched on again
        if (!gameObject.activeInHierarchy)
        {
            goHomeLater = true;
            return;
        }

        transform.SetParent(homeParent, false);
        transform.localPosition = homePosition;
        transform.localRotation = homeRotation;
    }

    private IEnumerator GlideHome()
    {
        yield return new WaitForSeconds(waitTime);

        // Caught by the buddy or picked up again: stay put
        if (grab.isSelected)
        {
            yield break;
        }

        // Its card slot is hidden (arrow picker) or the card is out of view,
        // so it could not go back under it: put it straight back home
        if (transform.parent != homeParent)
        {
            GoHomeNow();
            yield break;
        }

        Vector3 startPosition = transform.localPosition;
        Quaternion startRotation = transform.localRotation;
        float time = 0f;

        while (time < glideTime)
        {
            if (grab.isSelected)
            {
                yield break;
            }

            time += Time.deltaTime;
            float t = time / glideTime;
            transform.localPosition = Vector3.Lerp(startPosition, homePosition, t);
            transform.localRotation = Quaternion.Slerp(startRotation, homeRotation, t);
            yield return null;
        }

        transform.localPosition = homePosition;
        transform.localRotation = homeRotation;
    }
}
