using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Zweiter Teil des Wald-Generators: Landschaftsdetails (Bergsee, Wasserfall, Wanderweg, Almen, Stromleitung,
/// Sendemast, Gipfelkreuz, Tiere, Personen) sowie Flugverbotszonen und Notlandeplätze.
/// </summary>
public partial class WaldGenerator
{
    // ---------------------------------------------------------------- Planung (vor dem Terrain)

    float[,] sperr;   // hier wächst / steht nichts
    float[,] ufer;    // Kies an Seitenbach und See
    List<Vector2> forstwegPunkte;
    List<Vector2> bachPfad, wanderweg = new();
    List<float> bachHoehe;
    Vector2 seePos, mastPos, kreuzPos, almPos, talweidePos, wildzonePos;
    float seeHoehe;
    bool seeAktiv, kreuzAktiv;
    readonly List<Vector2> notPlaetze = new();
    const float SeeRadius = 34f, WildRadius = 110f, MastRadius = 90f;

    float Feld(float[,] f, Vector2 p) =>
        f[Mathf.Clamp(Mathf.RoundToInt(p.y / zelle), 0, HeightRes - 1), Mathf.Clamp(Mathf.RoundToInt(p.x / zelle), 0, HeightRes - 1)];

    void Sperre(Vector2 p, float r) => Rastere(new List<Vector2> { p, p + Vector2.right * 0.01f }, r, sperr);

    float AbstandSeilbahn(Vector2 p) => AbstandZuStrecke(p, talstationPos, bergstationPos);

    bool AmRand(Vector2 p, float rand) => p.x < rand || p.y < rand || p.x > groesse - rand || p.y > groesse - rand;

    void PlaneDetails()
    {
        sperr = new float[HeightRes, HeightRes];
        ufer = new float[HeightRes, HeightRes];
        notPlaetze.Clear();
        wanderweg.Clear();
        bachPfad = null;
        seeAktiv = kreuzAktiv = false;
        if (!detailsErzeugen) return;

        Vector2 d = (huettePos - startPos).normalized, quer = new Vector2(-d.y, d.x);
        float strecke = Vector2.Distance(startPos, huettePos);

        // Wildruhezone knapp neben der direkten Linie: der kürzeste Weg führt durch die Zone
        wildzonePos = startPos + d * strecke * 0.42f + quer * 75f;

        // Notlandeplätze: flache Stellen seitlich der Route, abseits von Seilbahn und Verbotszone
        foreach (float t in new[] { 0.28f, 0.55f, 0.78f })
            if (SucheFlach(startPos + d * strecke * t, 240f, 12f, 45f, out Vector2 np))
            {
                notPlaetze.Add(np);
                Einebnen(np, 7f, 20f);
                Sperre(np, 14f);
            }

        // Weiden: im Tal und unterhalb der Hütte
        talweidePos = new Vector2(startPos.x + 190f, TalZ(startPos.x + 190f) + 62f);
        Sperre(talweidePos, 42f);
        if (!SucheFlach(huettePos, 190f, 16f, 35f, out almPos)) almPos = huettePos + huetteRichtung * 75f;
        Sperre(almPos, 30f);

        BerechneNeigung();
        PlaneMastUndKreuz();
        PlaneSeeUndBach();

        // Stromleitung neben der Talstraße
        var trasse = new List<Vector2>();
        for (float x = 0f; x <= groesse; x += 10f) trasse.Add(new Vector2(x, TalZ(x) - 66f));
        Rastere(trasse, 6f, sperr);
    }

    /// <summary>Flachste Stelle im Umkreis, mit Abstand zu Seilbahn, Start, Hütte und bereits Gebautem.</summary>
    bool SucheFlach(Vector2 um, float umkreis, float r, float seilAbstand, out Vector2 best)
    {
        best = um;
        float bestWert = float.MaxValue;
        for (float y = -umkreis; y <= umkreis; y += 8f)
        for (float x = -umkreis; x <= umkreis; x += 8f)
        {
            Vector2 p = um + new Vector2(x, y);
            if (AmRand(p, 80f) || Vector2.Distance(p, um) > umkreis) continue;
            if (AbstandSeilbahn(p) < seilAbstand || Vector2.Distance(p, startPos) < 95f || Vector2.Distance(p, huettePos) < 70f) continue;
            if (Vector2.Distance(p, wildzonePos) < WildRadius + 25f || Feld(sperr, p) > 0f) continue;
            if (Mathf.Abs(p.y - TalZ(p.x)) < 90f) continue;
            float w = MittlereNeigung(p, r) + Vector2.Distance(p, um) * 0.02f;
            if (w < bestWert) { bestWert = w; best = p; }
        }
        return bestWert < float.MaxValue;
    }

    bool SichtFrei(Vector3 a, Vector3 b)
    {
        int n = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / 15f), 4, 150);
        for (int i = 1; i < n; i++)
        {
            Vector3 q = Vector3.Lerp(a, b, i / (float)n);
            if (HoeheWelt(new Vector2(q.x, q.z)) > q.y) return false;
        }
        return true;
    }

    /// <summary>Sendemast dort, wo er die Route am besten abdeckt; Gipfelkreuz auf dem höchsten Gipfel bei der Hütte.</summary>
    void PlaneMastUndKreuz()
    {
        float bestMast = float.MinValue, bestKreuz = float.MinValue;
        for (float z = 120f; z < groesse - 120f; z += 24f)
        for (float x = 120f; x < groesse - 120f; x += 24f)
        {
            Vector2 p = new Vector2(x, z);
            float dh = Vector2.Distance(p, huettePos), ds = AbstandZuStrecke(p, startPos, huettePos);
            if (ds < 240f || ds > 900f || dh < 260f) continue;
            float h = HoeheWelt(p);
            int frei = 0;
            for (int i = 1; i <= 12; i++)
            {
                Vector2 q = Vector2.Lerp(startPos, huettePos, i / 12f);
                if (SichtFrei(new Vector3(x, h + 20f, z), new Vector3(q.x, HoeheWelt(q) + 40f, q.y))) frei++;
            }
            float wert = frei * 10f + h * 0.01f - MittlereNeigung(p, 10f) * 0.4f;
            if (wert > bestMast) { bestMast = wert; mastPos = p; }
        }
        for (float z = 120f; z < groesse - 120f; z += 12f)
        for (float x = 120f; x < groesse - 120f; x += 12f)
        {
            Vector2 p = new Vector2(x, z);
            float dh = Vector2.Distance(p, huettePos), h = HoeheWelt(p);
            if (dh < 120f || dh > 900f || Vector2.Distance(p, mastPos) < 200f) continue;
            if (h - dh * 0.15f > bestKreuz) { bestKreuz = h - dh * 0.15f; kreuzPos = p; kreuzAktiv = true; }
        }
        Einebnen(mastPos, 6f, 16f);
        Sperre(mastPos, 10f);
        if (kreuzAktiv) { Einebnen(kreuzPos, 2.5f, 9f); Sperre(kreuzPos, 6f); }
    }

    void PlaneSeeUndBach()
    {
        // Karsee: flache Mulde im Bereich der Waldgrenze, in Sichtweite der Route
        float best = float.MaxValue;
        for (float z = 150f; z < groesse - 150f; z += 16f)
        for (float x = 150f; x < groesse - 150f; x += 16f)
        {
            Vector2 p = new Vector2(x, z);
            float nn = NN(HoeheWelt(p));
            if (nn < waldgrenze - 170f || nn > waldgrenze + 260f) continue;
            float ds = AbstandZuStrecke(p, startPos, huettePos);
            if (ds < 130f || ds > 800f || Vector2.Distance(p, huettePos) < 150f || Vector2.Distance(p, mastPos) < 130f) continue;
            if (AbstandSeilbahn(p) < 95f || Feld(sperr, p) > 0f || Vector2.Distance(p, almPos) < 110f) continue;
            if (notPlaetze.Exists(q => Vector2.Distance(q, p) < 90f)) continue;
            float w = MittlereNeigung(p, 40f) + ds * 0.012f;
            if (w < best) { best = w; seePos = p; seeAktiv = true; }
        }
        if (!seeAktiv) return;

        seeHoehe = HoeheWelt(seePos);
        // Becken: ebene Uferzone, darin eine Mulde mit unregelmäßigem Rand
        Einebnen(seePos, SeeRadius + 8f, SeeRadius + 55f);
        int rc = Mathf.CeilToInt((SeeRadius + 12f) / zelle);
        int cx = Mathf.RoundToInt(seePos.x / zelle), cz = Mathf.RoundToInt(seePos.y / zelle);
        for (int dz = -rc; dz <= rc; dz++)
        for (int dx = -rc; dx <= rc; dx++)
        {
            Vector2 v = new Vector2((cx + dx) * zelle, (cz + dz) * zelle) - seePos;
            float w = Mathf.Atan2(v.y, v.x);
            float r = SeeRadius * (0.78f + 0.4f * Mathf.PerlinNoise(Mathf.Cos(w) * 1.5f + off[14].x, Mathf.Sin(w) * 1.5f + off[14].y));
            hoehe[cz + dz, cx + dx] += 0.9f * (1f - SS(SeeRadius + 4f, SeeRadius + 12f, v.magnitude)) - 6f * (1f - SS(r * 0.45f, r, v.magnitude));
        }
        Rastere(new List<Vector2> { seePos, seePos + Vector2.right * 0.01f }, SeeRadius + 1f, ufer);
        Sperre(seePos, SeeRadius + 6f);

        // Abfluss: günstigster Weg bergab bis zum Talbach
        bachPfad = SuchePfad(seePos, p => Mathf.Abs(p.y - TalZ(p.x)) < 7f, (a, b, lang) =>
        {
            float dh = HoeheWelt(b) - HoeheWelt(a);
            float k = lang * (0.4f + Mathf.Max(0f, dh / lang) * 60f);
            if (Vector2.Distance(b, startPos) < 110f || Vector2.Distance(b, huettePos) < 80f || Vector2.Distance(b, talweidePos) < 60f) k += 4000f;
            if (notPlaetze.Exists(q => Vector2.Distance(q, b) < 24f)) k += 4000f;
            return k;
        });
        if (bachPfad == null) return;
        bachPfad = Verdichte(Weiche(bachPfad, 3), 3f);
        // natürliche Windungen statt schnurgerader Rinne (an den Enden auslaufend)
        var gewunden = new List<Vector2>(bachPfad);
        for (int i = 1; i < bachPfad.Count - 1; i++)
        {
            Vector2 t = (bachPfad[i + 1] - bachPfad[i - 1]).normalized;
            float aus = Mathf.Clamp01(Mathf.Min(i, bachPfad.Count - 1 - i) / 15f);
            float w = (Mathf.PerlinNoise(i * 0.09f + off[15].x, 0.2f) - 0.5f) * 13f + (Mathf.PerlinNoise(i * 0.28f + off[15].y, 0.7f) - 0.5f) * 5f;
            gewunden[i] = bachPfad[i] + new Vector2(-t.y, t.x) * w * aus;
        }
        bachPfad = gewunden;

        bachHoehe = new List<float>();
        float y = seeHoehe + 0.2f;
        foreach (Vector2 p in bachPfad)
        {
            if (Vector2.Distance(p, seePos) > SeeRadius) y = Mathf.Min(y - 0.02f, HoeheWelt(p) - 0.3f);
            y = Mathf.Max(y, TalBoden(p.x) - 1.2f);
            bachHoehe.Add(y);
        }
        // Bachbett ausformen: um den Pfad auf Wasserhöhe, zum Rand hin wieder Originalgelände
        var ziel = new Dictionary<int, (float d, float h)>();
        for (int i = 0; i < bachPfad.Count; i++)
        {
            if (Vector2.Distance(bachPfad[i], seePos) < SeeRadius * 0.8f) continue;
            int bx = Mathf.RoundToInt(bachPfad[i].x / zelle), bz = Mathf.RoundToInt(bachPfad[i].y / zelle);
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int gx = bx + dx, gz = bz + dz;
                if (gx < 0 || gz < 0 || gx >= HeightRes || gz >= HeightRes) continue;
                float dist = Vector2.Distance(new Vector2(gx * zelle, gz * zelle), bachPfad[i]);
                int key = gz * HeightRes + gx;
                if (dist < 10f && (!ziel.TryGetValue(key, out var alt) || dist < alt.d)) ziel[key] = (dist, bachHoehe[i]);
            }
        }
        foreach (var kv in ziel)
        {
            int gz = kv.Key / HeightRes, gx = kv.Key % HeightRes;
            float bett = kv.Value.h + 0.25f - 0.9f * (1f - SS(1f, 4.5f, kv.Value.d));
            hoehe[gz, gx] = Mathf.Lerp(hoehe[gz, gx], Mathf.Max(0.5f, bett), 1f - SS(4.5f, 10f, kv.Value.d));
        }
        Rastere(bachPfad, 1.2f, ufer);
        Rastere(bachPfad, 5f, sperr);
    }

    /// <summary>Wanderweg Lichtung → Hütte: meidet Steilstufen, dadurch entstehen von selbst Serpentinen.</summary>
    void PlaneWanderweg()
    {
        if (!detailsErzeugen) return;
        Vector2 raus = startPos + (huettePos - startPos).normalized * 12f + new Vector2(-14f, 0f);
        wanderweg = SuchePfad(raus, p => Vector2.Distance(p, huettePos) < 22f, (a, b, lang) =>
        {
            float steigung = Mathf.Abs(HoeheWelt(b) - HoeheWelt(a)) / lang;
            float k = lang * (1f + Mathf.Pow(steigung / 0.25f, 3f)) * (1f + Feld(ufer, b) * 5f);
            if (seeAktiv && Vector2.Distance(b, seePos) < SeeRadius + 8f) k += 4000f;
            if (Vector2.Distance(b, almPos) < 30f) k += 400f;
            if (notPlaetze.Exists(q => Vector2.Distance(q, b) < 12f)) k += 400f;
            return k;
        }) ?? new List<Vector2>();
        if (wanderweg.Count < 2) return;
        wanderweg = Verdichte(Weiche(wanderweg, 2), 4f);
        Rastere(wanderweg, 0.6f);
    }

    /// <summary>Dijkstra auf einem 8,8-m-Raster.</summary>
    List<Vector2> SuchePfad(Vector2 von, System.Func<Vector2, bool> amZiel, System.Func<Vector2, Vector2, float, float> kosten)
    {
        const int s = 3;
        int n = (HeightRes - 1) / s + 1;
        float c = zelle * s;
        var dist = new float[n * n];
        var vor = new int[n * n];
        for (int i = 0; i < dist.Length; i++) { dist[i] = float.MaxValue; vor[i] = -1; }
        int st = Mathf.RoundToInt(von.y / c) * n + Mathf.RoundToInt(von.x / c);
        dist[st] = 0f;
        var heap = new List<(float k, int i)> { (0f, st) };
        while (heap.Count > 0)
        {
            var (k, i) = heap[0];
            var letzte = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            for (int p = 0; heap.Count > 0;)
            {
                int l = 2 * p + 1;
                if (l < heap.Count - 1 && heap[l + 1].k < heap[l].k) l++;
                if (l >= heap.Count || heap[l].k >= letzte.k) { heap[p] = letzte; break; }
                heap[p] = heap[l];
                p = l;
            }
            if (k > dist[i]) continue;
            int ix = i % n, iz = i / n;
            Vector2 a = new Vector2(ix * c, iz * c);
            if (amZiel(a))
            {
                var pfad = new List<Vector2>();
                for (int q = i; q >= 0; q = vor[q]) pfad.Add(new Vector2(q % n * c, q / n * c));
                pfad.Reverse();
                return pfad;
            }
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = ix + dx, nz = iz + dz;
                if ((dx == 0 && dz == 0) || nx < 4 || nz < 4 || nx >= n - 4 || nz >= n - 4) continue;
                Vector2 b = new Vector2(nx * c, nz * c);
                float nk = k + kosten(a, b, Vector2.Distance(a, b));
                int j = nz * n + nx;
                if (nk >= dist[j]) continue;
                dist[j] = nk;
                vor[j] = i;
                heap.Add((nk, j));
                for (int p = heap.Count - 1; p > 0 && heap[(p - 1) / 2].k > heap[p].k; p = (p - 1) / 2)
                    (heap[p], heap[(p - 1) / 2]) = (heap[(p - 1) / 2], heap[p]);
            }
        }
        return null;
    }

    static List<Vector2> Weiche(List<Vector2> p, int runden)
    {
        for (int r = 0; r < runden; r++)
        {
            var q = new List<Vector2>(p);
            for (int i = 1; i < p.Count - 1; i++) q[i] = (p[i - 1] + 2f * p[i] + p[i + 1]) / 4f;
            p = q;
        }
        return p;
    }

    static List<Vector2> Verdichte(List<Vector2> p, float abstand)
    {
        var res = new List<Vector2> { p[0] };
        for (int i = 1; i < p.Count; i++)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(p[i - 1], p[i]) / abstand));
            for (int k = 1; k <= n; k++) res.Add(Vector2.Lerp(p[i - 1], p[i], k / (float)n));
        }
        return res;
    }

    // ---------------------------------------------------------------- Bauen

    readonly List<Transform> bauten = new();      // werden am Ende zu wenigen Meshes zusammengefasst
    readonly List<GameObject> nurSommer = new();
    Transform mastObjekt;
    Transform[] notlandeObjekte;
    Material gelb, orange, kuhBraun, kuhWeiss, haut, gischt, seeMat, glut;

    Transform Gruppe(string name, Vector3 pos, float drehung = 0f)
    {
        var t = new GameObject(name).transform;
        t.SetPositionAndRotation(pos, Quaternion.Euler(0f, drehung, 0f));
        bauten.Add(t);
        return t;
    }

    GameObject MeshObjekt(string name, MeshBau mb, Transform parent, params Material[] mats)
    {
        var go = EinfachObjekt(name, mb.Bauen(name), mats);
        go.transform.SetParent(parent, false);
        return go;
    }

    void OhneCollider(GameObject go) => DestroyImmediate(go.GetComponent<Collider>());

    void BaueDetails(Mats m)
    {
        bauten.Clear();
        nurSommer.Clear();
        gelb = Mat("Wegweiser", new Color(0.95f, 0.75f, 0.05f));
        orange = Mat("Notlandeplatz", new Color(1f, 0.42f, 0.05f));
        kuhBraun = Mat("KuhBraun", new Color(0.36f, 0.20f, 0.11f));
        kuhWeiss = Mat("KuhWeiss", new Color(0.85f, 0.82f, 0.76f));
        haut = Mat("Haut", new Color(0.80f, 0.60f, 0.47f));
        glut = Mat("Warnlicht", new Color(0.8f, 0.05f, 0.03f), new Color(3f, 0.15f, 0.1f));

        BaueWasser(m);
        BaueStromleitung(m);
        BaueMast(m);
        if (kreuzAktiv) BaueGipfelkreuz(m);
        BaueWeide("Talweide", talweidePos, 34f, 9, m);
        BaueWeide("Almweide", almPos, 24f, 7, m);
        BaueStadel("Heustadel", talweidePos + new Vector2(52f, 6f), 12f, m);
        BaueStadel("Heustadel", talweidePos + new Vector2(95f, -14f), -20f, m);
        BaueStadel("Heustadel", new Vector2(startPos.x - 260f, TalZ(startPos.x - 260f) + 55f), 35f, m);
        BaueForstbruecke(m);
        BaueWanderwegDetails(m);
        BaueNotlandeplaetze(m);
        BaueZonen(m);
        BaueVoegel(m);
    }

    void BaueWasser(Mats m)
    {
        gischt = seeMat = null;
        if (!seeAktiv) return;
        Texture2D stroemung = StroemungsTextur();
        MitTextur(m.wasser, stroemung, 1f);
        gischt = new Material(m.wasser) { name = "Gischt" };
        Faerbe(gischt, new Color(0.93f, 0.96f, 1f, 0.9f));
        AssetDatabase.CreateAsset(gischt, GenOrdner + "/Materialien/Gischt.mat");
        seeMat = new Material(m.wasser) { name = "Bergsee" };
        Faerbe(seeMat, new Color(0.05f, 0.27f, 0.30f, 0.86f));
        seeMat.SetTexture("_BaseMap", null);
        AssetDatabase.CreateAsset(seeMat, GenOrdner + "/Materialien/Bergsee.mat");

        var see = Zylinder("Bergsee", null, new Vector3(seePos.x, seeHoehe + 0.1f, seePos.y), new Vector3(SeeRadius * 2.2f, 0.02f, SeeRadius * 2.2f), Quaternion.identity, seeMat);
        OhneCollider(see);
        see.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        if (bachPfad == null) return;
        // ruhige Abschnitte als Wasser, steile Stufen als weißer Wasserfall
        var mb = new MeshBau(2);
        float laengs = 0f, steilste = 0f;
        for (int i = 1; i < bachPfad.Count; i++)
        {
            Vector2 p = bachPfad[i], t = (bachPfad[Mathf.Min(i + 1, bachPfad.Count - 1)] - bachPfad[i - 1]).normalized;
            Vector2 q = new Vector2(-t.y, t.x);
            float y = Mathf.Max(bachHoehe[i], HoeheWelt(p) + 0.3f), yv = Mathf.Max(bachHoehe[i - 1], HoeheWelt(bachPfad[i - 1]) + 0.3f);
            float schritt = Vector2.Distance(p, bachPfad[i - 1]), gefaelle = (yv - y) / schritt;
            steilste = Mathf.Max(steilste, gefaelle);
            float links = 0.9f + 1.5f * Mathf.PerlinNoise(i * 0.31f, 0.7f) + 0.8f * Mathf.Clamp01(gefaelle - 0.5f);
            float rechts = 0.9f + 1.5f * Mathf.PerlinNoise(i * 0.31f, 9.7f) + 0.8f * Mathf.Clamp01(gefaelle - 0.5f);
            laengs += new Vector2(schritt, yv - y).magnitude / 6f;
            mb.Quad(gefaelle > 0.45f ? 1 : 0, new Vector3(p.x + q.x * links, y, p.y + q.y * links),
                    new Vector3(p.x - q.x * rechts, y, p.y - q.y * rechts), i > 1 ? Vector3.zero : (Vector3?)null, laengs);
        }
        var bach = MeshObjekt("Seitenbach mit Wasserfall", mb, null, m.wasser, gischt);
        AssetDatabase.CreateAsset(bach.GetComponent<MeshFilter>().sharedMesh, GenOrdner + "/Meshes/Seitenbach.asset");
        bach.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        bach.AddComponent<FliessendesWasser>().tempo = 0.45f;
        Debug.Log($"PRUEF See {seePos} {NN(seeHoehe):0} m, Bach {bachPfad.Count * 3} m lang, steilste Stufe {Mathf.Atan(steilste) * Mathf.Rad2Deg:0} Grad");
    }

    void BaueStromleitung(Mats m)
    {
        var root = Gruppe("Stromleitung", Vector3.zero);
        var spitzen = new List<(Vector3 p, Vector3 quer)>();
        for (float x = 30f; x < groesse; x += 98f)
        {
            Vector2 t = new Vector2(10f, TalZ(x + 5f) - TalZ(x - 5f)).normalized;
            Vector3 fuss = Welt(new Vector2(x, TalZ(x) - 66f)), quer = new Vector3(-t.y, 0f, t.x);
            var mast = new GameObject("Strommast").transform;
            mast.SetParent(root, false);
            mast.SetPositionAndRotation(fuss, Quaternion.LookRotation(new Vector3(t.x, 0f, t.y)));
            Zylinder("Mast", mast, new Vector3(0f, 6.5f, 0f), new Vector3(0.38f, 7f, 0.38f), Quaternion.identity, m.totholz);
            Box("Traverse", mast, new Vector3(0f, 12.3f, 0f), new Vector3(3.6f, 0.2f, 0.2f), m.metall);
            spitzen.Add((fuss + Vector3.up * 12.6f, quer));
        }
        var mb = new MeshBau(1);
        for (int i = 1; i < spitzen.Count; i++)
        for (int k = -1; k <= 1; k++)
        {
            Vector3 a = spitzen[i - 1].p + spitzen[i - 1].quer * k * 1.6f, b = spitzen[i].p + spitzen[i].quer * k * 1.6f;
            for (int j = 0; j < 6; j++)
            {
                Vector3 p0 = SeilPunkt(a, b, j / 6f), p1 = SeilPunkt(a, b, (j + 1) / 6f);
                mb.Zylinder(0, p0, p1, 0.035f, 0.035f, 4, false);
                var c = new GameObject("Seil-Collider");
                c.transform.SetParent(root, false);
                c.transform.SetPositionAndRotation((p0 + p1) / 2f, Quaternion.LookRotation(p1 - p0));
                var cap = c.AddComponent<CapsuleCollider>();
                cap.direction = 2;
                cap.radius = 0.12f;
                cap.height = Vector3.Distance(p0, p1) + 0.24f;
            }
        }
        MeshObjekt("Leiterseile", mb, root, m.seil);
    }

    void BaueMast(Mats m)
    {
        mastObjekt = Gruppe("Sendemast", Welt(mastPos));
        const float h = 30f;
        Box("Fundament", mastObjekt, new Vector3(0f, 0.2f, 0f), new Vector3(4f, 1.4f, 4f), m.beton);
        Box("Technikhaus", mastObjekt, new Vector3(4.2f, 1.2f, 0f), new Vector3(3f, 2.8f, 2.4f), m.beton);
        for (int ix = -1; ix <= 1; ix += 2)
        for (int iz = -1; iz <= 1; iz += 2)
            Box("Stiel", mastObjekt, new Vector3(ix * 0.8f, h / 2f, iz * 0.8f), new Vector3(0.16f, h, 0.16f), m.metall);
        var mb = new MeshBau(1);
        for (float y = 1f; y < h - 2f; y += 2f)
        for (int s = 0; s < 4; s++)
        {
            Quaternion q = Quaternion.Euler(0f, s * 90f, 0f);
            float x = ((int)(y / 2f) + s) % 2 == 0 ? -0.8f : 0.8f;
            mb.Zylinder(0, q * new Vector3(x, y, 0.8f), q * new Vector3(-x, y + 2f, 0.8f), 0.04f, 0.04f, 4, false);
        }
        MeshObjekt("Fachwerk", mb, mastObjekt, m.metall);
        for (int s = 0; s < 3; s++)
            Box("Antenne", mastObjekt, Quaternion.Euler(0f, s * 120f, 0f) * new Vector3(0f, h - 3f, 1.4f), new Vector3(0.35f, 2.4f, 0.35f), m.markierung);
        Zylinder("Richtfunk", mastObjekt, new Vector3(0f, h - 8f, 1.2f), new Vector3(1.8f, 0.25f, 1.8f), Quaternion.Euler(90f, 0f, 0f), m.markierung);
        Zylinder("Spitze", mastObjekt, new Vector3(0f, h + 2f, 0f), new Vector3(0.12f, 2f, 0.12f), Quaternion.identity, m.fahneRot);
        Box("Warnlicht", mastObjekt, new Vector3(0f, h + 4.1f, 0f), Vector3.one * 0.5f, glut);
    }

    void BaueGipfelkreuz(Mats m)
    {
        Vector2 blick = huettePos - kreuzPos;
        var root = Gruppe("Gipfelkreuz", Welt(kreuzPos), Mathf.Atan2(blick.x, blick.y) * Mathf.Rad2Deg);
        Box("Stamm", root, new Vector3(0f, 2.6f, 0f), new Vector3(0.32f, 6f, 0.32f), m.holz);
        Box("Balken", root, new Vector3(0f, 4.2f, 0f), new Vector3(2.8f, 0.3f, 0.3f), m.holz);
        for (int s = -1; s <= 1; s += 2)
            Box("Abspannung", root, new Vector3(s * 1.3f, 1.8f, 0f), new Vector3(0.04f, 4.4f, 0.04f), m.seil)
                .transform.localRotation = Quaternion.Euler(0f, 0f, s * 35f);
    }

    void BaueStadel(string name, Vector2 pos, float drehung, Mats m)
    {
        float tief = 0f;
        for (int ix = -1; ix <= 1; ix += 2)
        for (int iz = -1; iz <= 1; iz += 2)
            tief = Mathf.Max(tief, HoeheWelt(pos) - HoeheWelt(pos + new Vector2(ix * 3.5f, iz * 3f)));
        var s = Gruppe(name, Welt(pos), drehung);
        Box("Steinsockel", s, new Vector3(0f, 0.15f - tief / 2f, 0f), new Vector3(7f, tief + 0.7f, 5.4f), m.stein);
        Box("Wand", s, new Vector3(0f, 2f, 0f), new Vector3(6.8f, 3.2f, 5.2f), m.holzDunkel);
        Box("Tor", s, new Vector3(0f, 1.7f, 2.62f), new Vector3(2.2f, 2.4f, 0.06f), m.holz);
        Satteldach(s, new Vector3(0f, 3.6f, 0f), 6.8f, 5.2f, 30f, m.dach, m.holzDunkel);
    }

    void BaueWeide(string name, Vector2 mitte, float r, int kuehe, Mats m)
    {
        var root = Gruppe(name, Welt(mitte));
        var mb = new MeshBau(1);
        int n = Mathf.RoundToInt(r * 2f * Mathf.PI / 4f);
        Vector3 Punkt(int i)
        {
            float w = i / (float)n * Mathf.PI * 2f;
            float rr = r * (0.85f + 0.3f * Mathf.PerlinNoise(Mathf.Cos(w) + 7.3f, Mathf.Sin(w) + 3.1f));
            return Welt(mitte + new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * rr);
        }
        for (int i = 0; i < n; i++)
        {
            Vector3 a = Punkt(i), b = Punkt((i + 1) % n), la = a - root.position, lb = b - root.position;
            mb.Zylinder(0, la - Vector3.up * 0.3f, la + Vector3.up * 1.2f, 0.07f, 0.06f, 5, true);
            if (i == 0) continue; // Durchgang
            mb.Zylinder(0, la + Vector3.up * 0.55f, lb + Vector3.up * 0.55f, 0.045f, 0.045f, 4, false);
            mb.Zylinder(0, la + Vector3.up * 1f, lb + Vector3.up * 1f, 0.045f, 0.045f, 4, false);
            var c = new GameObject("Zaun-Collider");
            c.transform.SetParent(root, false);
            c.transform.SetPositionAndRotation((a + b) / 2f + Vector3.up * 0.5f, Quaternion.LookRotation(b - a));
            c.AddComponent<BoxCollider>().size = new Vector3(0.12f, 1.3f, Vector3.Distance(a, b));
        }
        MeshObjekt("Holzzaun", mb, root, m.totholz);
        Box("Traenke", root, new Vector3(2f, 0.35f + Welt(mitte + new Vector2(2f, 1f)).y - root.position.y, 1f), new Vector3(2.4f, 0.7f, 0.8f), m.totholz);

        GameObject kuhA = KuhPrefab("KuhBraun", kuhBraun, kuhBraun), kuhB = KuhPrefab("KuhGefleckt", kuhWeiss, kuhBraun);
        var herde = new GameObject("Kuehe").transform;
        herde.SetParent(root, false);
        nurSommer.Add(herde.gameObject);
        var plaetze = new List<Vector2>();
        for (int v = 0; v < 200 && plaetze.Count < kuehe; v++)
        {
            float w = R(0f, Mathf.PI * 2f);
            Vector2 p = mitte + new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * R(4f, r * 0.75f);
            if (plaetze.Exists(q => Vector2.Distance(p, q) < 4f)) continue;
            plaetze.Add(p);
            Vector3 nrm = td.GetInterpolatedNormal(p.x / groesse, p.y / groesse);
            Setze(Rand() < 0.6f ? kuhA : kuhB, Welt(p),
                  Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, nrm, 0.6f)) * Quaternion.Euler(0f, R(0f, 360f), 0f),
                  Vector3.one * R(0.9f, 1.05f), herde);
        }
    }

    GameObject KuhPrefab(string name, Material fell, Material flecken)
    {
        var da = AssetDatabase.LoadAssetAtPath<GameObject>(GenOrdner + "/Prefabs/" + name + ".prefab");
        if (da != null) return da;
        var mb = new MeshBau(2);
        mb.Klumpen(0, new Vector3(0f, 1.05f, 0f), 0.42f, new Vector3(0.85f, 0.95f, 2.1f), 0.06f, 8, 10);
        mb.Klumpen(1, new Vector3(0.08f, 1.16f, 0.25f), 0.34f, new Vector3(0.95f, 0.95f, 1.1f), 0.1f, 6, 8);
        mb.Zylinder(0, new Vector3(0f, 1.15f, 0.75f), new Vector3(0f, 0.75f, 1.2f), 0.24f, 0.16f, 7, false);   // Hals, grasend
        mb.Klumpen(1, new Vector3(0f, 0.55f, 1.38f), 0.17f, new Vector3(0.9f, 1.6f, 1f), 0.04f, 6, 8);          // Kopf
        for (int ix = -1; ix <= 1; ix += 2)
        {
            mb.Zylinder(0, new Vector3(ix * 0.22f, 0f, 0.6f), new Vector3(ix * 0.2f, 0.95f, 0.55f), 0.07f, 0.11f, 6, false);
            mb.Zylinder(0, new Vector3(ix * 0.22f, 0f, -0.65f), new Vector3(ix * 0.2f, 0.95f, -0.55f), 0.07f, 0.13f, 6, false);
            mb.Zylinder(0, new Vector3(ix * 0.1f, 0.8f, 1.35f), new Vector3(ix * 0.28f, 0.95f, 1.38f), 0.03f, 0.01f, 5, false); // Hörner
        }
        mb.Zylinder(0, new Vector3(0f, 1.2f, -0.85f), new Vector3(0f, 0.5f, -0.98f), 0.03f, 0.04f, 5, false);
        var go = EinfachObjekt(name, mb.Bauen(name), fell, flecken);
        var col = go.AddComponent<CapsuleCollider>();
        col.direction = 2; col.radius = 0.45f; col.height = 2.3f; col.center = new Vector3(0f, 1f, 0.1f);
        return AlsPrefab(go);
    }

    /// <summary>Brücke, wo der Forstweg den Talbach quert.</summary>
    void BaueForstbruecke(Mats m)
    {
        for (int i = 1; i < forstwegPunkte.Count; i++)
        {
            Vector2 a = forstwegPunkte[i - 1], b = forstwegPunkte[i];
            if ((a.y - TalZ(a.x)) * (b.y - TalZ(b.x)) > 0f) continue;
            Vector2 p = (a + b) / 2f, t = (b - a).normalized;
            // kreuzt der Weg schräg, muss die Brücke länger sein
            float lang = Mathf.Clamp(24f / Mathf.Max(0.4f, Mathf.Abs(t.y)), 24f, 44f);
            Bruecke("Forstbruecke", p, t, lang, 4.6f, Mathf.Max(HoeheWelt(p + t * lang / 2f), HoeheWelt(p - t * lang / 2f)) + 0.1f, m);
            return;
        }
    }

    void Bruecke(string name, Vector2 p, Vector2 t, float lang, float breit, float y, Mats m)
    {
        var br = Gruppe(name, new Vector3(p.x, y, p.y), Mathf.Atan2(t.x, t.y) * Mathf.Rad2Deg);
        Box("Fahrbahn", br, Vector3.zero, new Vector3(breit, 0.3f, lang), m.holz);
        for (int s = -1; s <= 1; s += 2)
        {
            Box("Laengstraeger", br, new Vector3(s * breit * 0.35f, -0.4f, 0f), new Vector3(0.35f, 0.5f, lang), m.holzDunkel);
            Box("Gelaender", br, new Vector3(s * breit * 0.48f, 1.1f, 0f), new Vector3(0.12f, 0.14f, lang), m.holzDunkel);
            Box("Gelaender", br, new Vector3(s * breit * 0.48f, 0.65f, 0f), new Vector3(0.08f, 0.12f, lang), m.holzDunkel);
            for (float z = -lang / 2f + 0.2f; z <= lang / 2f; z += 2.4f)
                Box("Pfosten", br, new Vector3(s * breit * 0.48f, 0.55f, z), new Vector3(0.14f, 1.2f, 0.14f), m.holzDunkel);
        }
    }

    void BaueWanderwegDetails(Mats m)
    {
        if (wanderweg.Count < 30) { Debug.LogWarning("Kein Wanderweg zur Hütte gefunden."); return; }

        // Wegweiser am Anfang, unterwegs und oben
        foreach (float t in new[] { 0.015f, 0.33f, 0.62f, 0.97f })
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(t * (wanderweg.Count - 1)), 1, wanderweg.Count - 2);
            Vector2 r = (wanderweg[i + 1] - wanderweg[i - 1]).normalized;
            var w = Gruppe("Wegweiser", Welt(wanderweg[i] + new Vector2(-r.y, r.x) * 2f), Mathf.Atan2(r.x, r.y) * Mathf.Rad2Deg);
            Zylinder("Pfosten", w, new Vector3(0f, 1.2f, 0f), new Vector3(0.1f, 1.35f, 0.1f), Quaternion.identity, m.metall);
            for (int k = 0; k < 3; k++)
            {
                float vor = k == 1 ? -0.42f : 0.42f;
                Box("Schild", w, new Vector3(0f, 2.35f - k * 0.24f, vor), new Vector3(0.04f, 0.19f, 0.85f), gelb);
                Box("Wegmarke", w, new Vector3(0f, 2.35f - k * 0.24f, vor * 1.85f), new Vector3(0.05f, 0.07f, 0.12f), m.fahneRot);
            }
        }

        // Steg, wo der Weg den Seitenbach quert
        int letzter = -100;
        for (int i = 1; bachPfad != null && i < wanderweg.Count; i++)
        for (int j = 1; j < bachPfad.Count; j++)
        {
            if (i - letzter < 8 || !Schneidet(wanderweg[i - 1], wanderweg[i], bachPfad[j - 1], bachPfad[j])) continue;
            letzter = i;
            Vector2 p = (wanderweg[i - 1] + wanderweg[i]) / 2f, t = (wanderweg[i] - wanderweg[i - 1]).normalized;
            Bruecke("Steg", p, t, 13f, 1.5f, Mathf.Max(HoeheWelt(p + t * 6f), HoeheWelt(p - t * 6f), bachHoehe[j] + 1f) + 0.1f, m);
        }

        // Wanderer
        var pfad = new List<Vector3>();
        for (int i = 8; i < wanderweg.Count - 4; i += 2) pfad.Add(Welt(wanderweg[i]));
        float lang = 0f, steilste = 0f;
        for (int i = 1; i < pfad.Count; i++)
        {
            lang += Vector3.Distance(pfad[i - 1], pfad[i]);
            steilste = Mathf.Max(steilste, Mathf.Abs(pfad[i].y - pfad[i - 1].y) / Vector3.Distance(pfad[i], pfad[i - 1]));
        }
        Debug.Log($"PRUEF Wanderweg {lang:0} m, steilste Stelle {Mathf.Asin(steilste) * Mathf.Rad2Deg:0} Grad");

        var gruppe = new GameObject("Wandergruppe").transform;
        var jacken = new[] { m.kisteRot, m.kisteBlau, orange, m.laden, m.kisteRot };
        var orte = new[] { 0.12f, 0.123f, 0.45f, 0.72f, 0.9f };
        for (int i = 0; i < 5; i++)
        {
            var mb = new MeshBau(4);
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Zylinder(0, new Vector3(s * 0.1f, 0f, s * 0.12f), new Vector3(s * 0.09f, 0.85f, 0f), 0.07f, 0.1f, 7, true);
                mb.Zylinder(1, new Vector3(s * 0.3f, 0.95f, 0.18f), new Vector3(s * 0.24f, 1.4f, 0f), 0.05f, 0.07f, 6, true);
                mb.Zylinder(3, new Vector3(s * 0.36f, 0f, 0.3f), new Vector3(s * 0.32f, 1f, 0.2f), 0.015f, 0.015f, 4, false); // Stöcke
            }
            mb.Zylinder(1, new Vector3(0f, 0.8f, 0f), new Vector3(0f, 1.48f, 0f), 0.2f, 0.19f, 9, true);
            mb.Klumpen(2, new Vector3(0f, 1.65f, 0.02f), 0.13f, new Vector3(0.9f, 1.1f, 1f), 0.02f, 7, 9);
            mb.Klumpen(3, new Vector3(0f, 1.22f, -0.27f), 0.22f, new Vector3(0.85f, 1.2f, 0.6f), 0.05f, 6, 8);
            var go = MeshObjekt("Wanderer " + (i + 1), mb, gruppe, m.pad, jacken[i], haut, m.holzDunkel);
            AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh, GenOrdner + "/Meshes/Wanderer" + i + ".asset");
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.35f; col.height = 1.8f; col.center = new Vector3(0f, 0.9f, 0f);
            go.AddComponent<Rigidbody>().isKinematic = true;
            var w = go.AddComponent<Wanderer>();
            w.weg = pfad.ToArray();
            w.strecke = lang * orte[i];
            go.transform.position = pfad[Mathf.RoundToInt((pfad.Count - 1) * orte[i])];
        }
    }

    static bool Schneidet(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float K(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
        return K(a, b, c) * K(a, b, d) < 0f && K(c, d, a) * K(c, d, b) < 0f;
    }

    void BaueNotlandeplaetze(Mats m)
    {
        notlandeObjekte = new Transform[notPlaetze.Count];
        for (int i = 0; i < notPlaetze.Count; i++)
        {
            var root = Gruppe("Notlandeplatz " + (i + 1), Welt(notPlaetze[i]));
            notlandeObjekte[i] = root;
            var platte = Zylinder("Landeplatz-Not", root, new Vector3(0f, 0.15f, 0f), new Vector3(9f, 0.15f, 9f), Quaternion.identity, orange);
            OhneCollider(platte); // Kapsel-Collider wäre viel zu hoch
            platte.AddComponent<BoxCollider>();
            OhneCollider(Zylinder("Flaeche", root, new Vector3(0f, 0.16f, 0f), new Vector3(7.8f, 0.15f, 7.8f), Quaternion.identity, m.pad));
            OhneCollider(Box("Kreuz", root, new Vector3(0f, 0.32f, 0f), new Vector3(4f, 0.02f, 0.6f), orange));
            OhneCollider(Box("Kreuz", root, new Vector3(0f, 0.32f, 0f), new Vector3(0.6f, 0.02f, 4f), orange));
            Zylinder("Windsack-Mast", root, new Vector3(5.5f, 2.5f, 0f), new Vector3(0.08f, 2.5f, 0.08f), Quaternion.identity, m.metall);
            OhneCollider(Zylinder("Windsack", root, new Vector3(5.5f, 4.7f, 0.7f), new Vector3(0.35f, 0.6f, 0.35f), Quaternion.Euler(80f, 0f, 0f), orange));
        }
    }

    void BaueZonen(Mats m)
    {
        Material wand = WolkenMat("Verbotszone", null, new Color(0.95f, 0.08f, 0.05f, 0.1f), Vector2.zero);
        Zone("Wildruhezone", wildzonePos, WildRadius, 150f, wand, m);
        Zone("Sendemast", mastPos, MastRadius, 110f, wand, m);
    }

    void Zone(string name, Vector2 pos, float r, float hoch, Material wand, Mats m)
    {
        var go = new GameObject("Flugverbotszone " + name);
        go.transform.position = Welt(pos);
        var z = go.AddComponent<Flugverbotszone>();
        z.bezeichnung = name; z.radius = r; z.hoehe = hoch;
        // sichtbare Begrenzung: offener Zylindermantel, der bis unter das Gelände reicht
        var mb = new MeshBau(1);
        mb.Zylinder(0, new Vector3(0f, -200f, 0f), new Vector3(0f, hoch, 0f), r, r, 48, false);
        var mantel = MeshObjekt("Begrenzung", mb, go.transform, wand);
        AssetDatabase.CreateAsset(mantel.GetComponent<MeshFilter>().sharedMesh, GenOrdner + "/Meshes/Zone" + name + ".asset");
        mantel.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        // Schilder ringsum
        var schilder = Gruppe("Schilder " + name, go.transform.position);
        for (int w = 0; w < 360; w += 30)
        {
            Vector3 d = Quaternion.Euler(0f, w, 0f) * Vector3.forward * (r + 2f);
            var s = new GameObject("Schild").transform;
            s.SetParent(schilder, false);
            s.SetPositionAndRotation(Welt(pos + new Vector2(d.x, d.z)), Quaternion.Euler(0f, w, 0f));
            Zylinder("Pfosten", s, new Vector3(0f, 1.1f, 0f), new Vector3(0.08f, 1.2f, 0.08f), Quaternion.identity, m.metall);
            OhneCollider(Zylinder("Tafel", s, new Vector3(0f, 2.3f, 0.06f), new Vector3(0.9f, 0.02f, 0.9f), Quaternion.Euler(90f, 0f, 0f), m.fahneRot));
            OhneCollider(Zylinder("Tafel", s, new Vector3(0f, 2.3f, 0.09f), new Vector3(0.62f, 0.02f, 0.62f), Quaternion.Euler(90f, 0f, 0f), m.markierung));
        }
    }

    void BaueVoegel(Mats m)
    {
        var mb = new MeshBau(1);
        mb.Klumpen(0, Vector3.zero, 0.13f, new Vector3(0.9f, 0.8f, 2.6f), 0.03f, 6, 8);
        for (int s = -1; s <= 1; s += 2)
        {
            mb.Klumpen(0, new Vector3(s * 0.5f, 0.06f, 0.05f), 0.45f, new Vector3(1f, 0.06f, 0.42f), 0.05f, 4, 8);
            mb.Klumpen(0, new Vector3(s * 1f, 0.16f, -0.02f), 0.35f, new Vector3(1f, 0.06f, 0.38f), 0.05f, 4, 8);
        }
        mb.Klumpen(0, new Vector3(0f, 0f, -0.42f), 0.18f, new Vector3(0.9f, 0.08f, 1f), 0.05f, 4, 8);
        var go = EinfachObjekt("Greifvogel", mb.Bauen("Greifvogel"), m.holzDunkel);
        go.AddComponent<BoxCollider>().size = new Vector3(2.4f, 0.35f, 1f);
        go.AddComponent<Rigidbody>().isKinematic = true;
        go.AddComponent<Greifvogel>();
        var prefab = AlsPrefab(go);
        var root = new GameObject("Greifvoegel").transform;
        Vector2 d = huettePos - startPos, quer = new Vector2(-d.y, d.x).normalized;
        foreach (var (t, seite, ueber) in new[] { (0.2f, -70f, 38f), (0.5f, -90f, 42f), (0.85f, 80f, 35f), (0.86f, 110f, 42f) })
        {
            Vector2 p = startPos + d * t + quer * seite;
            var v = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            v.transform.SetParent(root, false);
            var g = v.GetComponent<Greifvogel>();
            float hoechste = 0f;
            for (int w = 0; w < 16; w++)
                hoechste = Mathf.Max(hoechste, HoeheWelt(p + new Vector2(Mathf.Cos(w * 0.393f), Mathf.Sin(w * 0.393f)) * g.radius));
            g.mitte = new Vector3(p.x, hoechste + ueber, p.y);
            g.phase = R(0f, 6f);
            v.transform.position = g.mitte + Vector3.right * g.radius;
        }
    }
}
