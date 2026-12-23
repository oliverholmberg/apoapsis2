using UnityEngine;
using UnityEngine.UI;

// Interactive tutorial across the first two levels. Each step waits for the player
// to actually do the thing it describes before moving on.
//
// Level 1-1, the basics:
//   Aim      - drag to rotate the launch position (thrust is locked until they do)
//   Position - line the launch up so it passes through the moon's sphere of
//              influence without pointing straight at the moon (thrust stays locked)
//   Launch   - press a thrust button
//   Burn     - make short burns while inside the sphere of influence
//   Orbit    - complete the orbit (and with it the level)
//   Coins    - collect every coin for a perfect
// A second after lift-off the game freezes briefly so the orbit instructions can be read.
// Steps never move backwards once the rocket has launched, and a retry after a crash
// or lost-in-space picks up at the furthest step reached.
//
// Level 1-2, moving between moons (the level has two):
//   Orbit    - launch and orbit a first moon, with the same aim line, ring and
//              thrust-button indicators as level 1-1 (thrust is not locked here)
//   Transfer - once that orbit is complete, hold thrust while the nose points at the
//              other moon to break out and fly into its ring
//   Capture  - orbit the second moon (and with it complete the level)
//   Coins    - collect every coin for a perfect
// A second after the first orbit the game freezes briefly so the transfer step can be
// read (first attempt only).
//
// Each level's tutorial runs until that level has been completed once. Skipping on
// 1-1 skips both; skipping on 1-2 skips just that one.
public class Tutorial : MonoBehaviour
{
    const string DoneKey = "tutorial_complete";                  // level 1-1
    const string TransferDoneKey = "tutorial_transfer_complete"; // level 1-2

    const float AimDegrees = 12f;        // total rotation needed to pass the aim step
    const int BurnsRequired = 2;
    const float ShortBurnSeconds = 0.8f; // a burn only counts if released this quickly
    const float MoonClearance = 0.9f;    // launch line must pass at least this far from the moon's surface
    const float SoiInset = 0.5f;         // ...and at least this far inside the SOI edge
    const float PositionHoldSeconds = 0.4f; // how long the aim must stay good before unlocking thrust
    const float ReadPauseDelay = 1f;     // game time after lift-off before the read pause
    const float ReadPauseSeconds = 8f;   // how long the game freezes so the orbit step can be read
    const float DragHintAboveShip = 60f; // canvas units from the rocket's nose to the drag hint
    const float DoneHoldSeconds = 4f;

    const float CardWidth = 520f;
    const float CardHeight = 250f;
    const float CardPadding = 28f;

    static readonly Color Accent = new Color(0f, 0.8f, 1f);
    static readonly Color Gold = new Color(1f, 0.85f, 0.2f);
    static readonly Color Success = new Color(0.2f, 1f, 0.6f);

    // Session progress, so a retry after a crash doesn't replay steps already learned
    static bool aimLearned;
    static Step furthest = Step.Aim; // level 1-1 only
    static bool transferExplained;   // the 1-2 read pause has already been shown

    // 1 or 2 on the levels that have a tutorial, otherwise 0
    static int CurrentLesson =>
        LevelRegistry.CurrentChapter == 1 && LevelRegistry.CurrentLevel <= 2 ? LevelRegistry.CurrentLevel : 0;

    static string KeyFor(int lesson) => lesson == 2 ? TransferDoneKey : DoneKey;

    public static bool ShouldRun =>
        CurrentLesson != 0 && PlayerPrefs.GetInt(KeyFor(CurrentLesson), 0) == 0;

    // Makes the tutorial show again (handy for testing)
    public static void ResetProgress()
    {
        aimLearned = false;
        furthest = Step.Aim;
        transferExplained = false;
        PlayerPrefs.DeleteKey(DoneKey);
        PlayerPrefs.DeleteKey(TransferDoneKey);
        PlayerPrefs.Save();
    }

    enum Step { Aim, Position, Launch, Burn, Orbit, Transfer, Capture, Coins, Done }
    static readonly Step[] Lesson1Steps = { Step.Aim, Step.Position, Step.Launch, Step.Burn, Step.Orbit, Step.Coins };
    static readonly Step[] Lesson2Steps = { Step.Orbit, Step.Transfer, Step.Capture, Step.Coins };

    int lesson = 1;
    Step step;
    RocketController rocket;
    GameManager gm;
    InputManager input;
    Moon[] moons;

