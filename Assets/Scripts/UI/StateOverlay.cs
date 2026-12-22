using UnityEngine;
using UnityEngine.UI;

public class StateOverlay : MonoBehaviour
{
    // True while a win or lose banner is up — the pause menu is blocked meanwhile
    public static bool IsShowing { get; private set; }

    Canvas canvas;
    CanvasGroup group;
    Image glowImage;
    GameObject panel;
    RectTransform container;
    Text titleLabel;
    Text statsLabel;

    float fadeTarget;
    float fadeSpeed = 3f;

    Font titleFont;
    Font bodyFont;

    bool winNewHighScore;
    bool winPerfect;
    int winScore;

    // Pre-created buttons
    GameObject retryBtn;
    GameObject replayBtn;
    GameObject nextBtn;
    GameObject menuBtn;

    public void Initialize()
    {
        titleFont = Resources.Load<Font>("Fonts/Orbitron-Bold");
        bodyFont = Resources.Load<Font>("Fonts/Orbitron-Regular");

        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        gameObject.AddComponent<GraphicRaycaster>();

        // EventSystem needed for button clicks
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var esObj = new GameObject("EventSystem");
            esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        // Full screen root with no graphic of its own: nothing covers the playfield
        panel = new GameObject("Panel");
        panel.transform.SetParent(transform, false);
        var panelRect = panel.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.sizeDelta = Vector2.zero;

        group = panel.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        // Slim banner pinned to the top edge so the playfield stays visible and playable
        var containerObj = new GameObject("Container");
        containerObj.transform.SetParent(panel.transform, false);
        container = containerObj.AddComponent<RectTransform>();

        // Glow behind box
        var glowObj = new GameObject("Glow");
        glowObj.transform.SetParent(container, false);
        var glowRect = glowObj.AddComponent<RectTransform>();
        glowRect.anchorMin = Vector2.zero;
        glowRect.anchorMax = Vector2.one;
        glowRect.sizeDelta = new Vector2(70, 80);
        glowImage = glowObj.AddComponent<Image>();
        glowImage.sprite = UIHelper.GenerateRoundedRect(128, 64, 24, true);
        glowImage.type = Image.Type.Sliced;
        glowImage.color = new Color(0f, 0.8f, 1f, 0.15f);
        glowImage.raycastTarget = false;

        // Rounded box
        var boxGO = new GameObject("Box");
        boxGO.transform.SetParent(container, false);
        var boxRect = boxGO.AddComponent<RectTransform>();
        boxRect.anchorMin = Vector2.zero;
        boxRect.anchorMax = Vector2.one;
        boxRect.sizeDelta = Vector2.zero;
        var boxImg = boxGO.AddComponent<Image>();
        boxImg.sprite = UIHelper.GenerateRoundedRect(128, 64, 20, false);
        boxImg.type = Image.Type.Sliced;
        boxImg.color = new Color(0.03f, 0.03f, 0.1f, 0.85f);

        // Border
        var borderObj = new GameObject("Border");
        borderObj.transform.SetParent(boxGO.transform, false);
        var borderRect = borderObj.AddComponent<RectTransform>();
        borderRect.anchorMin = Vector2.zero;
        borderRect.anchorMax = Vector2.one;
        borderRect.sizeDelta = Vector2.zero;
        var borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = UIHelper.GenerateRoundedRectBorder(128, 64, 20, 3);
        borderImg.type = Image.Type.Sliced;
        borderImg.color = new Color(0f, 0.8f, 1f, 0.4f);
        borderImg.raycastTarget = false;

        titleLabel = MakeLabel("Title", titleFont, boxGO.transform);
        titleLabel.fontStyle = FontStyle.Bold;
        statsLabel = MakeLabel("Stats", bodyFont, boxGO.transform);
        statsLabel.color = new Color(1f, 0.85f, 0.2f);
        PlaceLabel(titleLabel, new Vector2(0f, 20f), new Vector2(500, 44), 32);
        PlaceLabel(statsLabel, new Vector2(0f, -24f), new Vector2(500, 34), 22);
        // Shrink rather than spill under the buttons when both badges are showing
        statsLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        statsLabel.resizeTextForBestFit = true;
        statsLabel.resizeTextMinSize = 12;
        statsLabel.resizeTextMaxSize = 22;

        // Create all buttons upfront while panel is active
        retryBtn = MakeButton("RETRY", boxGO.transform, () => SceneBootstrap.Reset());
        replayBtn = MakeButton("REPLAY", boxGO.transform, () => SceneBootstrap.Reset());
        nextBtn = MakeButton("NEXT", boxGO.transform, () =>
        {
            LevelRegistry.AdvanceLevel();
            SceneBootstrap.Reset(reverse: true);
        });
        menuBtn = MakeButton("MENU", boxGO.transform, () =>
        {
            SceneBootstrap.ShowMenu();
        });

        UIHelper.PinBannerToTop(container, canvas);
        HideAllButtons();
        panel.SetActive(false);
    }

