// Gen-AI assisted code (Claude, Anthropic). References: REFERENCES.md
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;


public class BuddyCardReactions : MonoBehaviour
{
    [SerializeField]
    private Transform buddyHolder;          // "Buddy" (holds Mochi / Boba / Matcha)

    [SerializeField]
    private TextMeshProUGUI speechText;

    [SerializeField]
    private string homeCardName = "Home";

    [Header("Lines (card name starts with...)")]
    [SerializeField]
    private string occasionLine = "Ooh, what's on today? Roll it!";

    [SerializeField]
    private string hangerLine = "New clothes! Let me see!";

    [SerializeField]
    private string showLine = "It's showtime!";

    [SerializeField]
    private string leaveLine = "Hey, where did it go?";

    [SerializeField]
    private string nearHangerLine = "Ooh, can I try that on?";

    [Header("Moving")]
    [SerializeField]
    private float turnSpeed = 5f;

    [SerializeField]
    private float walkSpeed = 0.05f;        // metres per second

    [SerializeField]
    private float nearDistance = 0.18f;     // hanger card counts as "close" (metres)

    // How far the buddy may step from the middle of its card, so it never leaves
    // the card (card 8.7 x 12.9 cm, buddy about 7 x 7 cm)
    [SerializeField]
    private float maxStepSideways = 0.007f;

    [SerializeField]
    private float maxStepForwardBack = 0.028f;

    [SerializeField]
    private float lookSeconds = 3f;         // how long the buddy looks at a card before facing front again

    private ARTrackedImageManager trackedImageManager;
    private Transform lookTarget;
    private Transform walkTarget;
    private bool waved;
    private Vector3 homeLocalPosition;
    private Quaternion homeLocalRotation;
    private float lookTimer;
    private Transform currentBuddy;

    // Cards we have already greeted, so the buddy reacts once per appearance
    private HashSet<string> seenCards = new HashSet<string>();

