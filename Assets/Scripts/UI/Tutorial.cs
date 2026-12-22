using UnityEngine;
using UnityEngine.UI;

// Interactive first-level tutorial. Each step waits for the player to actually do
// the thing it describes before moving on:
//   Aim    - swipe to rotate the launch position (thrust is locked until they do)
//   Launch - press a thrust button
//   Reach  - fly into the moon's sphere of influence
//   Burn   - make short burns while inside it
//   Orbit  - complete the orbit (and with it the level)
//   Coins  - collect every coin for a perfect
// Runs on level 1-1 until the level has been completed (or the tutorial skipped) once.
public class Tutorial : MonoBehaviour
{
    const string DoneKey = "tutorial_complete";

    const float AimDegrees = 12f;        // total rotation needed to pass the aim step
    const int BurnsRequired = 2;
    const float ShortBurnSeconds = 0.8f; // a burn only counts if released this quickly
    const float LeftSoiGrace = 0.75f;    // time outside the SOI before falling back to "reach"
    const float DoneHoldSeconds = 4f;

    const float CardWidth = 520f;
    const float CardHeight = 250f;
    const float CardPadding = 28f;

    static readonly Color Accent = new Color(0f, 0.8f, 1f);
    static readonly Color Gold = new Color(1f, 0.85f, 0.2f);
    static readonly Color Success = new Color(0.2f, 1f, 0.6f);

    // The aim gate only applies once per session: retries after a crash start at launch
    static bool aimLearned;

    public static bool ShouldRun =>
        LevelRegistry.CurrentChapter == 1 && LevelRegistry.CurrentLevel == 1 &&
        PlayerPrefs.GetInt(DoneKey, 0) == 0;

    // Makes the tutorial show again (handy for testing)
    public static void ResetProgress()
    {
        aimLearned = false;
        PlayerPrefs.DeleteKey(DoneKey);
        PlayerPrefs.Save();
    }

    enum Step { Aim, Launch, Reach, Burn, Orbit, Coins, Done }
    const int NumberedSteps = 6; // Aim..Coins

    Step step;
    RocketController rocket;
    GameManager gm;
    InputManager input;
    Moon[] moons;

    // Step progress
    float swiped;
    int burns;
    float burnStart = -1f;
    float outsideSoiTimer;
    float doneTimer;
    bool prevThrustHeld;
    bool finishedPerfect;

    // UI
    Canvas canvas;
    RectTransform card;
    CanvasGroup cardGroup;
    Image border;
    Text stepLabel, titleLabel, bodyLabel, progressLabel;
    GameObject skipButton;
    CanvasGroup swipeGroup;
    RectTransform swipeDot;
    readonly RectTransform[] pulseRects = new RectTransform[2];
    readonly Image[] pulseImages = new Image[2];
    float flash;  // 1 right after a step change, decays to 0
    float nudge;  // 1 when the player presses a locked thrust button, decays to 0

    // World-space highlight around the target moon's sphere of influence
    LineRenderer soiRing;
    Moon soiRingMoon;

    public void Initialize(RocketController rocketRef, GameManager gmRef, InputManager inputRef)
    {
        rocket = rocketRef;
        gm = gmRef;
        input = inputRef;

        BuildUI();

        if (aimLearned)
        {
            SetStep(Step.Launch);
        }
        else
        {
            input.ThrustLocked = true;
            SetStep(Step.Aim);
        }
        flash = 0f;
    }

    // ------------------------------------------------------------------ logic

