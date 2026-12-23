using UnityEngine;

public static class UIHelper
{
    // Shared geometry for the slim top-of-screen menu banners (win, lose, pause).
    // Canvas units, 1920x1080 reference.
    public static readonly Vector2 BannerSize = new Vector2(1160, 110);
    // Glow frame around the banner: the same thickness on every visible side
    public const float BannerGlowPadding = 30f;
    public const float BannerTopMargin = BannerGlowPadding;
    public const float BannerEdgePadding = 20f;
    public const float BannerButtonGap = 10f;
    public const float BannerButtonHeight = 54f;
    public const float BannerSmallButtonWidth = 150f;

    // Pins a banner to the top center, below the notch / status bar.
    public static void PinBannerToTop(RectTransform banner, Canvas canvas)
    {
        float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        float topInset = (Screen.height - Screen.safeArea.yMax) / scale;
        banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1f);
        banner.sizeDelta = BannerSize;
        banner.anchoredPosition = new Vector2(0f, -(topInset + BannerTopMargin));
    }

    // Stretches the glow around the banner with equal padding at the sides and bottom.
    // The top runs off-screen so the visible top padding is the banner's top margin.
    public static void FitBannerGlow(RectTransform glow)
    {
        glow.anchorMin = Vector2.zero;
        glow.anchorMax = Vector2.one;
        glow.offsetMin = new Vector2(-BannerGlowPadding, -BannerGlowPadding);
        glow.offsetMax = new Vector2(BannerGlowPadding, 200f);
    }

    // Places a button in the banner's left (side = -1) or right (side = +1) button area.
    // Each side holds one wide button (slot 0, wide = true) or two small ones
    // (slot 0 = outer, slot 1 = inner).
    public static void PlaceBannerButton(GameObject button, int side, int slot, bool wide)
    {
        float small = BannerSmallButtonWidth;
        float width = wide ? small * 2f + BannerButtonGap : small;
        float outerEdge = BannerSize.x * 0.5f - BannerEdgePadding;
        float center = outerEdge - width * 0.5f - slot * (small + BannerButtonGap);

        var rect = (RectTransform)button.transform;
        rect.anchoredPosition = new Vector2(side * center, 0f);
        rect.sizeDelta = new Vector2(width, BannerButtonHeight);
    }

    public static Sprite GenerateRoundedRect(int w, int h, int radius, bool soft)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = 0, dy = 0;
                if (x < radius) dx = radius - x;
                else if (x > w - radius - 1) dx = x - (w - radius - 1);
                if (y < radius) dy = radius - y;
                else if (y > h - radius - 1) dy = y - (h - radius - 1);

                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist > radius)
                    tex.SetPixel(x, y, Color.clear);
                else if (soft && dist > radius - 4)
                {
                    float a = 1f - (dist - (radius - 4)) / 4f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * 0.5f));
                }
                else
                    tex.SetPixel(x, y, Color.white);
            }
        }

        tex.Apply();
        var border = new Vector4(radius, radius, radius, radius);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    public static Sprite GenerateRoundedRectBorder(int w, int h, int radius, int thickness)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = 0, dy = 0;
                if (x < radius) dx = radius - x;
                else if (x > w - radius - 1) dx = x - (w - radius - 1);
                if (y < radius) dy = radius - y;
                else if (y > h - radius - 1) dy = y - (h - radius - 1);

                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                bool onEdge = false;
                if (dx > 0 || dy > 0)
                    onEdge = dist <= radius && dist >= radius - thickness;
                else
                    onEdge = x < thickness || x >= w - thickness || y < thickness || y >= h - thickness;

                tex.SetPixel(x, y, onEdge ? Color.white : Color.clear);
            }
        }

        tex.Apply();
        var border = new Vector4(radius, radius, radius, radius);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }
}
