using UnityEngine;
using UnityEngine.UI;

// Two on-screen thrust buttons (bottom left and bottom right).
// Purely visual + hit testing: InputManager owns the touch tracking and asks
// HitTest() whether a new touch landed on a button.
public class ThrustButtons : MonoBehaviour
{
    public const float ButtonSize = 150f;   // canvas units (1920x1080 reference)
    public const float EdgeMargin = 60f;    // gap from the safe-area edge
    const float HitSlop = 1.2f;      // touch target is slightly larger than the visual

    // Public so other round HUD buttons (the pause button) share the same look
    public static readonly Color FillIdle = new Color(0.03f, 0.03f, 0.1f, 0.45f);
    public static readonly Color FillPressed = new Color(0f, 0.6f, 1f, 0.35f);
    public static readonly Color RingIdle = new Color(0f, 0.6f, 1f, 0.5f);
    public static readonly Color RingPressed = new Color(0.4f, 0.85f, 1f, 1f);
    public static readonly Color ArrowIdle = new Color(1f, 1f, 1f, 0.6f);
    public static readonly Color ArrowPressed = Color.white;

    static Sprite discSprite;
    static Sprite ringSprite;
    static Sprite arrowSprite;

    public static Sprite DiscSprite => discSprite != null ? discSprite : discSprite = GenerateDisc(128, 0f);
    public static Sprite RingSprite => ringSprite != null ? ringSprite : ringSprite = GenerateDisc(128, 0.92f);

    class ButtonView
    {
        public RectTransform rect;
        public Image fill;
        public Image ring;
        public Image arrow;
    }

    Canvas canvas;
    CanvasGroup group;
    readonly ButtonView[] views = new ButtonView[2];

    void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50; // below the state overlay (100) and pause menu (110)
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        if (arrowSprite == null) arrowSprite = GenerateUpArrow(96);

        views[0] = CreateButton("ThrustLeft", 0f);
        views[1] = CreateButton("ThrustRight", 1f);
        LayoutButtons();
    }

    ButtonView CreateButton(string name, float anchorX)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(transform, false);
        var rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(anchorX, 0f);
        rect.anchorMax = new Vector2(anchorX, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(ButtonSize, ButtonSize);

        var view = new ButtonView { rect = rect };
        view.fill = AddLayer(obj.transform, "Fill", DiscSprite, FillIdle, 1f);
        view.ring = AddLayer(obj.transform, "Ring", RingSprite, RingIdle, 1f);
        view.arrow = AddLayer(obj.transform, "Arrow", arrowSprite, ArrowIdle, 0.5f);
        return view;
    }

    public static Image AddLayer(Transform parent, string name, Sprite sprite, Color color, float sizeFraction)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        var rect = obj.AddComponent<RectTransform>();
        float inset = (1f - sizeFraction) * 0.5f;
        rect.anchorMin = new Vector2(inset, inset);
        rect.anchorMax = new Vector2(1f - inset, 1f - inset);
        rect.sizeDelta = Vector2.zero;
        var img = obj.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false; // input is handled by InputManager, not the EventSystem
        return img;
    }

    void Update()
    {
        LayoutButtons();

        var input = InputManager.Instance;
        int active = input != null ? input.ActiveThrustButton : -1;
        bool keyboard = input != null && input.IsThrustingKeyboard;
        group.alpha = input != null && input.ThrustLocked ? 0.35f : 1f; // dimmed while the tutorial locks thrust
        for (int i = 0; i < views.Length; i++)
            SetPressed(views[i], keyboard || active == i);
    }

    // Keeps the buttons inside the safe area (notch, rounded corners, home indicator).
    void LayoutButtons()
    {
        float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        Rect safe = Screen.safeArea;
        float offset = EdgeMargin + ButtonSize * 0.5f;
        float left = safe.xMin / scale + offset;
        float right = (Screen.width - safe.xMax) / scale + offset;
        float bottom = safe.yMin / scale + offset;

        views[0].rect.anchoredPosition = new Vector2(left, bottom);
        views[1].rect.anchoredPosition = new Vector2(-right, bottom);
    }

    static void SetPressed(ButtonView view, bool pressed)
    {
        view.fill.color = pressed ? FillPressed : FillIdle;
        view.ring.color = pressed ? RingPressed : RingIdle;
        view.arrow.color = pressed ? ArrowPressed : ArrowIdle;
        view.rect.localScale = pressed ? new Vector3(0.94f, 0.94f, 1f) : Vector3.one;
    }

    // Returns 0 (left) or 1 (right) if the screen position is on a button, otherwise -1.
    public int HitTest(Vector2 screenPos)
    {
        float radius = ButtonSize * 0.5f * canvas.scaleFactor * HitSlop;
        for (int i = 0; i < views.Length; i++)
        {
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, views[i].rect.position);
            if ((screenPos - center).sqrMagnitude <= radius * radius)
                return i;
        }
        return -1;
    }

    // Anti-aliased disc; innerFraction > 0 cuts out the middle to make a ring.
    static Sprite GenerateDisc(int size, float innerFraction)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        float outer = size * 0.5f - 1f;
        float inner = outer * innerFraction;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f;
                float dy = y + 0.5f - size * 0.5f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(outer - dist + 0.5f);
                if (innerFraction > 0f)
                    a *= Mathf.Clamp01(dist - inner + 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // Up arrow: triangular head on a rectangular stem, supersampled for smooth edges.
    static Sprite GenerateUpArrow(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        const int samples = 4;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < samples; sy++)
                {
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float u = (x + (sx + 0.5f) / samples) / size;
                        float v = (y + (sy + 0.5f) / samples) / size;
                        if (InsideArrow(u, v)) hits++;
                    }
                }
                pixels[y * size + x] = new Color(1f, 1f, 1f, hits / (float)(samples * samples));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // u, v in 0..1 with v pointing up.
    static bool InsideArrow(float u, float v)
    {
        const float headBase = 0.5f, headTip = 0.92f, headHalfWidth = 0.38f;
        const float stemBottom = 0.1f, stemHalfWidth = 0.12f;

        float du = Mathf.Abs(u - 0.5f);
        if (v >= headBase && v <= headTip)
            return du <= headHalfWidth * (headTip - v) / (headTip - headBase);
        return v >= stemBottom && v < headBase && du <= stemHalfWidth;
    }
}
