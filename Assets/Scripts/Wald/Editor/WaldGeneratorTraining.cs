using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dritter Teil des Wald-Generators: Trainingsaufträge, Winter-Varianten, Niederschlag,
/// Strukturtexturen und das Zusammenfassen der Bauwerke (Performance).
/// </summary>
public partial class WaldGenerator
{
    void ErzeugeWaldRenderer()
    {
        var go = new GameObject("WaldRenderer");
        go.SetActive(false);
        go.AddComponent<WaldRenderer>().terrain = terrain;
        go.SetActive(true);
    }

    void ErzeugeTraining(Mats m)
    {
        var go = new GameObject("Training");
        var j = go.AddComponent<Jahreszeiten>();
        j.hauptTerrain = terrain;
        j.wald = Object.FindFirstObjectByType<WaldRenderer>();
        j.nurSommer = nurSommer.ToArray();
        ErzeugeWinter(j, m);

        go.AddComponent<WaldLeistung>();
        var l = go.AddComponent<Trainingsleiter>();
        l.jahreszeiten = j;
        l.wetter = Object.FindFirstObjectByType<WetterNebel>();
        l.terrain = terrain;
        l.start = GameObject.Find("Start-Lichtung")?.transform;
        l.ziel = GameObject.Find("Landeplatz-Huette")?.transform;
        l.sendemast = mastObjekt;
        l.notlandeplaetze = notlandeObjekte;
        l.meereshoeheNull = meereshoeheNull;
        l.auftraege = new[]
        {
            new Trainingsauftrag { name = "1  Einstieg", beschreibung = "Sommer, mittags, klare Sicht. Lerne die Strecke kennen.", wetter = Wetterlage.Klar, tageszeit = Tageszeit.Mittag },
            new Trainingsauftrag { name = "2  Nebelschicht", beschreibung = $"Zwischen {nebelUntergrenze:0} und {nebelObergrenze:0} m liegt dichter Nebel. Du musst hindurch.", wetter = Wetterlage.Nebelschicht, tageszeit = Tageszeit.Mittag },
            new Trainingsauftrag { name = "3  Regen am Morgen", beschreibung = "Tiefe Wolken, Regen und mäßige Sicht.", wetter = Wetterlage.Regen, tageszeit = Tageszeit.Morgen },
            new Trainingsauftrag { name = "4  Winterversorgung", beschreibung = "Verschneite Landschaft, dichter Schneefall, rund 400 m Sicht.", wetter = Wetterlage.Schneefall, tageszeit = Tageszeit.Mittag, jahreszeit = Jahreszeit.Winter },
            new Trainingsauftrag { name = "5  Notfall in der Dämmerung", beschreibung = "Unterwegs fällt ein System aus: rechtzeitig einen Notlandeplatz erreichen.", wetter = Wetterlage.Klar, tageszeit = Tageszeit.Daemmerung, notfall = true },
        };

        // Beleuchtung der beiden Landeplätze für die Dämmerung
        var lichter = new List<Light>();
        foreach (Transform t in new[] { l.start, l.ziel })
        {
            if (t == null) continue;
            var lg = new GameObject("Landeplatz-Licht");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0f, 6f, 0f);
            var li = lg.AddComponent<Light>();
            li.type = LightType.Point; li.range = 24f; li.intensity = 60f; li.color = new Color(1f, 0.85f, 0.6f);
            li.shadows = LightShadows.None; li.enabled = false;
            lichter.Add(li);
        }
        l.wetter.nachtlichter = lichter.ToArray();

