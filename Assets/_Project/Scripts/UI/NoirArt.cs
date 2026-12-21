// Written with AI assistance (Claude); to be reviewed by Baha.
// The interface's color palette and placeholder images drawn from code at runtime:
// noir room background (gradient + lamp cone + blind shadow + vignette), hatted silhouette portrait,
// thin frame, rounded-corner fill and edge glow. When the real images arrive only
// the background (UIArt: Eren's bg_interrogation_room.png file) and SuspectProfile.portrait are assigned; this file stays as a fallback.

using UnityEngine;

namespace GameStudio
{
    internal static class NoirArt
    {
        // ---- Palette ----
        // Colors were taken from Eren's drawings (bg_interrogation_room.png, portrait_suspect_0X.png):
        // near-black background #0B0B0F, dark brown table #271E16, thin gold line #A08257, lamp light #DFC48D.
        // Timer colors are the normalTimerColor / urgentTimerColor values in Eren's UIManager.
        public static readonly Color Ink = new Color(0.043f, 0.043f, 0.059f, 1f);          // darkest background
        public static readonly Color PanelFill = new Color(0.063f, 0.063f, 0.075f, 0.94f);  // semi-transparent panel (the table line must not show through under the text)
        public static readonly Color PanelFillDark = new Color(0.055f, 0.045f, 0.040f, 0.92f); // bottom bar: dark brown
        public static readonly Color PanelFillSolid = new Color(0.075f, 0.072f, 0.078f, 1f);   // pop-up windows: nothing bleeds through from behind
        public static readonly Color Text = new Color(0.92f, 0.88f, 0.78f, 1f);            // Eren's normal timer color
        public static readonly Color TextDim = new Color(0.68f, 0.64f, 0.57f, 1f);
        public static readonly Color TextFaint = new Color(0.52f, 0.49f, 0.44f, 1f);
        public static readonly Color Amber = new Color(0.69f, 0.56f, 0.37f, 1f);           // gold line, in headings
        public static readonly Color AmberSoft = new Color(0.87f, 0.77f, 0.55f, 1f);       // lamp light
        public static readonly Color AmberFrame = new Color(0.63f, 0.51f, 0.34f, 0.65f);   // thin gold frame
        public static readonly Color Danger = new Color(0.88f, 0.22f, 0.20f, 1f);          // Eren's last-30-s timer color
        public static readonly Color DangerSoft = new Color(0.96f, 0.52f, 0.46f, 1f);
        public static readonly Color FrameNeutral = new Color(0.50f, 0.46f, 0.40f, 0.65f);
        public static readonly Color DetectiveBubble = new Color(0.20f, 0.145f, 0.10f, 0.92f); // table brown
        public static readonly Color SuspectBubble = new Color(0.095f, 0.095f, 0.11f, 0.94f);

        private static Sprite background;
        private static Sprite silhouette;
        private static Sprite frame;
        private static Sprite rounded;
        private static Sprite edgeGlow;

        // Unity's == null check also catches a destroyed texture; in that case it is generated again.
        public static Sprite Background { get { if (background == null) background = MakeBackground(); return background; } }
        public static Sprite Silhouette { get { if (silhouette == null) silhouette = MakeSilhouette(); return silhouette; } }
        public static Sprite Frame { get { if (frame == null) frame = MakeFrame(); return frame; } }
        public static Sprite Rounded { get { if (rounded == null) rounded = MakeRounded(); return rounded; } }
        public static Sprite EdgeGlow { get { if (edgeGlow == null) edgeGlow = MakeEdgeGlow(); return edgeGlow; } }

        // Destroys all generated textures and sprites (UIManager calls it when leaving Play in the editor;
        // with domain reload disabled, static fields are generated again on the next Play).
        public static void ReleaseAll()
        {
            Release(ref background);
            Release(ref silhouette);
            Release(ref frame);
            Release(ref rounded);
            Release(ref edgeGlow);
        }

