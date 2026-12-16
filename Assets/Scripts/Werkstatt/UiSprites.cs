using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Erzeugt alle Grafiken der Werkstatt-Oberfläche per Code (abgerundete Kästchen, Ringe, Icons),
/// damit du dafür keine Bilddateien brauchst. Alle Sprites sind weiß und werden über die Image-Farbe eingefärbt.
/// </summary>
public static class UiSprites
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    static readonly Vector2 Mitte96 = new Vector2(48f, 48f);
    static readonly Vector2[] RahmenEnden =
    {
        new Vector2(16f, 16f), new Vector2(80f, 16f), new Vector2(16f, 80f), new Vector2(80f, 80f)
    };

    // ---------- Formen ----------

    /// <summary>Abgerundetes Rechteck (9-Slice, im Image auf "Sliced" stellen).</summary>
    public static Sprite RoundedRect(int radius)
    {
        return Create("rr" + radius, 64,
            p => Box(p, new Vector2(32f, 32f), new Vector2(32f, 32f), radius), radius + 1);
    }

    /// <summary>Nur der Rand eines abgerundeten Rechtecks (9-Slice).</summary>
    public static Sprite RoundedOutline(int radius, float thickness)
    {
        return Create("ro" + radius + "_" + thickness, 64, p =>
        {
            float d = Box(p, new Vector2(32f, 32f),
                new Vector2(32f - thickness * 0.5f, 32f - thickness * 0.5f), radius - thickness * 0.5f);
            return Mathf.Abs(d) - thickness * 0.5f;
        }, radius + 1);
    }

    public static Sprite Circle()
    {
        return Create("circle", 128, p => Vector2.Distance(p, new Vector2(64f, 64f)) - 64f, 0f);
    }

    public static Sprite Ring(float thickness)
    {
        return Create("ring" + thickness, 128, p =>
            Mathf.Abs(Vector2.Distance(p, new Vector2(64f, 64f)) - (64f - thickness * 0.5f)) - thickness * 0.5f, 0f);
    }

    /// <summary>Kleine Kachel mit einer Linie links und unten, zum Kacheln als Hintergrundraster.</summary>
    public static Sprite Raster()
    {
        return Create("raster", 48, p => (p.x < 1f || p.y < 1f) ? -1f : 1f, 0f);
    }

    // ---------- Icons ----------

    public static Sprite Icon(BauteilKategorie kategorie)
    {
        switch (kategorie)
        {
            case BauteilKategorie.Rahmen: return Create("icoRahmen", 96, SdfRahmen, 0f);
            case BauteilKategorie.Motoren: return Create("icoMotoren", 96, SdfMotor, 0f);
            case BauteilKategorie.Propeller: return Create("icoPropeller", 96, SdfPropeller, 0f);
            case BauteilKategorie.Akku: return Create("icoAkku", 96, SdfAkku, 0f);
            case BauteilKategorie.Flugcontroller: return Create("icoFlugcontroller", 96, SdfChip, 0f);
            default: return Create("icoKamera", 96, SdfKamera, 0f);
        }
    }

    public static Sprite Check()
    {
        return Create("check", 96, p =>
            Mathf.Min(Seg(p, new Vector2(18f, 50f), new Vector2(40f, 28f), 5.5f),
                      Seg(p, new Vector2(40f, 28f), new Vector2(78f, 74f), 5.5f)), 0f);
    }

    public static Sprite Search()
    {
        return Create("search", 96, p =>
            Mathf.Min(Mathf.Abs(Vector2.Distance(p, new Vector2(42f, 54f)) - 22f) - 3.5f,
                      Seg(p, new Vector2(58f, 38f), new Vector2(80f, 16f), 4f)), 0f);
    }

    public static Sprite ChevronLeft()
    {
        return Create("chevronL", 96, p =>
            Mathf.Min(Seg(p, new Vector2(62f, 18f), new Vector2(32f, 48f), 5.5f),
                      Seg(p, new Vector2(32f, 48f), new Vector2(62f, 78f), 5.5f)), 0f);
    }

    /// <summary>Kompass-Symbol für den Geführten Modus.</summary>
    public static Sprite Kompass()
    {
        return Create("kompass", 96, p =>
            Mathf.Min(Mathf.Abs(Vector2.Distance(p, Mitte96) - 34f) - 3.5f,
                      Seg(p, new Vector2(36f, 36f), new Vector2(62f, 62f), 4f)), 0f);
    }

    /// <summary>Drei Schieberegler als Symbol für den Freien Modus.</summary>
    public static Sprite Regler()
    {
        return Create("regler", 96, p =>
        {
            float d = Seg(p, new Vector2(26f, 18f), new Vector2(26f, 78f), 2.5f);
            d = Mathf.Min(d, Seg(p, new Vector2(48f, 18f), new Vector2(48f, 78f), 2.5f));
            d = Mathf.Min(d, Seg(p, new Vector2(70f, 18f), new Vector2(70f, 78f), 2.5f));
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(26f, 36f)) - 8f);
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(48f, 62f)) - 8f);
            d = Mathf.Min(d, Vector2.Distance(p, new Vector2(70f, 44f)) - 8f);
            return d;
        }, 0f);
    }

    /// <summary>Weicher Lichtfleck (Verlauf von der Mitte nach außen) für den Hintergrund.</summary>
    public static Sprite Glow()
    {
        return Create("glow", 128, p =>
        {
            float t = Mathf.Clamp01(Vector2.Distance(p, new Vector2(64f, 64f)) / 64f);
            float alpha = (1f - t) * (1f - t);
            return 0.5f - alpha;
        }, 0f);
    }

    static float SdfRahmen(Vector2 p)
    {
        float d = Box(p, Mitte96, new Vector2(13f, 13f), 4f);
        for (int i = 0; i < RahmenEnden.Length; i++)
        {
            d = Mathf.Min(d, Seg(p, Mitte96, RahmenEnden[i], 3.5f));
            d = Mathf.Min(d, Mathf.Abs(Vector2.Distance(p, RahmenEnden[i]) - 9f) - 2.5f);
        }
        return d;
    }

    static float SdfMotor(Vector2 p)
    {
        float abstand = Vector2.Distance(p, Mitte96);
        float d = Mathf.Abs(abstand - 30f) - 3.5f;
        d = Mathf.Min(d, abstand - 12f);
        for (int i = 0; i < 4; i++)
        {
            float winkel = (45f + 90f * i) * Mathf.Deg2Rad;
            Vector2 pos = Mitte96 + new Vector2(Mathf.Cos(winkel), Mathf.Sin(winkel)) * 20f;
            d = Mathf.Min(d, Vector2.Distance(p, pos) - 3f);
        }
        return d;
    }

    static float SdfPropeller(Vector2 p)
    {
        float d = Vector2.Distance(p, Mitte96) - 7f;
        for (int i = 0; i < 3; i++)
        {
            float winkel = 90f + 120f * i;
            float rad = winkel * Mathf.Deg2Rad;
            Vector2 richtung = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            d = Mathf.Min(d, Ellipse(p, Mitte96 + richtung * 24f, 22f, 8f, winkel));
        }
        return d;
    }

    static float SdfAkku(Vector2 p)
    {
        float d = Mathf.Abs(Box(p, new Vector2(44f, 48f), new Vector2(32f, 19f), 6f)) - 2.75f;
        d = Mathf.Min(d, Box(p, new Vector2(83f, 48f), new Vector2(5f, 9f), 2f));
        d = Mathf.Min(d, Box(p, new Vector2(30f, 48f), new Vector2(5f, 10f), 1.5f));
        d = Mathf.Min(d, Box(p, new Vector2(44f, 48f), new Vector2(5f, 10f), 1.5f));
        d = Mathf.Min(d, Box(p, new Vector2(58f, 48f), new Vector2(5f, 10f), 1.5f));
        return d;
    }

    static float SdfChip(Vector2 p)
    {
        float d = Mathf.Abs(Box(p, Mitte96, new Vector2(22f, 22f), 5f)) - 2.75f;
        d = Mathf.Min(d, Box(p, Mitte96, new Vector2(10f, 10f), 2f));
        for (int i = -1; i <= 1; i++)
        {
            float o = i * 14f;
            d = Mathf.Min(d, Box(p, new Vector2(48f + o, 78f), new Vector2(3f, 6f), 1f));
            d = Mathf.Min(d, Box(p, new Vector2(48f + o, 18f), new Vector2(3f, 6f), 1f));
            d = Mathf.Min(d, Box(p, new Vector2(78f, 48f + o), new Vector2(6f, 3f), 1f));
            d = Mathf.Min(d, Box(p, new Vector2(18f, 48f + o), new Vector2(6f, 3f), 1f));
        }
        return d;
    }

    static float SdfKamera(Vector2 p)
    {
        Vector2 linse = new Vector2(48f, 50f);
        float d = Mathf.Abs(Box(p, linse, new Vector2(32f, 20f), 7f)) - 2.75f;
        float abstand = Vector2.Distance(p, linse);
        d = Mathf.Min(d, Mathf.Abs(abstand - 12f) - 2.75f);
        d = Mathf.Min(d, abstand - 4f);
        d = Mathf.Min(d, Box(p, new Vector2(30f, 74f), new Vector2(9f, 4f), 2f));
        return d;
    }

    // ---------- Hilfsfunktionen für Formen (Signed Distance Fields) ----------

    static float Box(Vector2 p, Vector2 c, Vector2 half, float radius)
    {
        float qx = Mathf.Abs(p.x - c.x) - half.x + radius;
        float qy = Mathf.Abs(p.y - c.y) - half.y + radius;
        float aussen = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
        return aussen + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
    }

    static float Seg(Vector2 p, Vector2 a, Vector2 b, float radius)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - radius;
    }

    static float Ellipse(Vector2 p, Vector2 c, float a, float b, float winkelGrad)
    {
        float r = -winkelGrad * Mathf.Deg2Rad;
        float cos = Mathf.Cos(r);
        float sin = Mathf.Sin(r);
        Vector2 q = p - c;
        Vector2 rq = new Vector2(q.x * cos - q.y * sin, q.x * sin + q.y * cos);
        return (new Vector2(rq.x / a, rq.y / b).magnitude - 1f) * Mathf.Min(a, b);
    }

    // ---------- Sprite erzeugen ----------

    static Sprite Create(string key, int size, Func<Vector2, float> sdf, float border)
    {
        Sprite s;
        if (cache.TryGetValue(key, out s) && s != null) return s;

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var pixel = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = sdf(new Vector2(x + 0.5f, y + 0.5f));
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - d) * 255f);
                pixel[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        tex.SetPixels32(pixel);
        tex.Apply();

        s = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        cache[key] = s;
        return s;
    }
}
