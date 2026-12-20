using UnityEngine;

// Every texture in the game is generated here at runtime: no image files.
public static class ProcTex
{
    public static Texture2D Noise(int size, Color a, Color b, float scale, int seed, float contrast = 1f)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Repeat;
        var px = new Color32[size * size];
        float ox = (seed % 97) * 13.7f, oy = (seed % 53) * 7.3f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float n = Mathf.PerlinNoise(ox + x * scale, oy + y * scale);
                float n2 = Mathf.PerlinNoise(ox + x * scale * 4.1f, oy + y * scale * 4.1f);
                float v = Mathf.Clamp01((n * 0.72f + n2 * 0.28f - 0.5f) * contrast + 0.5f);
                px[y * size + x] = Color.Lerp(a, b, v);
            }
        }
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    public static Texture2D Asphalt(int size, int seed)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Repeat;
        var px = new Color32[size * size];
        var dark = new Color(0.115f, 0.113f, 0.112f);
        var light = new Color(0.215f, 0.210f, 0.203f);
        float ox = seed * 3.1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float g = Mathf.PerlinNoise(ox + x * 0.09f, ox + y * 0.09f);
                float grit = Mathf.PerlinNoise(ox + x * 0.7f, ox + y * 0.7f);
                float v = Mathf.Clamp01(g * 0.65f + grit * 0.35f);
                var c = Color.Lerp(dark, light, v * 0.85f);
                // occasional patch / crack
                float patch = Mathf.PerlinNoise(ox + x * 0.012f, ox + y * 0.012f);
                if (patch > 0.72f) c *= 0.88f;
                px[y * size + x] = c;
            }
        }
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    // Street facade: wall + rows of windows + ground-floor shopfront band.
    public static Texture2D Facade(int w, int h, int floors, int cols, Color wall, int seed, bool shop)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[w * h];
        float ox = seed * 5.3f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float n = Mathf.PerlinNoise(ox + x * 0.06f, ox + y * 0.06f);
                float n2 = Mathf.PerlinNoise(ox + x * 0.35f, ox + y * 0.35f);
                var c = wall * (0.86f + 0.22f * n + 0.08f * n2);
                // vertical grime streaks
                float streak = Mathf.PerlinNoise(ox + x * 0.55f, ox + 3.1f);
                if (streak < 0.32f) c *= 0.93f;
                px[y * w + x] = c;
            }
        }

        int shopH = shop ? Mathf.RoundToInt(h * 0.24f) : 0;
        int topM = Mathf.RoundToInt(h * 0.08f);
        int usable = h - topM - shopH - Mathf.RoundToInt(h * 0.04f);
        int floorH = Mathf.Max(6, usable / Mathf.Max(1, floors));
        int colW = Mathf.Max(6, w / Mathf.Max(1, cols));
        int winW = Mathf.RoundToInt(colW * 0.52f);
        int winH = Mathf.RoundToInt(floorH * 0.58f);

        var frame = new Color(wall.r * 0.78f, wall.g * 0.78f, wall.b * 0.78f);
        for (int f = 0; f < floors; f++)
        {
            int y0 = shopH + Mathf.RoundToInt(h * 0.04f) + f * floorH + Mathf.RoundToInt(floorH * 0.22f);
            for (int cidx = 0; cidx < cols; cidx++)
            {
                int x0 = Mathf.RoundToInt(colW * (cidx + 0.24f));
                for (int yy = 0; yy < winH + 4; yy++)
                {
                    for (int xx = 0; xx < winW + 4; xx++)
                    {
                        int px_ = x0 + xx, py_ = y0 + yy;
                        if (px_ < 0 || px_ >= w || py_ < 0 || py_ >= h) continue;
                        px[py_ * w + px_] = frame;
                    }
                }
                for (int yy = 0; yy < winH; yy++)
                {
                    for (int xx = 0; xx < winW; xx++)
                    {
                        int px_ = x0 + 2 + xx, py_ = y0 + 2 + yy;
                        if (px_ < 0 || px_ >= w || py_ < 0 || py_ >= h) continue;
                        float g = Mathf.Lerp(0.10f, 0.34f, (float)yy / winH);
                        float glint = Mathf.PerlinNoise(ox + px_ * 0.12f, py_ * 0.12f);
                        var glass = new Color(0.14f + g * 0.55f, 0.18f + g * 0.6f, 0.22f + g * 0.62f);
                        if (glint > 0.78f) glass *= 1.25f;
                        px[py_ * w + px_] = glass;
                    }
                }
            }
        }

        if (shop)
        {
            var shopCol = new Color(wall.r * 0.42f, wall.g * 0.40f, wall.b * 0.38f);
            for (int y = 0; y < shopH; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var c = shopCol;
                    // dark opening in the middle, painted pillar at each edge
                    if (x > w * 0.12f && x < w * 0.88f && y < shopH * 0.78f)
                        c = new Color(0.09f, 0.09f, 0.10f);
                    if (y > shopH * 0.80f && y < shopH * 0.92f)
                        c = (x / 24) % 2 == 0 ? new Color(0.72f, 0.30f, 0.22f) : new Color(0.86f, 0.80f, 0.62f);
                    px[y * w + x] = c;
                }
            }
        }

        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    public static Texture2D KerbStripe(int w, int h, Color a, Color b, int stripes)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Repeat;
        var px = new Color32[w * h];
        for (int x = 0; x < w; x++)
        {
            bool on = ((x * stripes) / w) % 2 == 0;
            var c = on ? a : b;
            for (int y = 0; y < h; y++)
            {
                float shade = 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f);
                px[y * w + x] = c * shade;
            }
        }
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    public static Texture2D Water(int size, int seed)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Repeat;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.05f + seed, y * 0.12f + seed);
                float ripple = Mathf.PerlinNoise(x * 0.25f, y * 0.6f);
                var c = Color.Lerp(new Color(0.13f, 0.26f, 0.30f), new Color(0.28f, 0.42f, 0.46f), n * 0.8f + ripple * 0.2f);
                px[y * size + x] = c;
            }
        }
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }

    // Warm dusty sky panorama used by the skybox material.
    public static Texture2D Sky(int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[w * h];
        var zenith = new Color(0.42f, 0.55f, 0.72f);
        var mid = new Color(0.72f, 0.74f, 0.76f);
        var horizon = new Color(0.93f, 0.82f, 0.65f);
        var ground = new Color(0.55f, 0.46f, 0.36f);
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1); // 0 bottom .. 1 top
            Color c;
            if (v > 0.5f)
            {
                float k = (v - 0.5f) / 0.5f;
                c = Color.Lerp(mid, zenith, Mathf.Pow(k, 0.8f));
            }
            else
            {
                float k = v / 0.5f;
                c = Color.Lerp(ground, Color.Lerp(horizon, mid, k * 0.6f), Mathf.Pow(k, 0.7f));
            }
            for (int x = 0; x < w; x++)
            {
                float haze = 0.92f + 0.08f * Mathf.PerlinNoise(x * 0.01f, y * 0.02f);
                px[y * w + x] = c * haze;
            }
        }
        t.SetPixels32(px);
        t.Apply(true);
        return t;
    }
}