    private void Start()
    {
        trackedImageManager = FindFirstObjectByType<ARTrackedImageManager>();
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnImageChanged);
        }
    }

    private void OnDestroy()
    {
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnImageChanged);
        }
    }

    // Same pattern as ImageTracker: look at every added / updated / removed image
    void OnImageChanged(ARTrackablesChangedEventArgs<ARTrackedImage> eventArgs)
    {
        foreach (ARTrackedImage trackedImage in eventArgs.added)
        {
            CheckImage(trackedImage);
        }

        foreach (ARTrackedImage trackedImage in eventArgs.updated)
        {
            CheckImage(trackedImage);
        }

        foreach (KeyValuePair<TrackableId, ARTrackedImage> lostObj in eventArgs.removed)
        {
            CardLeft(lostObj.Value);
        }
    }

    void CheckImage(ARTrackedImage trackedImage)
    {
        if (trackedImage == null) return;
        string cardName = trackedImage.referenceImage.name;
        if (string.IsNullOrEmpty(cardName) || cardName == homeCardName) return;

        if (trackedImage.trackingState == TrackingState.Tracking)
        {
            // Only greet once the buddy is out of the box
            if (!seenCards.Contains(cardName) && BuddyIsOut())
            {
                seenCards.Add(cardName);
                CardAppeared(cardName, trackedImage.transform);
            }
        }
        else
        {
            // Limited / None = out of view
            CardLeft(trackedImage);
        }
    }

    void CardAppeared(string cardName, Transform card)
    {
        if (!BuddyIsOut()) return;

        LookAt(card);
        if (cardName.StartsWith("Occ_")) Say(occasionLine);
        else if (cardName.StartsWith("Hanger_")) Say(hangerLine);
        else if (cardName.StartsWith("Show")) Say(showLine);
        Animate("Hop");
    }

    void CardLeft(ARTrackedImage trackedImage)
    {
        if (trackedImage == null) return;
        string cardName = trackedImage.referenceImage.name;
        if (string.IsNullOrEmpty(cardName) || !seenCards.Remove(cardName)) return;

        if (lookTarget == trackedImage.transform) lookTarget = null;
        if (walkTarget == trackedImage.transform) walkTarget = null;
        if (BuddyIsOut()) Say(leaveLine);
    }

    // Fetch turns this off while the buddy runs after the ball
    public static bool Paused;

    private void Update()
    {
        if (Paused || !BuddyIsOut()) return;

        // Move the active buddy itself (the box Animator controls the holder's position)
        Transform mover = ActiveBuddy();
        if (mover == null) return;
        if (mover != currentBuddy)
        {
            currentBuddy = mover;
            homeLocalPosition = mover.localPosition;
            homeLocalRotation = mover.localRotation;
        }

        // Distance check: loop over the tracked cards (AR Foundation docs example)
        if (walkTarget == null && trackedImageManager != null)
        {
            foreach (ARTrackedImage trackedImage in trackedImageManager.trackables)
            {
                string cardName = trackedImage.referenceImage.name;
                if (string.IsNullOrEmpty(cardName) || !cardName.StartsWith("Hanger_") || trackedImage.trackingState != TrackingState.Tracking) continue;

                float distance = Vector3.Distance(transform.position, trackedImage.transform.position);
                if (distance < nearDistance)
                {
                    walkTarget = trackedImage.transform;
                    LookAt(walkTarget);
                    waved = false;
                    Say(nearHangerLine);
                }
            }
        }

        // Look at the card for a few seconds, then face the front again
        if (lookTarget != null)
        {
            lookTimer -= Time.deltaTime;
            if (lookTimer <= 0f) lookTarget = null;
        }

        // Turn to face the card, only around the up axis (forum: flatten + LookRotation + Slerp)
        if (lookTarget == null)
        {
            mover.localRotation = Quaternion.Slerp(mover.localRotation, homeLocalRotation, Time.deltaTime * turnSpeed);
        }
        else
        {
            Vector3 lookPos = lookTarget.position - mover.position;
            lookPos = Vector3.ProjectOnPlane(lookPos, transform.up);
            if (lookPos.sqrMagnitude > 0.0001f)
            {
                Quaternion rotation = Quaternion.LookRotation(lookPos, transform.up);
                mover.rotation = Quaternion.Slerp(mover.rotation, rotation, Time.deltaTime * turnSpeed);
            }
        }

        // Walk a little towards a close hanger card (Vector3.MoveTowards example), then wave
        Vector3 goal = homeLocalPosition;
        if (walkTarget != null)
        {
            Vector3 toCard = mover.parent.InverseTransformPoint(walkTarget.position) - homeLocalPosition;
            // Stay inside the card: limit each direction separately
            toCard.x = Mathf.Clamp(toCard.x, -maxStepSideways, maxStepSideways);
            toCard.y = 0f;
            toCard.z = Mathf.Clamp(toCard.z, -maxStepForwardBack, maxStepForwardBack);
            goal = homeLocalPosition + toCard;
        }

        float step = walkSpeed * Time.deltaTime;
        mover.localPosition = Vector3.MoveTowards(mover.localPosition, goal, step);
        bool walking = Vector3.Distance(mover.localPosition, goal) > 0.001f;
        SetWalking(walking);

        if (walkTarget != null && !walking && !waved)
        {
            waved = true;
            Animate("Wave");
        }
    }

    private void LookAt(Transform card)
    {
        lookTarget = card;
        lookTimer = lookSeconds;
    }

    private bool BuddyIsOut()
    {
        return buddyHolder != null && buddyHolder.gameObject.activeInHierarchy;
    }

    private void Say(string line)
    {
        if (speechText != null && speechText.gameObject.activeInHierarchy) speechText.text = line;
    }

    // The buddy the blind box picked (Mochi / Boba / Matcha)
    private Transform ActiveBuddy()
    {
        foreach (Transform buddy in buddyHolder)
        {
            if (buddy.gameObject.activeSelf) return buddy;
        }
        return null;
    }

    // The active buddy's Model animator (Hop / Wave triggers, Walking bool)
    private Animator ActiveAnimator()
    {
        Transform buddy = ActiveBuddy();
        return buddy != null ? buddy.GetComponentInChildren<Animator>() : null;
    }

    private void Animate(string trigger)
    {
        Animator animator = ActiveAnimator();
        if (animator != null) animator.SetTrigger(trigger);
    }

    private void SetWalking(bool walking)
    {
        Animator animator = ActiveAnimator();
        if (animator != null && animator.GetBool("Walking") != walking) animator.SetBool("Walking", walking);
    }
}
