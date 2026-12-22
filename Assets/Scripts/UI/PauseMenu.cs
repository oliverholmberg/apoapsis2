using UnityEngine;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    Canvas canvas;
    CanvasGroup group;
    GameObject panel;
    bool paused;
    Font titleFont;
    Font bodyFont;

    // Same size and safe-area margin as the thrust buttons
    const float PauseButtonSize = ThrustButtons.ButtonSize;
    const float PauseEdgeMargin = ThrustButtons.EdgeMargin;

    GameObject pauseIcon;
    RectTransform pauseIconRect;
    Image pauseFill, pauseRing, pauseBars;
    bool pauseIconPressed;
    RectTransform banner;
    Text scoreLabel;

    public bool IsPaused => paused;

    public void Initialize()
    {
        titleFont = Resources.Load<Font>("Fonts/Orbitron-Bold");
        bodyFont = Resources.Load<Font>("Fonts/Orbitron-Regular");

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        gameObject.AddComponent<GraphicRaycaster>();

        // Pause button (outside panel): same disc + ring look as the thrust buttons
        var iconObj = new GameObject("PauseIcon");
        iconObj.transform.SetParent(transform, false);
        pauseIconRect = iconObj.AddComponent<RectTransform>();
        pauseIconRect.anchorMin = new Vector2(0f, 1f);
        pauseIconRect.anchorMax = new Vector2(0f, 1f);
        pauseIconRect.pivot = new Vector2(0.5f, 0.5f);
        pauseIconRect.sizeDelta = new Vector2(PauseButtonSize, PauseButtonSize);
        pauseFill = ThrustButtons.AddLayer(iconObj.transform, "Fill", ThrustButtons.DiscSprite, ThrustButtons.FillIdle, 1f);
        pauseRing = ThrustButtons.AddLayer(iconObj.transform, "Ring", ThrustButtons.RingSprite, ThrustButtons.RingIdle, 1f);
        pauseBars = ThrustButtons.AddLayer(iconObj.transform, "Bars", GeneratePauseIcon(), ThrustButtons.ArrowIdle, 0.5f);
        pauseFill.raycastTarget = true; // the disc is the tap target
        var iconBtn = iconObj.AddComponent<Button>();
        iconBtn.targetGraphic = pauseFill;
        iconBtn.transition = Selectable.Transition.None; // pressed look is driven in Update
        iconBtn.onClick.AddListener(() => Pause());
        iconObj.AddComponent<PressTracker>().menu = this;
        LayoutPauseIcon();
        pauseIcon = iconObj;

        // Darkener
        panel = new GameObject("Panel");
        panel.transform.SetParent(transform, false);
        var panelRect = panel.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.sizeDelta = Vector2.zero;
        var panelImg = panel.AddComponent<Image>();
        panelImg.color = new Color(0f, 0f, 0.02f, 0.35f);

        group = panel.AddComponent<CanvasGroup>();
        group.alpha = 1f;

        // Slim banner pinned to the top edge, matching the win / lose banners
        var bannerObj = new GameObject("Banner");
        bannerObj.transform.SetParent(panel.transform, false);
        banner = bannerObj.AddComponent<RectTransform>();
        UIHelper.PinBannerToTop(banner, canvas);

        // Glow
        var glowObj = new GameObject("Glow");
        glowObj.transform.SetParent(banner, false);
        var glowRect = glowObj.AddComponent<RectTransform>();
        glowRect.anchorMin = Vector2.zero;
        glowRect.anchorMax = Vector2.one;
        glowRect.sizeDelta = new Vector2(70, 80);
        var glowImg = glowObj.AddComponent<Image>();
        glowImg.sprite = UIHelper.GenerateRoundedRect(128, 64, 24, true);
        glowImg.type = Image.Type.Sliced;
        glowImg.color = new Color(0f, 0.6f, 1f, 0.1f);
        glowImg.raycastTarget = false;

        // Box
        var box = new GameObject("Box");
        box.transform.SetParent(banner, false);
        var boxRect = box.AddComponent<RectTransform>();
        boxRect.anchorMin = Vector2.zero;
        boxRect.anchorMax = Vector2.one;
        boxRect.sizeDelta = Vector2.zero;
        var boxImg = box.AddComponent<Image>();
        boxImg.sprite = UIHelper.GenerateRoundedRect(128, 64, 20, false);
        boxImg.type = Image.Type.Sliced;
        boxImg.color = new Color(0.03f, 0.03f, 0.1f, 0.9f);

        // Border
        var borderObj = new GameObject("Border");
        borderObj.transform.SetParent(box.transform, false);
        var borderRect = borderObj.AddComponent<RectTransform>();
        borderRect.anchorMin = Vector2.zero;
        borderRect.anchorMax = Vector2.one;
        borderRect.sizeDelta = Vector2.zero;
        var borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = UIHelper.GenerateRoundedRectBorder(128, 64, 20, 3);
        borderImg.type = Image.Type.Sliced;
        borderImg.color = new Color(0f, 0.6f, 1f, 0.3f);

        borderImg.raycastTarget = false;

        var titleLabel = CreateLabel(box.transform, "Title", titleFont, "PAUSED", new Vector2(0f, 20f), 32);
        titleLabel.fontStyle = FontStyle.Bold;
        titleLabel.color = new Color(0.6f, 0.7f, 1f);
        scoreLabel = CreateLabel(box.transform, "Score", bodyFont, "", new Vector2(0f, -24f), 22);
        scoreLabel.color = new Color(1f, 0.85f, 0.2f);

        // Buttons: a wide RESUME on the left, RESTART + QUIT on the right
        var resume = CreateButton(box.transform, "RESUME", new Color(0.1f, 0.5f, 0.3f, 0.9f), () => Resume());
        var restart = CreateButton(box.transform, "RESTART", new Color(0.1f, 0.4f, 0.8f, 0.9f), () => { Resume(); SceneBootstrap.Reset(); });
        var quit = CreateButton(box.transform, "QUIT", new Color(0.5f, 0.15f, 0.15f, 0.9f), () => { Resume(); SceneBootstrap.ShowMenu(); });
        UIHelper.PlaceBannerButton(resume, -1, 0, true);
        UIHelper.PlaceBannerButton(restart, 1, 1, false);
        UIHelper.PlaceBannerButton(quit, 1, 0, false);

        panel.SetActive(false);
    }

    Text CreateLabel(Transform parent, string name, Font font, string content, Vector2 pos, int fontSize)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        var text = obj.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        var rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(500, 44);
        return text;
    }

    GameObject CreateButton(Transform parent, string label, Color color, UnityEngine.Events.UnityAction action)
    {
        var btnObj = new GameObject(label + "Btn");
        btnObj.transform.SetParent(parent, false);
        var btnRect = btnObj.AddComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0.5f);
        btnRect.anchorMax = new Vector2(0.5f, 0.5f);

        var btnImg = btnObj.AddComponent<Image>();
        btnImg.sprite = UIHelper.GenerateRoundedRect(64, 32, 12, false);
        btnImg.type = Image.Type.Sliced;
        btnImg.color = color;

        var btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = btnImg;
        var colors = btn.colors;
        colors.normalColor = color;
        colors.highlightedColor = new Color(Mathf.Min(color.r + 0.15f, 1f), Mathf.Min(color.g + 0.15f, 1f), Mathf.Min(color.b + 0.15f, 1f), 1f);
        colors.pressedColor = new Color(color.r * 0.7f, color.g * 0.7f, color.b * 0.7f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(action);

        // Border
        var bdrObj = new GameObject("Border");
        bdrObj.transform.SetParent(btnObj.transform, false);
        var bdrRect = bdrObj.AddComponent<RectTransform>();
        bdrRect.anchorMin = Vector2.zero;
        bdrRect.anchorMax = Vector2.one;
        bdrRect.sizeDelta = Vector2.zero;
        var bdrImg = bdrObj.AddComponent<Image>();
        bdrImg.sprite = UIHelper.GenerateRoundedRectBorder(64, 32, 12, 2);
        bdrImg.type = Image.Type.Sliced;
        bdrImg.color = new Color(colors.highlightedColor.r, colors.highlightedColor.g, colors.highlightedColor.b, 0.4f);
        bdrImg.raycastTarget = false;

        // Label
        var lblObj = new GameObject("Label");
        lblObj.transform.SetParent(btnObj.transform, false);
        var lbl = lblObj.AddComponent<Text>();
        lbl.font = bodyFont;
        lbl.text = label;
        lbl.fontSize = 24;
        lbl.fontStyle = FontStyle.Bold;
        lbl.alignment = TextAnchor.MiddleCenter;
        lbl.color = Color.white;
        lbl.raycastTarget = false;
        var lblRect = lblObj.GetComponent<RectTransform>();
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.sizeDelta = Vector2.zero;

        return btnObj;
    }

    void Update()
    {
        // No pausing once the win / lose banner is up — it owns the top of the screen
        bool blocked = StateOverlay.IsShowing;
        if (pauseIcon.activeSelf == blocked)
        {
            pauseIcon.SetActive(!blocked);
            pauseIconPressed = false;
        }

        LayoutPauseIcon();
        bool lit = pauseIconPressed || paused;
        pauseFill.color = lit ? ThrustButtons.FillPressed : ThrustButtons.FillIdle;
        pauseRing.color = lit ? ThrustButtons.RingPressed : ThrustButtons.RingIdle;
        pauseBars.color = lit ? ThrustButtons.ArrowPressed : ThrustButtons.ArrowIdle;
        pauseIconRect.localScale = pauseIconPressed ? new Vector3(0.94f, 0.94f, 1f) : Vector3.one;

        if (paused)
            UIHelper.PinBannerToTop(banner, canvas); // safe area can change on rotation

        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (paused) Resume();
            else Pause();
        }
    }

    // Keeps the pause button inside the safe area (notch, rounded corners).
    void LayoutPauseIcon()
    {
        float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        Rect safe = Screen.safeArea;
        float offset = PauseEdgeMargin + PauseButtonSize * 0.5f;
        float left = safe.xMin / scale + offset;
        float top = (Screen.height - safe.yMax) / scale + offset;
        pauseIconRect.anchoredPosition = new Vector2(left, -top);
    }

    // Reports finger down / up on the pause button so it can light up like the thrust buttons.
    class PressTracker : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        public PauseMenu menu;
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) => menu.pauseIconPressed = true;
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) => menu.pauseIconPressed = false;
    }

    public void Pause()
    {
        if (StateOverlay.IsShowing) return;

        paused = true;
        panel.SetActive(true);
        Time.timeScale = 0f;

        // The banner covers the HUD score, so it shows the score itself
        int score = ScoreDisplay.Instance != null ? ScoreDisplay.Instance.score : 0;
        scoreLabel.text = $"SCORE: {score}";
        SetHudScoreVisible(false);
    }

    public void Resume()
    {
        paused = false;
        panel.SetActive(false);
        Time.timeScale = 1f;
        SetHudScoreVisible(true);
    }

    static void SetHudScoreVisible(bool visible)
    {
        if (ScoreDisplay.Instance != null)
            ScoreDisplay.Instance.showScore = visible;
    }

    Sprite GeneratePauseIcon()
    {
        int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        Color[] clear = new Color[size * size];
        tex.SetPixels(clear);

        int barWidth = 6;
        int barHeight = 22;
        int gap = 4;
        int startY = (size - barHeight) / 2;
        int leftX = (size - barWidth * 2 - gap) / 2;
        int rightX = leftX + barWidth + gap;

        for (int y = startY; y < startY + barHeight; y++)
        {
            for (int x = leftX; x < leftX + barWidth; x++)
                tex.SetPixel(x, y, Color.white);
            for (int x = rightX; x < rightX + barWidth; x++)
                tex.SetPixel(x, y, Color.white);
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
    }
}
