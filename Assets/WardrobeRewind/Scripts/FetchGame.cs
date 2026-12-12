// Gen-AI generated code (Claude, Anthropic), from our Fetch idea. References: REFERENCES.md
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class FetchGame : MonoBehaviour
{
    [Header("Menu sheet (Play tab)")]
    [SerializeField] private GameObject menu;
    [SerializeField] private TextMeshProUGUI menuSubtitle;
    [SerializeField] private TextMeshProUGUI bestText;
    [SerializeField] private TextMeshProUGUI rewardNote;

    [Header("In-game HUD")]
    [SerializeField] private GameObject hud;
    [SerializeField] private TextMeshProUGUI throwsText;
    [SerializeField] private TextMeshProUGUI pointsText;
    [SerializeField] private TextMeshProUGUI hintText;
    [SerializeField] private TextMeshProUGUI popText;
    [SerializeField] private GameObject[] hideWhilePlaying;   // NavBar etc.

    [Header("Result sheet")]
    [SerializeField] private GameObject results;
    [SerializeField] private TextMeshProUGUI resultTitle;
    [SerializeField] private TextMeshProUGUI resultPoints;
    [SerializeField] private TextMeshProUGUI resultCoins;
    [SerializeField] private TextMeshProUGUI resultHappiness;
    [SerializeField] private TextMeshProUGUI resultBest;

    [Header("Ball and ring")]
    [SerializeField] private GameObject ballPrefab;
    [SerializeField] private Material ringMaterial;
    [SerializeField] private Color ringColour = new Color(1f, 0.42f, 0.36f);

    [Header("Rules")]
    [SerializeField] private int throwsPerRound = 5;
    [SerializeField] private int perfectPoints = 3;
    [SerializeField] private int goodPoints = 1;
    [SerializeField] private int happinessPerFetch = 2;
    [SerializeField] private float ringRadius = 0.035f;       // metres
    [SerializeField] private float ringMinDistance = 0.11f;   // from the card centre
    [SerializeField] private float ringMaxDistance = 0.22f;
    [SerializeField] private float maxThrowDistance = 0.35f;  // further = too far, no fetch
    [SerializeField] private float minSwipePixels = 60f;
    [SerializeField] private float ballRadius = 0.016f;

    [Header("Buddy")]
    [SerializeField] private float runSpeed = 0.16f;          // metres per second
    [SerializeField] private float turnSpeed = 10f;
    [SerializeField] private Vector3 carryOffset = new Vector3(0f, 0.055f, 0.045f);

    [Header("Lines")]
    [SerializeField] private string[] perfectLines = { "Perfect! Right in the ring!", "Bullseye!", "Wow, what a throw!" };
    [SerializeField] private string[] goodLines = { "Got it!", "Again, again!", "Fetched!" };
    [SerializeField] private string tooFarLine = "Too far... I can't reach it!";

    private enum State { Off, Aiming, Busy }
    private State state = State.Off;

    private int throwsLeft;
    private int points;
    private int fetches;

    private Camera cam;
    private BuddyCare care;           // on the Home card content
    private Transform card;           // Home card content root
    private Transform buddy;          // the visible Mochi / Boba / Matcha
    private Animator buddyAnim;
    private Canvas actionCanvas;      // Pet / Feed / Ready on the card

    private GameObject ball;
    private LineRenderer ring;
    private Vector3 ringLocal;        // ring centre in card space

    private Vector2 pressStart;
    private bool pressing;

    // ---------- Menu ----------

    public void OpenMenu()
    {
        Refresh();
        menu.SetActive(true);
    }

    public void CloseMenu()
    {
        menu.SetActive(false);
    }

    private void Refresh()
    {
        CloudSave save = CloudSave.Instance;
        string name = save != null ? save.BuddyName : "your buddy";
        int best = save != null && save.Buddy != null ? save.Buddy.fetchBest : 0;

        if (menuSubtitle) menuSubtitle.text = "Games to play with " + name;
        if (bestText) bestText.text = "Best: " + best + " pts";
        if (rewardNote)
        {
            bool pays = save == null || save.FetchPaysToday();
            rewardNote.text = pays ? "Points turn into coins" : "No coins left today - just for fun!";
        }
    }

    // Start button on the menu
    public void StartGame()
    {
        if (!FindBuddy())
        {
            if (menuSubtitle) menuSubtitle.text = "Scan your Home card and open the box first!";
            AudioManager.PlaySound("nope");
            return;
        }

        menu.SetActive(false);
        results.SetActive(false);
        hud.SetActive(true);
        foreach (GameObject g in hideWhilePlaying) if (g) g.SetActive(false);

        // The box Animator keeps switching this object on, so hide the Canvas component instead
        Transform buttons = card.Find("ActionCanvas");
        actionCanvas = buttons ? buttons.GetComponent<Canvas>() : null;
        if (actionCanvas) actionCanvas.enabled = false;

        BuddyCardReactions.Paused = true;
        throwsLeft = throwsPerRound;
        points = 0;
        fetches = 0;
        popText.text = "";
        UpdateHud();
        Hint("Swipe up towards the ring to throw!");
        care.React("Hop", "Fetch time! Throw it!");
        AudioManager.PlaySound("buddyHappy");
        PlaceRing();
        state = State.Aiming;
    }

    // X on the HUD
    public void Quit()
    {
        StopAllCoroutines();
        EndGame();
        hud.SetActive(false);
    }

    public void PlayAgain()
    {
        results.SetActive(false);
        StartGame();
    }

    public void Done()
    {
        results.SetActive(false);
    }

    // ---------- Finding the buddy on the Home card ----------

    private bool FindBuddy()
    {
        cam = Camera.main;
        care = FindFirstObjectByType<BuddyCare>();   // active only = the Home card is in view
        if (care == null || cam == null) return false;

        card = care.transform;
        buddy = care.ActiveBody();
        if (buddy == null || !buddy.gameObject.activeInHierarchy) return false;
        buddyAnim = buddy.GetComponentInChildren<Animator>();
        return true;
    }

    private bool CardLost()
    {
        return card == null || !card.gameObject.activeInHierarchy;
    }

    // ---------- Input ----------

    private void Update()
    {
        if (state == State.Off) return;

        if (CardLost())
        {
            Hint("Point the camera at your Home card!");
            return;
        }

        if (ring)
        {
            // Gentle pulse so the ring reads as a target
            float w = 0.004f + 0.0015f * Mathf.Sin(Time.time * 6f);
            ring.startWidth = ring.endWidth = w;
        }

        if (state != State.Aiming) return;

        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        if (pointer.press.wasPressedThisFrame)
        {
            pressing = !OverUI();
            pressStart = pointer.position.ReadValue();
        }
        else if (pointer.press.wasReleasedThisFrame && pressing)
        {
            pressing = false;
            Vector2 end = pointer.position.ReadValue();
            Vector2 swipe = end - pressStart;
            if (swipe.magnitude >= minSwipePixels && swipe.y > 0f) Throw(end);
            else Hint("Swipe up a bit further to throw!");
        }
    }

    private bool OverUI()
    {
        if (EventSystem.current == null) return false;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            return EventSystem.current.IsPointerOverGameObject(Touchscreen.current.primaryTouch.touchId.ReadValue());
        return EventSystem.current.IsPointerOverGameObject();
    }

    // ---------- Throw ----------

    // The ball lands where the swipe ended, on the table (the card's plane)
    public void Throw(Vector2 screenPoint)
    {
        if (state != State.Aiming || CardLost()) return;

        Plane table = new Plane(card.up, card.position);
        Ray ray = cam.ScreenPointToRay(screenPoint);
        Vector3 landing;
        if (table.Raycast(ray, out float enter)) landing = ray.GetPoint(enter);
        else landing = card.position + Vector3.ProjectOnPlane(cam.transform.forward, card.up).normalized * maxThrowDistance * 1.5f;

        StartCoroutine(ThrowRoutine(card.InverseTransformPoint(landing)));
    }

    private IEnumerator ThrowRoutine(Vector3 landLocal)
    {
        state = State.Busy;
        throwsLeft--;
        UpdateHud();
        Hint("");
        AudioManager.PlaySound("swish");

        landLocal.y = 0f;
        float fromCard = landLocal.magnitude;
        bool tooFar = fromCard > maxThrowDistance;

        if (ball == null) ball = Instantiate(ballPrefab);
        ball.transform.SetParent(card, true);
        ball.SetActive(true);

        // Fly from just below the camera to the landing spot in an arc
        Vector3 start = card.InverseTransformPoint(cam.transform.position + cam.transform.forward * 0.12f - cam.transform.up * 0.05f);
        Vector3 end = landLocal + Vector3.up * ballRadius;
        float height = 0.08f + 0.25f * Vector3.Distance(start, end);
        float flight = Mathf.Clamp(0.45f + Vector3.Distance(start, end), 0.5f, 1f);
        Vector3 spinAxis = Vector3.Cross(Vector3.up, (end - start).normalized);

        for (float t = 0f; t < 1f; t += Time.deltaTime / flight)
        {
            if (CardLost()) yield return new WaitUntil(() => !CardLost());
            Vector3 p = Vector3.Lerp(start, end, t) + Vector3.up * height * 4f * t * (1f - t);
            ball.transform.localPosition = p;
            ball.transform.Rotate(spinAxis, 900f * Time.deltaTime, Space.Self);
            yield return null;
        }

        // Two small bounces and a short roll forward
        Vector3 roll = new Vector3(end.x - start.x, 0f, end.z - start.z).normalized * 0.02f;
        yield return Bounce(end, end + roll * 0.6f, 0.025f, 0.18f);
        yield return Bounce(end + roll * 0.6f, end + roll, 0.01f, 0.12f);

        Vector3 restLocal = ball.transform.localPosition;
        restLocal.y = ballRadius;

        if (tooFar)
        {
            Pop("Too far!", new Color(0.55f, 0.5f, 0.6f));
            AudioManager.PlaySound("nope");
            care.React("", tooFarLine);
            yield return Shrink(ball.transform, 0.4f);
            NextThrowOrEnd();
            yield break;
        }

        float fromRing = Vector2.Distance(new Vector2(restLocal.x, restLocal.z), new Vector2(ringLocal.x, ringLocal.z));
        bool perfect = fromRing <= ringRadius + ballRadius;
        int gained = perfect ? perfectPoints : goodPoints;
        points += gained;
        UpdateHud();

        if (perfect)
        {
            Pop("Perfect! +" + gained, new Color(1f, 0.82f, 0.4f));
            AudioManager.PlaySound("stars");
        }
        else
        {
            Pop("Nice! +" + gained, new Color(0.18f, 0.77f, 0.71f));
        }

        yield return FetchRoutine(restLocal, perfect);
        NextThrowOrEnd();
    }

    private IEnumerator Bounce(Vector3 from, Vector3 to, float height, float time)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            ball.transform.localPosition = Vector3.Lerp(from, to, t) + Vector3.up * height * 4f * t * (1f - t);
            yield return null;
        }
        ball.transform.localPosition = to;
    }

    // ---------- Fetch ----------

    private IEnumerator FetchRoutine(Vector3 ballLocal, bool perfect)
    {
        Transform holder = buddy.parent;                       // Buddy (sits at the card centre)
        Vector3 home = Vector3.zero;
        Quaternion homeRotation = Quaternion.identity;

        Vector3 target = holder.InverseTransformPoint(card.TransformPoint(ballLocal));
        target.y = 0f;
        // Stop just in front of the ball so it ends up between the buddy's paws
        Vector3 approach = target - (target - buddy.localPosition).normalized * carryOffset.z;

        SetWalking(true);
        yield return RunTo(approach, target);

        // Pick it up
        AudioManager.PlaySound("pet");
        ball.transform.SetParent(buddy, false);
        ball.transform.localPosition = carryOffset;
        yield return new WaitForSeconds(0.15f);

        // Bring it back
        yield return RunTo(home, home + (home - buddy.localPosition));

        // Face the player and drop it
        SetWalking(false);
        Vector3 toCam = holder.InverseTransformPoint(cam.transform.position);
        toCam.y = 0f;
        Quaternion face = toCam.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toCam) : homeRotation;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            buddy.localRotation = Quaternion.Slerp(buddy.localRotation, face, Time.deltaTime * turnSpeed);
            yield return null;
        }

        ball.transform.SetParent(card, true);
        Vector3 drop = card.InverseTransformPoint(buddy.TransformPoint(new Vector3(0f, 0f, carryOffset.z + 0.01f)));
        drop.y = ballRadius;
        ball.transform.localPosition = drop;

        fetches++;
        CloudSave.Instance?.ChangeStat("happiness", happinessPerFetch);
        string[] lines = perfect ? perfectLines : goodLines;
        care.React("Hop", lines[Random.Range(0, lines.Length)]);
        AudioManager.PlaySound("buddyHappy");
        yield return new WaitForSeconds(0.7f);

        // Settle back to facing forward
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            buddy.localRotation = Quaternion.Slerp(buddy.localRotation, homeRotation, Time.deltaTime * turnSpeed);
            yield return null;
        }
        buddy.localRotation = homeRotation;
        yield return Shrink(ball.transform, 0.25f);
    }

    private IEnumerator RunTo(Vector3 goal, Vector3 lookAt)
    {
        while (Vector3.Distance(buddy.localPosition, goal) > 0.003f)
        {
            if (CardLost()) yield return new WaitUntil(() => !CardLost());

            Vector3 look = lookAt - buddy.localPosition;
            look.y = 0f;
            if (look.sqrMagnitude > 0.00001f)
                buddy.localRotation = Quaternion.Slerp(buddy.localRotation, Quaternion.LookRotation(look), Time.deltaTime * turnSpeed);

            buddy.localPosition = Vector3.MoveTowards(buddy.localPosition, goal, runSpeed * Time.deltaTime);
            yield return null;
        }
        buddy.localPosition = goal;
    }

    private void SetWalking(bool walking)
    {
        if (buddyAnim) buddyAnim.SetBool("Walking", walking);
    }

    private IEnumerator Shrink(Transform t, float time)
    {
        Vector3 size = t.localScale;
        for (float k = 0f; k < 1f; k += Time.deltaTime / time)
        {
            t.localScale = size * (1f - k);
            yield return null;
        }
        t.gameObject.SetActive(false);
        t.localScale = size;
    }

    // ---------- Round flow ----------

    private void NextThrowOrEnd()
    {
        if (throwsLeft > 0)
        {
            PlaceRing();
            Hint(throwsLeft == 1 ? "Last throw!" : "Swipe to throw again!");
            state = State.Aiming;
        }
        else
        {
            StartCoroutine(ShowResults());
        }
    }

    private IEnumerator ShowResults()
    {
        state = State.Busy;
        yield return new WaitForSeconds(0.6f);

        bool newBest = false;
        int coins = 0;
        if (CloudSave.Instance != null) coins = CloudSave.Instance.FinishFetch(points, out newBest);

        EndGame();
        hud.SetActive(false);

        string name = CloudSave.Instance != null ? CloudSave.Instance.BuddyName : "Your buddy";
        resultTitle.text = points >= throwsPerRound * perfectPoints - 2 ? "Amazing throws!" : name + " had fun!";
        resultPoints.text = points + " pts";
        resultCoins.text = coins > 0 ? "+" + coins : "0";
        resultHappiness.text = "+" + (fetches * happinessPerFetch);
        resultBest.text = newBest ? "New best score!" : "Best: " + (CloudSave.Instance?.Buddy?.fetchBest ?? points) + " pts";
        results.SetActive(true);
        AudioManager.PlaySound(coins > 0 ? "coins" : "stars");
    }

    private void EndGame()
    {
        state = State.Off;
        BuddyCardReactions.Paused = false;
        foreach (GameObject g in hideWhilePlaying) if (g) g.SetActive(true);
        if (actionCanvas) actionCanvas.enabled = true;
        if (ring) ring.gameObject.SetActive(false);
        if (ball) ball.SetActive(false);

        if (buddy != null)
        {
            SetWalking(false);
            buddy.localPosition = Vector3.zero;
            buddy.localRotation = Quaternion.identity;
        }
    }

    // ---------- Ring, HUD ----------

    private void PlaceRing()
    {
        if (ring == null)
        {
            GameObject go = new GameObject("FetchRing");
            ring = go.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 40;
            ring.material = ringMaterial;
            ring.startColor = ring.endColor = ringColour;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a) * ringRadius, 0.001f, Mathf.Sin(a) * ringRadius));
            }
        }

        ring.transform.SetParent(card, false);
        ring.gameObject.SetActive(true);

        // Somewhere around the card, but on the camera's side so it's easy to see
        Vector3 toCam = card.InverseTransformPoint(cam.transform.position);
        float camAngle = Mathf.Atan2(toCam.z, toCam.x);
        float angle = camAngle + Random.Range(-1.6f, 1.6f);
        float distance = Random.Range(ringMinDistance, ringMaxDistance);
        ringLocal = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
        ring.transform.localPosition = ringLocal;
        ring.transform.localRotation = Quaternion.identity;
    }

    private void UpdateHud()
    {
        throwsText.text = "Throws " + (throwsPerRound - throwsLeft) + "/" + throwsPerRound;
        pointsText.text = points + " pts";
    }

    private void Hint(string text)
    {
        if (hintText)
        {
            hintText.text = text;
            hintText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }
    }

    private void Pop(string text, Color colour)
    {
        StopCoroutine(nameof(PopRoutine));
        popText.text = text;
        popText.color = colour;
        StartCoroutine(nameof(PopRoutine));
    }

    private IEnumerator PopRoutine()
    {
        Transform t = popText.transform;
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.25f)
        {
            t.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, 1f + 2.7f * Mathf.Pow(k - 1f, 3f) + 1.7f * Mathf.Pow(k - 1f, 2f));
            yield return null;
        }
        t.localScale = Vector3.one;
        yield return new WaitForSeconds(1.1f);
        popText.text = "";
    }

    private void OnDisable()
    {
        if (state != State.Off) EndGame();
    }
}