    void Update()
    {
        if (rocket == null || gm == null || input == null) return;

        float dt = Time.unscaledDeltaTime;
        bool thrustHeld = input.IsThrustingTouch || input.IsThrustingKeyboard;
        bool pressed = thrustHeld && !prevThrustHeld;
        bool released = !thrustHeld && prevThrustHeld;
        prevThrustHeld = thrustHeld;

        Moon soiMoon = CurrentSoiMoon();

        // Completing the level jumps straight to the coins step, whatever came before
        if (step < Step.Coins && gm.IsLevelComplete)
        {
            MarkDone();
            SetStep(Step.Coins);
        }

        switch (step)
        {
            case Step.Aim:
                swiped += Mathf.Abs(input.DragDelta);
                if (pressed) nudge = 1f; // thrust is locked: point them back at the swipe hint
                if (swiped >= AimDegrees)
                {
                    aimLearned = true;
                    input.ThrustLocked = false;
                    SetStep(Step.Launch);
                }
                break;

            case Step.Launch:
                if (rocket.HasLaunched) SetStep(Step.Reach);
                break;

            case Step.Reach:
                if (soiMoon != null)
                {
                    outsideSoiTimer = 0f;
                    burnStart = -1f;
                    SetStep(burns >= BurnsRequired ? Step.Orbit : Step.Burn);
                }
                break;

            case Step.Burn:
                if (soiMoon == null)
                {
                    burnStart = -1f;
                    outsideSoiTimer += Time.deltaTime;
                    if (outsideSoiTimer > LeftSoiGrace) SetStep(Step.Reach);
                    break;
                }
                outsideSoiTimer = 0f;
                if (pressed) burnStart = Time.time;
                if (released && burnStart >= 0f)
                {
                    if (Time.time - burnStart <= ShortBurnSeconds)
                    {
                        burns++;
                        flash = 0.6f;
                    }
                    burnStart = -1f;
                }
                if (burns >= BurnsRequired) SetStep(Step.Orbit);
                break;

            case Step.Orbit:
                break; // waits for level complete (handled above)

            case Step.Coins:
                if (Coin.Collected >= TotalCoins())
                {
                    finishedPerfect = TotalCoins() > 0;
                    SetStep(Step.Done);
                }
                break;

            case Step.Done:
                doneTimer += dt;
                if (doneTimer > DoneHoldSeconds + 1f)
                {
                    Destroy(gameObject);
                    return;
                }
                break;
        }

        RefreshProgress();
        Animate(dt, thrustHeld, soiMoon);
    }

    void SetStep(Step next)
    {
        step = next;
        flash = 1f;

        int number = Mathf.Min((int)step + 1, NumberedSteps);
        stepLabel.text = step == Step.Done ? "TUTORIAL" : $"TUTORIAL  {number}/{NumberedSteps}";
        titleLabel.color = Accent;

        switch (step)
        {
            case Step.Aim:
                titleLabel.text = "PICK YOUR LAUNCH SPOT";
                bodyLabel.text = "Swipe left or right to choose your take-off position on the planet.";
                break;
            case Step.Launch:
                titleLabel.text = "LIFT OFF";
                bodyLabel.text = "Press and hold one of the thrust buttons to launch.";
                break;
            case Step.Reach:
                titleLabel.text = "FLY TO THE MOON";
                bodyLabel.text = "Hold thrust to speed up, release to coast. Fly into the ring around the moon.";
                break;
            case Step.Burn:
                titleLabel.text = "ADJUST YOUR ORBIT";
                bodyLabel.text = "Tap thrust in short burns to shape your orbit while circling the moon.";
                break;
            case Step.Orbit:
                titleLabel.text = "ORBIT THE MOON";
                bodyLabel.text = "Fly a full circle around it. Orbit all moons to complete a level.";
                break;
            case Step.Coins:
                titleLabel.text = "GO FOR PERFECT";
                titleLabel.color = Success;
                bodyLabel.text = "Level complete! Keep flying and collect all the coins to achieve a PERFECT.";
                break;
            case Step.Done:
                titleLabel.text = finishedPerfect ? "PERFECT!" : "TUTORIAL COMPLETE";
                titleLabel.color = Gold;
                bodyLabel.text = "That's everything. You're ready to fly.";
                skipButton.SetActive(false);
                break;
        }

        RefreshProgress();
    }

    void RefreshProgress()
    {
        string text = "";
        switch (step)
        {
            case Step.Burn:
                text = $"BURNS  {Mathf.Min(burns, BurnsRequired)}/{BurnsRequired}";
                break;
            case Step.Orbit:
                int done = 0, total = 0;
                foreach (Moon m in Moons())
                {
                    total++;
                    if (m.Completed) done++;
                }
                text = $"MOONS  {done}/{total}";
                break;
            case Step.Coins:
                text = $"COINS  {Mathf.Min(Coin.Collected, TotalCoins())}/{TotalCoins()}";
                break;
        }
        if (progressLabel.text != text) progressLabel.text = text;
    }