        private static void Release(ref Sprite sprite)
        {
            if (sprite != null)
            {
                Texture2D tex = sprite.texture;
                Object.Destroy(sprite);
                if (tex != null) Object.Destroy(tex);
            }
            sprite = null;
        }

        private static Texture2D NewTexture(int w, int h, string name)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        private static Sprite ToSprite(Texture2D tex, Vector4 border)
        {
            Sprite s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, border);
            s.name = tex.name;
            return s;
        }

        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        // Dark room: navy gradient from bottom to top, warm lamp cone coming down from the ceiling,
        // diagonal blind shadow on the right wall, pool of light on the floor, vignette at the edges and light grain.
        private static Sprite MakeBackground()
        {
            const int w = 480, h = 270;
            Texture2D tex = NewTexture(w, h, "Noir_Background");
            Color32[] px = new Color32[w * h];
            System.Random rng = new System.Random(1947);
            const float aspect = (float)w / h;

            Color bottom = new Color(0.015f, 0.018f, 0.03f);
            Color top = new Color(0.055f, 0.07f, 0.11f);
            Color warm = new Color(0.62f, 0.46f, 0.24f);
            Color cool = new Color(0.30f, 0.36f, 0.48f);

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    Color c = Color.Lerp(bottom, top, v * 0.85f);

                    // Lamp cone: apex at the top center, widens and fades downward.
                    float depth = 1.03f - v;
                    float dx = Mathf.Abs(u - 0.5f) * aspect;
                    float halfWidth = 0.05f + depth * 0.42f;
                    float cone = Smooth(halfWidth, halfWidth * 0.55f, dx) * Mathf.Clamp01(1f - depth * 0.8f);
                    c += warm * (cone * 0.22f);

                    // The lamp itself: a small warm glow at the top.
                    float ldx = (u - 0.5f) * aspect;
                    float ldy = v - 0.975f;
                    float lamp = Mathf.Exp(-(ldx * ldx + ldy * ldy * 4f) / 0.0025f);
                    c += warm * (lamp * 0.9f);

                    // Pool of light on the floor.
                    float pdx = (u - 0.5f) * aspect / 0.55f;
                    float pdy = (v - 0.1f) / 0.12f;
                    float pool = Mathf.Exp(-(pdx * pdx + pdy * pdy) * 1.6f);
                    c += warm * (pool * 0.08f);

                    // Blind shadow on the right wall (cold, diagonal stripes).
                    if (u > 0.64f && v > 0.22f && v < 0.92f)
                    {
                        float band = Mathf.Repeat((v + u * 0.38f) * 16f, 1f);
                        float stripe = band < 0.45f ? 1f : 0f;
                        float mask = Smooth(0.64f, 0.72f, u) * Smooth(0.22f, 0.34f, v) * Smooth(0.92f, 0.8f, v);
                        c += cool * (stripe * mask * 0.06f);
                    }

                    // Vignette.
                    float rx = (u - 0.5f) * 1.25f;
                    float ry = (v - 0.5f) * 1.1f;
                    float r = Mathf.Sqrt(rx * rx + ry * ry);
                    c *= Mathf.Lerp(0.3f, 1f, Smooth(0.78f, 0.25f, r));

                    // Grain (also breaks up banding).
                    float grain = ((float)rng.NextDouble() - 0.5f) * 0.018f;
                    c.r += grain; c.g += grain; c.b += grain;
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return ToSprite(tex, Vector4.zero);
        }