        int frei = 0;
        for (int i = 0; i <= 20; i++)
        {
            Vector2 q = Vector2.Lerp(startPos, huettePos, i / 20f);
            Vector3 p = new Vector3(q.x, HoeheWelt(q) + 40f, q.y);
            if (SichtFrei(Welt(startPos) + Vector3.up * 3f, p) || SichtFrei(Welt(mastPos) + Vector3.up * 20f, p)) frei++;
        }
        Debug.Log($"PRUEF Funkabdeckung 40 m ueber der direkten Linie: {frei}/21, Mast {mastPos} {NN(HoeheWelt(mastPos)):0} m, " +
                  $"Notlandeplaetze {notPlaetze.Count}, Kreuz {kreuzPos} {NN(HoeheWelt(kreuzPos)):0} m, Alm {almPos}, Wildzone {wildzonePos}");
    }

    void ErzeugeWinter(Jahreszeiten j, Mats m)
    {
        // Boden: alles außer steilem Fels liegt unter Schnee
        Color weiss = new Color(0.98f, 0.98f, 1f), schatten = new Color(0.82f, 0.86f, 0.92f);
        var sommer = new List<TerrainLayer>(td.terrainLayers);
        var winter = new List<TerrainLayer>
        {
            Layer("WieseWinter", schatten, weiss, 0.05f, 11f),
            Layer("WaldbodenWinter", new Color(0.66f, 0.68f, 0.70f), weiss, 0.4f, 8f),
            Layer("AlmwieseWinter", schatten, weiss, 0.05f, 13f),
            Layer("FelsWinter", new Color(0.36f, 0.36f, 0.38f), new Color(0.80f, 0.82f, 0.86f), 0.1f, 18f),
            Layer("GeroellWinter", new Color(0.62f, 0.64f, 0.67f), weiss, 0.3f, 7f),
            sommer[5],
            Layer("SchotterWinter", new Color(0.62f, 0.60f, 0.58f), new Color(0.88f, 0.89f, 0.92f), 0.4f, 6f),
        };
        sommer.Add(AssetDatabase.LoadAssetAtPath<TerrainLayer>(GenOrdner + "/Texturen/WaldFern.terrainlayer"));
        winter.Add(Layer("WaldFernWinter", new Color(0.30f, 0.36f, 0.36f), new Color(0.72f, 0.76f, 0.80f), 0.3f, 30f));
        j.bodenSommer = sommer.ToArray();
        j.bodenWinter = winter.ToArray();

        Material Verschneit(Material vorlage, Color f)
        {
            var w = new Material(vorlage) { name = vorlage.name + "Winter" };
            Faerbe(w, f);
            AssetDatabase.CreateAsset(w, GenOrdner + "/Materialien/" + w.name + ".mat");
            return w;
        }
        Material nadel = Verschneit(m.nadelnA, new Color(0.62f, 0.70f, 0.70f)), eis = Verschneit(m.wasser, new Color(0.78f, 0.88f, 0.94f, 0.95f));
        var paare = new List<(Material s, Material w)>
        {
            (m.nadelnA, nadel), (m.nadelnB, nadel), (m.latsche, Verschneit(m.latsche, new Color(0.80f, 0.85f, 0.87f))),
            (m.laerche, null), (m.laubA, null), (m.laubB, null), (m.busch, null), // kahl
            (m.dach, Verschneit(m.dach, new Color(0.95f, 0.96f, 1f))), (m.fels, Verschneit(m.fels, new Color(0.80f, 0.82f, 0.85f))),
            (m.totholz, Verschneit(m.totholz, new Color(0.66f, 0.65f, 0.64f))), (m.wasser, eis)
        };
        if (gischt != null) { paare.Add((gischt, eis)); paare.Add((seeMat, eis)); }
        j.materialSommer = paare.ConvertAll(p => p.s).ToArray();
        j.materialWinter = paare.ConvertAll(p => p.w).ToArray();
    }

    ParticleSystem Niederschlag(Transform parent, string name, bool regen)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent + 10;
        Faerbe(mat, regen ? new Color(0.75f, 0.80f, 0.86f, 0.35f) : new Color(1f, 1f, 1f, 0.9f));
        if (!regen)
        {
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, 1f - SS(0.3f, 1f, new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f)));
            mat.SetTexture("_BaseMap", SpeicherePng(tex, GenOrdner + "/Texturen/Flocke.png", true));
        }
        AssetDatabase.CreateAsset(mat, GenOrdner + "/Materialien/" + name + ".mat");

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = regen ? 1.3f : 5f;
        main.startSpeed = 0f;
        main.startSize = regen ? new ParticleSystem.MinMaxCurve(0.006f, 0.012f) : new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.maxParticles = 2500;
        main.loop = true;
        var em = ps.emission;
        em.rateOverTime = regen ? 1500f : 450f;
        var form = ps.shape;
        form.shapeType = ParticleSystemShapeType.Box;
        form.scale = new Vector3(40f, 1f, 40f);
        var v = ps.velocityOverLifetime;
        v.enabled = true;
        v.space = ParticleSystemSimulationSpace.World;
        v.x = regen ? 2f : 1.2f;
        v.y = regen ? -17f : -2.6f;
        v.z = 0.6f;
        if (!regen)
        {
            var n = ps.noise;
            n.enabled = true;
            n.strength = 0.7f;
            n.frequency = 0.3f;
            n.quality = ParticleSystemNoiseQuality.Low;
        }
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = regen ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (regen) { r.velocityScale = 0.04f; r.lengthScale = 1f; r.maxParticleSize = 0.12f; }
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.SetActive(false);
        return ps;
    }

    // ---------------------------------------------------------------- Zusammenfassen (Performance)

    /// <summary>
    /// Fasst die vielen Einzelteile jedes Bauwerks nach Material zu je einem Mesh zusammen. Collider und
    /// Objektnamen bleiben erhalten. Weit entfernte Bauwerke werden per LODGroup ausgeblendet.
    /// </summary>
    void FasseZusammen()
    {
        foreach (string n in new[] { "Start-Lichtung", "Berghuette", "Materialseilbahn" })
        {
            var go = GameObject.Find(n);
            if (go != null) bauten.Add(go.transform);
        }
        int vorher = 0, nachher = 0, nr = 0;
        foreach (Transform root in bauten)
        {
            nr++;
            var nachMat = new Dictionary<Material, List<CombineInstance>>();
            var alt = new List<MeshRenderer>();
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                // eigenständig bleiben: Tiere (Prefabs), die Fracht und die Landeplatten (Zielplatte färbt sich um)
                if (PrefabUtility.IsPartOfPrefabInstance(r) || r.name == "Fracht" || r.name == "Landeplatz" ||
                    (r.transform.parent != null && r.transform.parent.name == "Fracht-Lebensmittel")) continue;
                Mesh quelle = r.GetComponent<MeshFilter>().sharedMesh;
                for (int s = 0; s < r.sharedMaterials.Length; s++)
                {
                    if (!nachMat.TryGetValue(r.sharedMaterials[s], out var liste)) nachMat[r.sharedMaterials[s]] = liste = new List<CombineInstance>();
                    liste.Add(new CombineInstance { mesh = quelle, subMeshIndex = s, transform = root.worldToLocalMatrix * r.transform.localToWorldMatrix });
                }
                alt.Add(r);
            }
            vorher += alt.Count;
            var neu = new List<Renderer>();
            foreach (var kv in nachMat)
            {
                var mesh = new Mesh { name = root.name + "_" + kv.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                AssetDatabase.CreateAsset(mesh, $"{GenOrdner}/Meshes/Bau{nr:00}_{kv.Key.name}.asset");
                var go = EinfachObjekt("Mesh " + kv.Key.name, mesh, kv.Key);
                go.transform.SetParent(root, false);
                neu.Add(go.GetComponent<Renderer>());
            }
            nachher += neu.Count;
            foreach (MeshRenderer r in alt)
            {
                var mf = r.GetComponent<MeshFilter>();
                DestroyImmediate(r);
                DestroyImmediate(mf);
            }
            if (neu.Count == 0) continue;
            var lg = root.gameObject.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(0.006f, neu.ToArray()) });
            lg.RecalculateBounds();
        }
        bauten.Clear();
        Debug.Log($"PRUEF Bauwerke zusammengefasst: {vorher} Einzelteile -> {nachher} Meshes");
    }

    // ---------------------------------------------------------------- Texturen und Materialien

    static void Faerbe(Material m, Color f)
    {
        m.color = f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", f);
    }

    static void MitTextur(Material m, Texture2D t, float kachelung)
    {
        if (!m.HasProperty("_BaseMap")) return;
        m.SetTexture("_BaseMap", t);
        m.SetTextureScale("_BaseMap", Vector2.one * kachelung);
        EditorUtility.SetDirty(m);
    }

    /// <summary>Helligkeitsmuster, das die Materialfarbe moduliert: 0 Nadeln/Rinde, 1 Laub, 2 Bretter, 3 Stein.</summary>
    Texture2D Struktur(string name, int art)
    {
        const int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        var px = new Color[sz * sz];
        Vector2 o = new Vector2(R(0f, 99f), R(0f, 99f));
        var brett = new float[8];
        for (int i = 0; i < 8; i++) brett[i] = R(0.78f, 1f);
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float u = x / (float)sz, v = y / (float)sz, h;
            float grob = KachelRauschen(u, v, 6f, o), fein = KachelRauschen(u, v, 40f, o * 1.7f);
            if (art == 0) h = 0.45f + 0.35f * KachelRauschen(u, v, 24f, o) + 0.35f * fein + 0.1f * grob;
            else if (art == 1) h = 0.5f + 0.3f * SS(0.3f, 0.7f, fein) + 0.25f * Rand() + 0.15f * grob;
            else if (art == 2)
            {
                int b = y * 8 / sz;
                h = brett[b] * (0.85f + 0.15f * Mathf.PerlinNoise(u * 4f + b * 9f, v * 90f));
                if (y % (sz / 8) < 2) h *= 0.45f; // Fuge
            }
            else h = 0.6f + 0.35f * grob + 0.25f * (fein - 0.3f);
            h = Mathf.Clamp01(h + (Rand() - 0.5f) * 0.08f);
            px[y * sz + x] = new Color(h, h, h, 1f);
        }
        tex.SetPixels(px);
        tex.Apply();
        return SpeicherePng(tex, GenOrdner + "/Texturen/" + name + ".png", false);
    }

    /// <summary>Längsstreifen für fließendes Wasser (nahtlos in Fließrichtung).</summary>
    Texture2D StroemungsTextur()
    {
        const int sz = 256;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        var px = new Color[sz * sz];
        Vector2 o = new Vector2(R(0f, 99f), R(0f, 99f));
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float u = x / (float)sz, v = y / (float)sz;
            float f = Mathf.Lerp(Mathf.PerlinNoise(u * 22f + o.x, v * 3f + o.y), Mathf.PerlinNoise(u * 22f + o.x, (v - 1f) * 3f + o.y), v);
            float h = 0.55f + 0.45f * SS(0.35f, 0.65f, f);
            px[y * sz + x] = new Color(h, h, h, 0.75f + 0.25f * f);
        }
        tex.SetPixels(px);
        tex.Apply();
        return SpeicherePng(tex, GenOrdner + "/Texturen/Stroemung.png", false);
    }
}