    void MarkDone()
    {
        aimLearned = true;
        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.Save();
    }

    void Skip()
    {
        MarkDone();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (input != null) input.ThrustLocked = false;
        if (soiRing != null) Destroy(soiRing.gameObject);
    }

    // The moon list is fetched lazily: on a restart the previous level's moons are
    // still pending destruction during the frame this object is created.
    Moon[] Moons()
    {
        bool stale = moons == null || moons.Length == 0;
        if (!stale)
        {
            foreach (Moon m in moons)
                if (m == null) { stale = true; break; }
        }
        if (stale) moons = Object.FindObjectsByType<Moon>(FindObjectsSortMode.None);
        return moons;
    }

    int TotalCoins()
    {
        int total = 0;
        foreach (Moon m in Moons()) total += m.coinCount;
        return total;
    }

    Moon CurrentSoiMoon()
    {
        foreach (Moon m in Moons())
        {
            if (Vector2.Distance(rocket.transform.position, m.transform.position) < m.soiRadius)
                return m;
        }
        return null;
    }

    // Nearest moon that still needs orbiting
    Moon TargetMoon()
    {
        Moon best = null;
        float bestDist = float.MaxValue;
        foreach (Moon m in Moons())
        {
            if (m.Completed) continue;
            float d = Vector2.Distance(rocket.transform.position, m.transform.position);
            if (d < bestDist) { bestDist = d; best = m; }
        }
        return best;
    }

    // -------------------------------------------------------------- animation

    void Animate(float dt, bool thrustHeld, Moon soiMoon)
    {
        float t = Time.unscaledTime;
        flash = Mathf.MoveTowards(flash, 0f, dt * 2f);
        nudge = Mathf.MoveTowards(nudge, 0f, dt * 2.5f);

        LayoutToSafeArea();

        // Hide everything behind the crash / lost banners, and fade out when finished
        bool lost = StateOverlay.IsShowing && !gm.IsLevelComplete;
        bool fadingOut = step == Step.Done && doneTimer > DoneHoldSeconds;
        float cardTarget = lost || fadingOut ? 0f : 1f;
        cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, cardTarget, dt * 4f);
        cardGroup.blocksRaycasts = cardTarget > 0f;

        float pop = 1f + 0.05f * flash;
        card.localScale = new Vector3(pop, pop, 1f);
        Color borderColor = Color.Lerp(new Color(Accent.r, Accent.g, Accent.b, 0.45f), Color.white, flash);
        border.color = Color.Lerp(borderColor, Gold, nudge);

        // Swipe hint: a dot gliding left and right across the middle of the screen
        bool showSwipe = step == Step.Aim && !lost;
        swipeGroup.alpha = Mathf.MoveTowards(swipeGroup.alpha, showSwipe ? 1f : 0f, dt * 4f);
        if (swipeGroup.alpha > 0f)
        {
            swipeDot.anchoredPosition = new Vector2(Mathf.Sin(t * 2.2f) * 190f, 0f);
            float s = 1f + 0.25f * nudge;
            swipeGroup.transform.localScale = new Vector3(s, s, 1f);
        }

        // Expanding rings over the thrust buttons
        bool showPulse = !lost && !thrustHeld &&
            (step == Step.Launch || (step == Step.Burn && soiMoon != null));
        float phase = Mathf.Repeat(t * 1.1f, 1f);
        for (int i = 0; i < pulseRects.Length; i++)
        {
            pulseImages[i].enabled = showPulse;
            if (!showPulse) continue;
            float scale = 1f + 0.7f * phase;
            pulseRects[i].localScale = new Vector3(scale, scale, 1f);
            pulseImages[i].color = new Color(Accent.r, Accent.g, Accent.b, (1f - phase) * 0.9f);
        }