        // Hatted silhouette: soft spotlight behind, pitch-black figure in front (edge smoothing with 2x2 sampling).
        private static Sprite MakeSilhouette()
        {
            const int w = 256, h = 320;
            Texture2D tex = NewTexture(w, h, "Noir_Silhouette");
            Color32[] px = new Color32[w * h];
            Color backTop = new Color(0.16f, 0.15f, 0.14f);
            Color backBottom = new Color(0.05f, 0.055f, 0.07f);
            Color figure = new Color(0.012f, 0.014f, 0.02f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float v = (y + 0.5f) / h;

                    // Background: spotlight behind the head.
                    Color back = Color.Lerp(backBottom, backTop, v);
                    float sx = (u - 0.5f) / 0.45f;
                    float sy = (v - 0.62f) / 0.4f;
                    float spot = Mathf.Exp(-(sx * sx + sy * sy) * 1.4f);
                    back += new Color(0.30f, 0.24f, 0.15f) * (spot * 0.55f);

                    // Edge smoothing: 4 samples inside the pixel.
                    int inside = 0;
                    for (int sy2 = 0; sy2 < 2; sy2++)
                    {
                        for (int sx2 = 0; sx2 < 2; sx2++)
                        {
                            float su = (x + 0.25f + sx2 * 0.5f) / w;
                            float sv = (y + 0.25f + sy2 * 0.5f) / h;
                            if (InsideFigure(su, sv)) inside++;
                        }
                    }

                    Color c = Color.Lerp(back, figure, inside / 4f);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return ToSprite(tex, Vector4.zero);
        }

        // Figure: head, neck, shoulders, hat brim and crown. u: 0..1 from the left, v: 0..1 from the bottom.
        private static bool InsideFigure(float u, float v)
        {
            const float aspect = 256f / 320f;
            float ax = (u - 0.5f) * aspect;

            // Head (ellipse)
            float hx = ax / 0.115f;
            float hy = (v - 0.575f) / 0.135f;
            if (hx * hx + hy * hy <= 1f) return true;

            // Neck
            if (Mathf.Abs(ax) < 0.055f && v > 0.36f && v < 0.5f) return true;

            // Shoulders and torso (wide ellipse, overflows from the bottom)
            float bx = ax / 0.36f;
            float by = (v - 0.02f) / 0.37f;
            if (bx * bx + by * by <= 1f) return true;

            // Collar: triangular piece running from the shoulder to the neck
            if (v < 0.42f && v > 0.25f && Mathf.Abs(ax) < 0.06f + (0.42f - v) * 0.9f) return true;

            // Hat brim (thin wide ellipse)
            float px = ax / 0.2f;
            float py = (v - 0.665f) / 0.024f;
            if (px * px + py * py <= 1f) return true;

            // Hat crown: narrowing slightly upward, rounded top
            if (v >= 0.665f && v <= 0.79f)
            {
                float t = (v - 0.665f) / 0.125f;
                float half = Mathf.Lerp(0.115f, 0.095f, t);
                if (t > 0.75f)
                {
                    float k = (t - 0.75f) / 0.25f;
                    half *= Mathf.Sqrt(Mathf.Max(0f, 1f - k * k * 0.6f));
                }
                if (Mathf.Abs(ax) <= half) return true;
            }

            return false;
        }

        // 9-slice thin frame: 2 pixel white edge, transparent inside (color is given through Image.color).
        private static Sprite MakeFrame()
        {
            const int size = 16;
            Texture2D tex = NewTexture(size, size, "Noir_Frame");
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool edge = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
                    px[y * size + x] = edge ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return ToSprite(tex, new Vector4(4f, 4f, 4f, 4f));
        }

        // 9-slice rounded-corner fill (bubbles, buttons, input boxes).
        private static Sprite MakeRounded()
        {
            const int size = 32;
            const float radius = 8f;
            Texture2D tex = NewTexture(size, size, "Noir_Rounded");
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return ToSprite(tex, new Vector4(10f, 10f, 10f, 10f));
        }

        // Glow that is transparent in the middle and darkens toward the edges (for the red screen flash).
        private static Sprite MakeEdgeGlow()
        {
            const int w = 128, h = 72;
            Texture2D tex = NewTexture(w, h, "Noir_EdgeGlow");
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w - 0.5f;
                    float v = (y + 0.5f) / h - 0.5f;
                    float r = Mathf.Sqrt(u * u * 1.6f + v * v * 2.2f);
                    float a = Smooth(0.25f, 0.75f, r);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return ToSprite(tex, Vector4.zero);
        }
    }
}