    Text MakeLabel(string name, Font font, Transform parent)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        var text = obj.AddComponent<Text>();
        text.font = font;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        return text;
    }

    GameObject MakeButton(string label, Transform parent, UnityEngine.Events.UnityAction action)
    {
        var btnObj = new GameObject(label + "Button");
        btnObj.transform.SetParent(parent, false);
        var btnRect = btnObj.AddComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.5f, 0.5f);
        btnRect.anchorMax = new Vector2(0.5f, 0.5f);
        btnRect.sizeDelta = new Vector2(200, 55);

        var btnImg = btnObj.AddComponent<Image>();
        btnImg.sprite = UIHelper.GenerateRoundedRect(64, 32, 12, false);
        btnImg.type = Image.Type.Sliced;
        btnImg.color = new Color(0.1f, 0.4f, 0.8f, 0.9f);

        var btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = btnImg;
        var colors = btn.colors;
        colors.normalColor = new Color(0.1f, 0.4f, 0.8f, 0.9f);
        colors.highlightedColor = new Color(0.2f, 0.5f, 1f, 1f);
        colors.pressedColor = new Color(0.05f, 0.3f, 0.6f, 1f);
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
        bdrImg.color = new Color(0.3f, 0.6f, 1f, 0.5f);
        bdrImg.raycastTarget = false;

        // Label
        var lblObj = new GameObject("Label");
        lblObj.transform.SetParent(btnObj.transform, false);
        var lblText = lblObj.AddComponent<Text>();
        lblText.font = bodyFont;
        lblText.text = label;
        lblText.fontSize = 24;
        lblText.fontStyle = FontStyle.Bold;
        lblText.alignment = TextAnchor.MiddleCenter;
        lblText.color = Color.white;
        lblText.raycastTarget = false;
        var lblRect = lblObj.GetComponent<RectTransform>();
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.sizeDelta = Vector2.zero;

        return btnObj;
    }

    void HideAllButtons()
    {
        retryBtn.SetActive(false);
        replayBtn.SetActive(false);
        nextBtn.SetActive(false);
        menuBtn.SetActive(false);
    }

    static void PlaceLabel(Text label, Vector2 position, Vector2 size, int fontSize)
    {
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = size;
        label.fontSize = fontSize;
    }

    void SetTitle(string text, Color color, Color glow)
    {
        titleLabel.text = text;
        titleLabel.color = color;
        glowImage.color = glow;
    }

    public void ShowWin(int score, bool newHighScore = false, bool perfect = false)
    {
        SetTitle("LEVEL COMPLETE", new Color(0.2f, 1f, 0.6f), new Color(0.2f, 1f, 0.6f, 0.12f));

        winScore = score;
        winNewHighScore = newHighScore;
        winPerfect = perfect;

        HideAllButtons();
        bool hasNext = LevelRegistry.GetLevel(LevelRegistry.CurrentChapter, LevelRegistry.CurrentLevel + 1) != null
                    || LevelRegistry.GetLevel(LevelRegistry.CurrentChapter + 1, 1) != null;

        if (hasNext)
        {
            // MENU + REPLAY on the left, a wide NEXT on the right
            Show(menuBtn, -1, 0, false);
            Show(replayBtn, -1, 1, false);
            Show(nextBtn, 1, 0, true);
        }
        else
        {
            Show(replayBtn, -1, 0, true);
            Show(menuBtn, 1, 0, true);
        }

        FadeIn();
    }

    void ShowLose(string title, Color color, Color glow)
    {
        SetTitle(title, color, glow);

        winScore = ScoreDisplay.Instance != null ? ScoreDisplay.Instance.score : 0;
        winNewHighScore = false;
        winPerfect = false;

        HideAllButtons();
        Show(menuBtn, -1, 0, true);
        Show(retryBtn, 1, 0, true);

        FadeIn();
    }

    static void Show(GameObject button, int side, int slot, bool wide)
    {
        UIHelper.PlaceBannerButton(button, side, slot, wide);
        button.SetActive(true);
    }

    void RefreshWinStats()
    {
        if (!IsShowing) return;

        string line = $"SCORE: {winScore}";
        if (winNewHighScore) line += "   NEW BEST!";
        if (winPerfect) line += "   PERFECT!";
        statsLabel.text = line;
    }

    public void SetPerfect(bool val)
    {
        winPerfect = val;
        RefreshWinStats();
    }

    public void SetNewHighScore(bool val)
    {
        winNewHighScore = val;
        RefreshWinStats();
    }

    public void UpdateScore(int score)
    {
        winScore = score;
        RefreshWinStats();
    }

    public void ShowCrash()
    {
        ShowLose("CRASHED", new Color(1f, 0.2f, 0.15f), new Color(1f, 0.2f, 0.1f, 0.1f));
    }

    public void ShowLostInSpace()
    {
        ShowLose("LOST IN SPACE", new Color(0.4f, 0.5f, 1f), new Color(0.3f, 0.4f, 1f, 0.12f));
    }

    public void Hide()
    {
        fadeTarget = 0f;
        IsShowing = false;
        panel.SetActive(false);
    }

    void FadeIn()
    {
        panel.SetActive(true);
        group.alpha = 0f;
        fadeTarget = 1f;
        IsShowing = true;
        RefreshWinStats();

        // The banner takes over the top-center slot and shows the live score itself
        if (ScoreDisplay.Instance != null)
            ScoreDisplay.Instance.showScore = false;
    }

    void Update()
    {
        if (group == null) return;
        if (Mathf.Abs(group.alpha - fadeTarget) > 0.01f)
            group.alpha = Mathf.Lerp(group.alpha, fadeTarget, Time.unscaledDeltaTime * fadeSpeed);

        if (IsShowing)
            UIHelper.PinBannerToTop(container, canvas); // safe area can change on rotation
    }

    void OnDestroy()
    {
        IsShowing = false;
    }
}