        // Pulsing ring on the moon's sphere of influence
        Moon target = !lost && (step == Step.Reach || step == Step.Orbit) ? TargetMoon() : null;
        if (target != soiRingMoon)
        {
            if (soiRing != null) Destroy(soiRing.gameObject);
            soiRing = null;
            soiRingMoon = target;
            if (target != null) soiRing = CreateSoiRing(target);
        }
        if (soiRing != null)
        {
            float alpha = step == Step.Reach
                ? 0.35f + 0.45f * (0.5f + 0.5f * Mathf.Sin(t * 5f))
                : 0.2f + 0.15f * (0.5f + 0.5f * Mathf.Sin(t * 3f));
            var c = new Color(Accent.r, Accent.g, Accent.b, alpha);
            soiRing.startColor = c;
            soiRing.endColor = c;
        }
    }

    static LineRenderer CreateSoiRing(Moon moon)
    {
        var obj = new GameObject("TutorialSOIHighlight");
        obj.transform.SetParent(moon.transform, false);
        var circle = obj.AddComponent<CircleRenderer>();
        circle.radius = moon.soiRadius;
        circle.color = Color.white; // tinted per frame through the line's vertex colors
        circle.lineWidth = 0.12f;
        circle.segments = 96;
        circle.sortingOrder = 3;
        circle.Initialize();
        return obj.GetComponent<LineRenderer>();
    }

    // Keeps the card and button pulses inside the safe area (notch, rounded corners).
    void LayoutToSafeArea()
    {
        float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        Rect safe = Screen.safeArea;
        float left = safe.xMin / scale;
        float right = (Screen.width - safe.xMax) / scale;
        float bottom = safe.yMin / scale;

        card.anchoredPosition = new Vector2(left + ThrustButtons.EdgeMargin, 0f);

        float offset = ThrustButtons.EdgeMargin + ThrustButtons.ButtonSize * 0.5f;
        pulseRects[0].anchoredPosition = new Vector2(left + offset, bottom + offset);
        pulseRects[1].anchoredPosition = new Vector2(-(right + offset), bottom + offset);
    }

    // --------------------------------------------------------------------- UI

    void BuildUI()
    {
        var titleFont = Resources.Load<Font>("Fonts/Orbitron-Bold");
        var bodyFont = Resources.Load<Font>("Fonts/Orbitron-Regular");

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60; // above the thrust buttons (50), below the banners (100+)
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        gameObject.AddComponent<GraphicRaycaster>(); // only the skip button is a raycast target

        // Button pulses (drawn first so the card sits on top if they ever overlap)
        pulseRects[0] = CreatePulse("PulseLeft", 0f);
        pulseRects[1] = CreatePulse("PulseRight", 1f);

        BuildSwipeHint(bodyFont);

        // Instruction card on the left edge, between the pause and thrust buttons,
        // which keeps it clear of the flight path up the middle of the screen
        var cardObj = new GameObject("Card");
        cardObj.transform.SetParent(transform, false);
        card = cardObj.AddComponent<RectTransform>();
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0f, 0.5f);
        card.sizeDelta = new Vector2(CardWidth, CardHeight);
        cardGroup = cardObj.AddComponent<CanvasGroup>();

        var glow = AddImage(card, "Glow", UIHelper.GenerateRoundedRect(128, 64, 24, true),
            new Color(Accent.r, Accent.g, Accent.b, 0.12f));
        Stretch(glow.rectTransform, new Vector2(60, 60));

        var box = AddImage(card, "Box", UIHelper.GenerateRoundedRect(128, 64, 20, false),
            new Color(0.03f, 0.03f, 0.1f, 0.8f));
        Stretch(box.rectTransform, Vector2.zero);

        border = AddImage(card, "Border", UIHelper.GenerateRoundedRectBorder(128, 64, 20, 3),
            new Color(Accent.r, Accent.g, Accent.b, 0.45f));
        Stretch(border.rectTransform, Vector2.zero);

        float textWidth = CardWidth - CardPadding * 2f;

        stepLabel = AddText(card, "Step", bodyFont, 18, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleLeft);
        PlaceTopLeft(stepLabel.rectTransform, new Vector2(CardPadding, -20f), new Vector2(textWidth, 24f));

        titleLabel = AddText(card, "Title", titleFont, 30, Accent, TextAnchor.MiddleLeft);
        titleLabel.fontStyle = FontStyle.Bold;
        titleLabel.resizeTextForBestFit = true; // long titles shrink instead of spilling out
        titleLabel.resizeTextMinSize = 18;
        titleLabel.resizeTextMaxSize = 30;
        PlaceTopLeft(titleLabel.rectTransform, new Vector2(CardPadding, -48f), new Vector2(textWidth, 42f));

        bodyLabel = AddText(card, "Body", bodyFont, 22, Color.white, TextAnchor.UpperLeft);
        bodyLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyLabel.resizeTextForBestFit = true;
        bodyLabel.resizeTextMinSize = 16;
        bodyLabel.resizeTextMaxSize = 22;
        PlaceTopLeft(bodyLabel.rectTransform, new Vector2(CardPadding, -98f), new Vector2(textWidth, 88f));

        progressLabel = AddText(card, "Progress", titleFont, 22, Gold, TextAnchor.MiddleLeft);
        progressLabel.fontStyle = FontStyle.Bold;
        var progressRect = progressLabel.rectTransform;
        progressRect.anchorMin = progressRect.anchorMax = progressRect.pivot = Vector2.zero;
        progressRect.anchoredPosition = new Vector2(CardPadding, 20f);
        progressRect.sizeDelta = new Vector2(300f, 40f);

        skipButton = BuildSkipButton(bodyFont);
    }

    RectTransform CreatePulse(string name, float anchorX)
    {
        var img = AddImage(transform, name, ThrustButtons.RingSprite, Color.clear);
        img.type = Image.Type.Simple;
        img.enabled = false;
        var rect = img.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(anchorX, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(ThrustButtons.ButtonSize, ThrustButtons.ButtonSize);
        pulseImages[anchorX < 0.5f ? 0 : 1] = img;
        return rect;
    }

    void BuildSwipeHint(Font font)
    {
        var obj = new GameObject("SwipeHint");
        obj.transform.SetParent(transform, false);
        var rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(560f, 140f);
        swipeGroup = obj.AddComponent<CanvasGroup>();
        swipeGroup.alpha = 0f;
        swipeGroup.blocksRaycasts = false;
        swipeGroup.interactable = false;

        var track = AddImage(rect, "Track", null, new Color(1f, 1f, 1f, 0.25f));
        track.type = Image.Type.Simple;
        Place(track.rectTransform, Vector2.zero, new Vector2(400f, 4f));

        var leftArrow = AddText(rect, "Left", font, 54, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
        leftArrow.text = "<";
        Place(leftArrow.rectTransform, new Vector2(-245f, 0f), new Vector2(60f, 70f));

        var rightArrow = AddText(rect, "Right", font, 54, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
        rightArrow.text = ">";
        Place(rightArrow.rectTransform, new Vector2(245f, 0f), new Vector2(60f, 70f));

        var dotObj = new GameObject("Dot");
        dotObj.transform.SetParent(rect, false);
        swipeDot = dotObj.AddComponent<RectTransform>();
        Place(swipeDot, Vector2.zero, new Vector2(70f, 70f));
        ThrustButtons.AddLayer(swipeDot, "Fill", ThrustButtons.DiscSprite, new Color(Accent.r, Accent.g, Accent.b, 0.45f), 1f);
        ThrustButtons.AddLayer(swipeDot, "Ring", ThrustButtons.RingSprite, Color.white, 1f);

        var label = AddText(rect, "Label", font, 24, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
        label.text = "SWIPE";
        Place(label.rectTransform, new Vector2(0f, -62f), new Vector2(300f, 34f));
    }

    GameObject BuildSkipButton(Font font)
    {
        var img = AddImage(card, "SkipButton", UIHelper.GenerateRoundedRect(64, 32, 12, false),
            new Color(1f, 1f, 1f, 0.12f));
        img.raycastTarget = true;
        var rect = img.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-20f, 18f);
        rect.sizeDelta = new Vector2(120f, 44f);

        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(Skip);

        var label = AddText(rect, "Label", font, 20, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);
        label.text = "SKIP";
        Stretch(label.rectTransform, Vector2.zero);

        return img.gameObject;
    }

    static Image AddImage(Transform parent, string name, Sprite sprite, Color color)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        var img = obj.AddComponent<Image>();
        img.sprite = sprite;
        if (sprite != null) img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Text AddText(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        var text = obj.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static void Stretch(RectTransform rect, Vector2 grow)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = grow;
    }

    static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void PlaceTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