    // Step progress
    float dragged;
    int burns;
    float burnStart = -1f;
    float goodAimTimer;
    float badAimTimer;
    float launchTimer;
    float readPauseRemaining;
    float transferTimer;
    bool transferAligned; // nose points at the next moon: thrusting now makes the transfer
    AimState aim;
    float aimLineLength;
    PauseMenu pauseMenu;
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
    CanvasGroup dragGroup;
    RectTransform dragHint;
    RectTransform dragDot;
    Image dimmer;
    readonly RectTransform[] pulseRects = new RectTransform[2];
    readonly Image[] pulseImages = new Image[2];
    float flash;  // 1 right after a step change, decays to 0
    float nudge;  // 1 when the player presses a locked thrust button, decays to 0

    // World-space highlight around the target moon's sphere of influence
    LineRenderer soiRing;
    Moon soiRingMoon;
    // World-space line showing where the rocket will fly when it launches
    LineRenderer aimLine;

    public void Initialize(RocketController rocketRef, GameManager gmRef, InputManager inputRef)
    {
        rocket = rocketRef;
        gm = gmRef;
        input = inputRef;

        lesson = CurrentLesson == 2 ? 2 : 1;

        BuildUI();

        if (lesson == 2)
        {
            // No thrust lock on the second level: they already know how to launch
            SetStep(Step.Orbit);
        }
        else if (furthest >= Step.Burn)
        {
            // Retry after a crash / lost in space: carry on from where they got to
            SetStep(furthest > Step.Orbit ? Step.Orbit : furthest);
        }
        else
        {
            input.ThrustLocked = true;
            SetStep(aimLearned ? Step.Position : Step.Aim);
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
        aim = rocket.HasLaunched ? AimState.Good : EvaluateAim();

        UpdateReadPause(dt);

        transferAligned = step == Step.Transfer && readPauseRemaining <= 0f && TransferAligned(TargetMoon());

        // Completing the level jumps straight to the coins step, whatever came before
        if (step < Step.Coins && gm.IsLevelComplete)
        {
            MarkDone();
            SetStep(Step.Coins);
        }

        switch (step)
        {
            case Step.Aim:
                dragged += Mathf.Abs(input.DragDelta);
                if (pressed) nudge = 1f; // thrust is locked: point them back at the drag hint
                if (dragged >= AimDegrees)
                {
                    aimLearned = true;
                    SetStep(Step.Position);
                }
                break;

            case Step.Position:
                if (pressed) nudge = 1f;
                goodAimTimer = aim == AimState.Good ? goodAimTimer + dt : 0f;
                if (goodAimTimer >= PositionHoldSeconds)
                {
                    badAimTimer = 0f;
                    input.ThrustLocked = false;
                    SetStep(Step.Launch);
                }
                break;

            case Step.Launch:
                if (!rocket.HasLaunched)
                {
                    // Still on the pad: dragging out of position locks thrust again
                    badAimTimer = aim == AimState.Good ? 0f : badAimTimer + dt;
                    if (badAimTimer > 0.25f)
                    {
                        goodAimTimer = 0f;
                        input.ThrustLocked = true;
                        SetStep(Step.Position);
                    }
                    break;
                }
                // Shortly after lift-off, freeze the game so the orbit step can be read
                launchTimer += Time.deltaTime;
                if (launchTimer >= ReadPauseDelay)
                {
                    SetStep(Step.Burn);
                    BeginReadPause();
                }
                break;

            case Step.Burn:
                if (soiMoon == null || readPauseRemaining > 0f)
                {
                    burnStart = -1f;
                    break;
                }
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
                // Level 1-1 waits for level complete (handled above); on 1-2 the first
                // completed orbit leads into the transfer
                if (lesson == 2 && CompletedMoons() > 0) SetStep(Step.Transfer);
                break;

            case Step.Transfer:
                // Shortly after the first orbit, freeze the game so the step can be read
                if (!transferExplained)
                {
                    transferTimer += Time.deltaTime;
                    if (transferTimer >= ReadPauseDelay)
                    {
                        transferExplained = true;
                        BeginReadPause();
                    }
                }
                if (soiMoon != null && !soiMoon.Completed) SetStep(Step.Capture);
                break;

            case Step.Capture:
                break; // waits for level complete (handled above)

            case Step.Coins:
                if (Coin.Collected >= TotalCoins())
                {
                    finishedPerfect = TotalCoins() > 0;
                    if (lesson == 1)
                    {
                        // No closing card on the first level (the tutorial carries on
                        // in 1-2): the coins card just fades out
                        step = Step.Done;
                        doneTimer = DoneHoldSeconds;
                        break;
                    }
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
        if (lesson == 1 && next > furthest) furthest = next;
        flash = 1f;

        // Steps are numbered straight through both levels: 1-2 carries on where 1-1 ended
        Step[] sequence = lesson == 2 ? Lesson2Steps : Lesson1Steps;
        int index = System.Array.IndexOf(sequence, step);
        int number = index + 1 + (lesson == 2 ? Lesson1Steps.Length : 0);
        int total = Lesson1Steps.Length + Lesson2Steps.Length;
        stepLabel.text = index >= 0 ? $"TUTORIAL  {number}/{total}" : "TUTORIAL";
        titleLabel.color = Accent;

        switch (step)
        {
            case Step.Aim:
                titleLabel.text = "PICK YOUR LAUNCH SPOT";
                bodyLabel.text = "Drag left or right to choose your take-off position.";
                break;
            case Step.Position:
                titleLabel.text = "LINE UP YOUR LAUNCH";
                bodyLabel.text = "Choose a position inside the sphere of influence, but not directly at the moon.";
                break;
            case Step.Launch:
                titleLabel.text = "LIFT OFF";
                bodyLabel.text = "Press and hold one of the thrust buttons to launch.";
                break;
            case Step.Burn:
                titleLabel.text = "ADJUST YOUR ORBIT";
                bodyLabel.text = "Adjust your orbit with short thrust bursts while orbiting the moon.";
                break;
            case Step.Orbit:
                if (lesson == 2)
                {
                    titleLabel.text = "ORBIT THE FIRST MOON";
                    bodyLabel.text = "Line up your launch and lift off, then fly a full circle around a moon using short bursts.";
                    break;
                }
                titleLabel.text = "ORBIT THE MOON";
                bodyLabel.text = "Fly a full circle around it. Orbit all moons to complete a level.";
                break;
            case Step.Transfer:
                titleLabel.text = "TRANSFER BURN";
                bodyLabel.text = "Hold thrust while your rocket points at the next moon to break out of orbit and fly into its ring.";
                break;
            case Step.Capture:
                titleLabel.text = "ORBIT THE SECOND MOON";
                bodyLabel.text = "Release thrust and let its gravity catch you, then fly a full circle around it.";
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
        Color color = Gold;
        switch (step)
        {
            case Step.Position:
                if (aim == AimState.Good) { text = "GOOD - HOLD IT THERE"; color = Success; }
                else if (aim == AimState.TooClose) text = "TOO CLOSE TO THE MOON";
                else text = "OUTSIDE THE RING";
                break;
            case Step.Burn:
                if (readPauseRemaining > 0f)
                    text = $"RESUMING IN  {Mathf.CeilToInt(readPauseRemaining)}";
                break;
            case Step.Transfer:
                if (readPauseRemaining > 0f)
                    text = $"RESUMING IN  {Mathf.CeilToInt(readPauseRemaining)}";
                else if (transferAligned) { text = "THRUST NOW"; color = Success; }
                else text = "LINE UP WITH THE MOON";
                break;
            case Step.Orbit:
            case Step.Capture:
                text = $"MOONS  {CompletedMoons()}/{Moons().Length}";
                break;
            case Step.Coins:
                text = $"COINS  {Mathf.Min(Coin.Collected, TotalCoins())}/{TotalCoins()}";
                break;
        }
        if (progressLabel.text != text) progressLabel.text = text;
        progressLabel.color = color;
    }

    void MarkDone()
    {
        aimLearned = true;
        PlayerPrefs.SetInt(KeyFor(lesson), 1);
        PlayerPrefs.Save();
    }

    void Skip()
    {
        MarkDone();
        // Skipping on the first level skips the whole tutorial, second level included
        PlayerPrefs.SetInt(TransferDoneKey, 1);
        PlayerPrefs.Save();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (readPauseRemaining > 0f) Time.timeScale = 1f;
        if (input != null) input.ThrustLocked = false;
        if (soiRing != null) Destroy(soiRing.gameObject);
        if (aimLine != null) Destroy(aimLine.gameObject);
    }

    // ------------------------------------------------------------ read pause

    void BeginReadPause()
    {
        readPauseRemaining = ReadPauseSeconds;
        pauseMenu = Object.FindFirstObjectByType<PauseMenu>();
        input.ThrustLocked = true; // dims the thrust buttons while the game is frozen
        Time.timeScale = 0f;
    }

    void UpdateReadPause(float dt)
    {
        if (readPauseRemaining <= 0f) return;

        // The pause menu owns the time scale while it is open; wait for it to close
        if (pauseMenu != null && pauseMenu.IsPaused) return;

        readPauseRemaining -= Mathf.Min(dt, 0.1f);
        if (readPauseRemaining > 0f)
        {
            Time.timeScale = 0f; // re-assert: resuming from the pause menu sets it back to 1
            return;
        }

        readPauseRemaining = 0f;
        Time.timeScale = 1f;
        input.ThrustLocked = false;
    }

    // ------------------------------------------------------------------- aim

    enum AimState { Outside, TooClose, Good }

    // Before launch the rocket flies straight along its nose until a moon's gravity
    // takes over, so the launch is judged by how close that line passes to a moon:
    // inside the sphere of influence, but clear of the moon itself.
    AimState EvaluateAim()
    {
        Vector2 origin = rocket.transform.position;
        Vector2 dir = rocket.transform.up;
        AimState best = AimState.Outside;
        aimLineLength = 18f;

        foreach (Moon m in Moons())
        {
            if (m.Completed) continue;
            Vector2 toMoon = (Vector2)m.transform.position - origin;
            float along = Vector2.Dot(toMoon, dir);
            if (along <= 0f) continue; // moon is behind the rocket
            float miss = (toMoon - dir * along).magnitude;
            if (miss >= m.soiRadius) continue;

            // Draw the aim line up to where it enters this sphere of influence
            float entry = along - Mathf.Sqrt(m.soiRadius * m.soiRadius - miss * miss);
            if (entry > 0f) aimLineLength = Mathf.Min(aimLineLength, entry);

            if (miss < m.radius + MoonClearance)
            {
                if (best == AimState.Outside) best = AimState.TooClose;
            }
            else if (miss <= m.soiRadius - SoiInset)
            {
                best = AimState.Good;
            }
        }
        return best;
    }

    // True while the rocket's nose points into the sphere of influence of the moon it
    // still has to orbit, so thrusting now carries it across. Also sizes the aim line.
    bool TransferAligned(Moon target)
    {
        if (target == null) return false;
        Vector2 origin = rocket.transform.position;
        Vector2 dir = rocket.transform.up; // prograde once launched
        Vector2 toMoon = (Vector2)target.transform.position - origin;
        float along = Vector2.Dot(toMoon, dir);
        if (along <= 0f) return false;
        float miss = (toMoon - dir * along).magnitude;
        if (miss > target.soiRadius - SoiInset) return false;

        float entry = along - Mathf.Sqrt(target.soiRadius * target.soiRadius - miss * miss);
        aimLineLength = Mathf.Max(entry, 1f);
        return true;
    }

    int CompletedMoons()
    {
        int done = 0;
        foreach (Moon m in Moons())
            if (m.Completed) done++;
        return done;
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

        // Dim the playfield while the game is frozen for reading
        float dimTarget = readPauseRemaining > 0f ? 0.35f : 0f;
        float dimAlpha = Mathf.MoveTowards(dimmer.color.a, dimTarget, dt * 2f);
        dimmer.color = new Color(0f, 0f, 0.02f, dimAlpha);
        dimmer.enabled = dimAlpha > 0f;

        // Drag hint: a dot gliding left and right just above the ship
        bool prelaunch = !rocket.HasLaunched && !lost;
        bool showDrag = prelaunch && (step == Step.Aim || (step == Step.Position && aim != AimState.Good));
        dragGroup.alpha = Mathf.MoveTowards(dragGroup.alpha, showDrag ? 1f : 0f, dt * 4f);
        if (dragGroup.alpha > 0f)
        {
            var cam = Camera.main;
            if (cam != null)
            {
                float canvasScale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
                Vector3 nose = rocket.transform.position + rocket.transform.up * 0.85f;
                Vector2 screen = cam.WorldToScreenPoint(nose);
                dragHint.anchoredPosition = screen / canvasScale + new Vector2(0f, DragHintAboveShip);
            }
            dragDot.anchoredPosition = new Vector2(Mathf.Sin(t * 2.2f) * 190f, 0f);
            float s = 1f + 0.25f * nudge;
            dragHint.localScale = new Vector3(s, s, 1f);
        }

        // Aim line from the ship along its launch direction
        // (before launch), or along its heading while a transfer burn is lined up
        bool launchAim = step == Step.Position || step == Step.Launch || (lesson == 2 && step == Step.Orbit);
        bool showAim = (prelaunch && launchAim) || (transferAligned && !lost);
        if (showAim && aimLine == null) aimLine = CreateAimLine();
        if (aimLine != null)
        {
            aimLine.enabled = showAim;
            if (showAim)
            {
                Vector3 from = rocket.transform.position + rocket.transform.up * 0.9f;
                Vector3 to = rocket.transform.position + rocket.transform.up * Mathf.Max(aimLineLength, 1f);
                aimLine.SetPosition(0, from);
                aimLine.SetPosition(1, to);
                Color lineColor = aim == AimState.Good ? Success : new Color(1f, 0.45f, 0.3f);
                aimLine.startColor = new Color(lineColor.r, lineColor.g, lineColor.b, 0.25f);
                aimLine.endColor = new Color(lineColor.r, lineColor.g, lineColor.b, 0.9f);
            }
        }

        // Expanding rings over the thrust buttons
        bool showPulse = !lost && !thrustHeld &&
            ((launchAim && step != Step.Position && !rocket.HasLaunched) ||
             (step == Step.Burn && soiMoon != null && readPauseRemaining <= 0f) ||
             transferAligned);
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
        bool ringStep = step == Step.Position || step == Step.Launch || step == Step.Orbit ||
            step == Step.Transfer || step == Step.Capture || (step == Step.Burn && soiMoon == null);
        Moon target = !lost && ringStep ? TargetMoon() : null;
        // Pulses harder while the rocket still has to get there
        bool approaching = step == Step.Position || step == Step.Launch || (step == Step.Burn && soiMoon == null) ||
            (lesson == 2 && ringStep && soiMoon != target);
        if (target != soiRingMoon)
        {
            if (soiRing != null) Destroy(soiRing.gameObject);
            soiRing = null;
            soiRingMoon = target;
            if (target != null) soiRing = CreateSoiRing(target);
        }
        if (soiRing != null)
        {
            float alpha = approaching
                ? 0.35f + 0.45f * (0.5f + 0.5f * Mathf.Sin(t * 5f))
                : 0.2f + 0.15f * (0.5f + 0.5f * Mathf.Sin(t * 3f));
            Color ringColor = (prelaunch && aim == AimState.Good) || transferAligned ? Success : Accent;
            var c = new Color(ringColor.r, ringColor.g, ringColor.b, alpha);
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

    static LineRenderer CreateAimLine()
    {
        // Its own root object: the tutorial's transform is driven by the overlay canvas
        var obj = new GameObject("TutorialAimLine");
        var lr = obj.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.startWidth = 0.06f;
        lr.endWidth = 0.06f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.sortingOrder = 4;
        return lr;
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

        // Full-screen dimmer shown during the read pause (under everything else here)
        dimmer = AddImage(transform, "Dimmer", null, Color.clear);
        dimmer.type = Image.Type.Simple;
        dimmer.enabled = false;
        Stretch(dimmer.rectTransform, Vector2.zero);
        dimmer.transform.SetAsFirstSibling();

        BuildDragHint(bodyFont);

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

    void BuildDragHint(Font font)
    {
        var obj = new GameObject("DragHint");
        obj.transform.SetParent(transform, false);
        dragHint = obj.AddComponent<RectTransform>();
        // Anchored to the screen's bottom-left so it can follow the rocket's screen position
        dragHint.anchorMin = dragHint.anchorMax = Vector2.zero;
        dragHint.pivot = new Vector2(0.5f, 0.5f);
        dragHint.sizeDelta = new Vector2(560f, 140f);
        dragGroup = obj.AddComponent<CanvasGroup>();
        dragGroup.alpha = 0f;
        dragGroup.blocksRaycasts = false;
        dragGroup.interactable = false;

        var track = AddImage(dragHint, "Track", null, new Color(1f, 1f, 1f, 0.25f));
        track.type = Image.Type.Simple;
        Place(track.rectTransform, Vector2.zero, new Vector2(400f, 4f));

        var leftArrow = AddText(dragHint, "Left", font, 54, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
        leftArrow.text = "<";
        Place(leftArrow.rectTransform, new Vector2(-245f, 0f), new Vector2(60f, 70f));

        var rightArrow = AddText(dragHint, "Right", font, 54, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
        rightArrow.text = ">";
        Place(rightArrow.rectTransform, new Vector2(245f, 0f), new Vector2(60f, 70f));

        var dotObj = new GameObject("Dot");
        dotObj.transform.SetParent(dragHint, false);
        dragDot = dotObj.AddComponent<RectTransform>();
        Place(dragDot, Vector2.zero, new Vector2(70f, 70f));
        ThrustButtons.AddLayer(dragDot, "Fill", ThrustButtons.DiscSprite, new Color(Accent.r, Accent.g, Accent.b, 0.45f), 1f);
        ThrustButtons.AddLayer(dragDot, "Ring", ThrustButtons.RingSprite, Color.white, 1f);

        // Label sits above the track so the track itself stays close to the ship
        var label = AddText(dragHint, "Label", font, 24, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
        label.text = "DRAG";
        Place(label.rectTransform, new Vector2(0f, 58f), new Vector2(300f, 34f));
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
