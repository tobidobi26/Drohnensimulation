using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Erzeugt die Szene "Wald": eine alpine Berg-Wald-Landschaft für die Drohnensimulation.
///
///  - Trogtal mit Bach und Talstraße, steile Flanken, Bergkämme und Gipfel bis ca. 2500 m ü. NN
///  - Realistische Höhenstufen: Mischwald (Buche/Fichte) unten, Fichten-/Lärchenwald darüber,
///    Waldgrenze (an Südhängen höher als an Nordhängen), Kampfzone mit Krüppelbäumen und Latschen,
///    Almwiesen, Geröll, Fels und Schnee in den Gipfelregionen, Lawinenstriche in steilen Hängen
///  - Start: Lichtung im Bergwald (Forstweg, Lagerhütte, Paletten mit Lebensmitteln, Landeplatz)
///  - Ziel: Berghütte knapp über der Waldgrenze mit Drohnen-Landeplatz
///  - Materialseilbahn von der Lichtung zur Hütte als reales Hindernis (Seile mit Collidern)
///
/// Aufruf: Menü "Drohnensimulation > Wald-Szene generieren..."
/// Generierte Assets: Assets/Wald/Generated, Szene: Assets/Scenes/Wald.unity. Gleicher Seed = gleiche Landschaft.
/// </summary>
public partial class WaldGenerator : EditorWindow
{
    // ---------------------------------------------------------------- Einstellungen
    public int seed = 2026;
    public float groesse = 3000f;
    public float maxHoehe = 1600f;
    public float meereshoeheNull = 950f;
    public float waldgrenze = 1700f;
    public float schneegrenze = 2300f;
    [Range(0f, 1f)] public float baumDichte = 0.85f;
    public float baumAbstand = 8f;
    public bool grasErzeugen = true;
    public bool seilbahnErzeugen = true;
    public bool wetterErzeugen = true;
    public float nebelUntergrenze = 1400f;
    public float nebelObergrenze = 1600f;
    public float sichtweiteUnten = 900f;
    public float sichtweiteImNebel = 45f;
    public bool detailsErzeugen = true;
    public GameObject drohnenPrefab;
    public GameObject[] eigeneBaumPrefabs = new GameObject[0];

    const string GenOrdner = "Assets/Wald/Generated";
    const string SzenenPfad = "Assets/Scenes/Wald.unity";
    const string DrohnenSzene = "Assets/Scenes/dronen.unity";
    const string StandardDrohnenPrefab = "Assets/Prefabs/Drohne.prefab";
    const int HeightRes = 1025;
    const int AlphaRes = 1024;

    Vector2 scroll;

    [MenuItem("Drohnensimulation/Wald-Szene generieren...")]
    static void Open() => GetWindow<WaldGenerator>("Wald-Generator");

    /// <summary>Für den Aufruf per Kommandozeile (-executeMethod WaldGenerator.GenerateBatch).</summary>
    public static void GenerateBatch()
    {
        var g = CreateInstance<WaldGenerator>();
        g.OnEnable();
        g.Generate();
        DestroyImmediate(g);
    }

    void OnEnable()
    {
        if (drohnenPrefab == null)
            drohnenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StandardDrohnenPrefab);
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Landschaft", EditorStyles.boldLabel);
        seed = EditorGUILayout.IntField("Seed", seed);
        groesse = EditorGUILayout.Slider("Kantenlänge (m)", groesse, 1000f, 4000f);
        maxHoehe = EditorGUILayout.Slider("Max. Terrain-Höhe (m)", maxHoehe, 800f, 2500f);
        meereshoeheNull = EditorGUILayout.FloatField("Talboden (m ü. NN)", meereshoeheNull);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Vegetation (Höhen in m ü. NN)", EditorStyles.boldLabel);
        waldgrenze = EditorGUILayout.Slider("Waldgrenze", waldgrenze, 1200f, 2300f);
        schneegrenze = EditorGUILayout.Slider("Schneegrenze", schneegrenze, 1800f, 3200f);
        baumDichte = EditorGUILayout.Slider("Baumdichte", baumDichte, 0f, 1f);
        baumAbstand = EditorGUILayout.Slider("Rasterabstand Bäume (m)", baumAbstand, 4f, 15f);
        grasErzeugen = EditorGUILayout.Toggle("Gras erzeugen", grasErzeugen);
        var so = new SerializedObject(this);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(eigeneBaumPrefabs)),
            new GUIContent("Eigene Baum-Prefabs (optional)",
                "Leer = generierte Low-Poly-Bäume. Sonst z. B. Bäume aus einem Asset-Store-Paket " +
                "(Prefab mit LODGroup oder MeshRenderer + CapsuleCollider)."), true);
        so.ApplyModifiedProperties();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Mission", EditorStyles.boldLabel);
        seilbahnErzeugen = EditorGUILayout.Toggle("Materialseilbahn (Hindernis)", seilbahnErzeugen);
        detailsErzeugen = EditorGUILayout.Toggle(new GUIContent("Details und Training",
            "Almen, Wanderweg, Bergsee, Wasserfall, Stromleitung, Flugverbotszonen, Notlandeplätze, Auftragsauswahl"), detailsErzeugen);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Wetter", EditorStyles.boldLabel);
        wetterErzeugen = EditorGUILayout.Toggle("Nebelschicht", wetterErzeugen);
        if (wetterErzeugen)
        {
            nebelUntergrenze = EditorGUILayout.Slider("Nebel-Untergrenze (m ü. NN)", nebelUntergrenze, meereshoeheNull, meereshoeheNull + maxHoehe);
            nebelObergrenze = EditorGUILayout.Slider("Nebel-Obergrenze (m ü. NN)", nebelObergrenze, nebelUntergrenze + 20f, meereshoeheNull + maxHoehe);
            sichtweiteUnten = EditorGUILayout.Slider("Sichtweite unter dem Nebel (m)", sichtweiteUnten, 200f, 5000f);
            sichtweiteImNebel = EditorGUILayout.Slider("Sichtweite im Nebel (m)", sichtweiteImNebel, 10f, 300f);
        }
        drohnenPrefab = (GameObject)EditorGUILayout.ObjectField("Drohnen-Prefab", drohnenPrefab, typeof(GameObject), false);
        if (drohnenPrefab == null)
            EditorGUILayout.HelpBox("Ohne Prefab wird die Drohne aus der Szene 'dronen' kopiert.", MessageType.None);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Erzeugt " + SzenenPfad + " neu. Assets in " + GenOrdner + " werden überschrieben.", MessageType.Info);
        if (GUILayout.Button("Landschaft generieren", GUILayout.Height(32))) Generate();
        EditorGUILayout.EndScrollView();
    }

    // ---------------------------------------------------------------- Zustand

    System.Random rng;
    Vector2[] off;
    float zelle;
    float[,] hoehe;     // Terrain-Höhe in m [z, x]
    float[,] steil;     // Neigung in Grad
    float[,] sued;      // -1 = Nordhang, +1 = Südhang
    float[,] weg;       // 0..1 Forstweg / Straße
    Vector2 startPos, huettePos, talstationPos, bergstationPos;
    Vector2 huetteRichtung; // talwärts
    bool seilbahnAktiv;
    Terrain terrain;
    TerrainData td;
    Transform drohne;

    float NN(float y) => meereshoeheNull + y;

    public void Generate()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        try
        {
            rng = new System.Random(seed);
            Random.InitState(seed);
            off = new Vector2[16];
            for (int i = 0; i < off.Length; i++) off[i] = new Vector2(R(0f, 300f), R(0f, 300f));
            zelle = groesse / (HeightRes - 1);

            Fortschritt("Szene anlegen", 0.02f);
            Scene szene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(GenOrdner)) AssetDatabase.DeleteAsset(GenOrdner);
            foreach (var o in new[] { "", "/Texturen", "/Materialien", "/Meshes", "/Prefabs" }) Ordner(GenOrdner + o);

            Fortschritt("Gebirge formen", 0.05f);
            BerechneGebirge();
            Fortschritt("Lichtung und Berghütte suchen", 0.15f);
            WaehleStartUndZiel();
            BerechneNeigung();
            PlaneDetails();
            BerechneNeigung();
            Fortschritt("Wege anlegen", 0.18f);
            LegeWegeAn();
            PlaneWanderweg();

            Fortschritt("Terrain erzeugen", 0.22f);
            ErzeugeTerrain();
            Fortschritt("Boden texturieren", 0.3f);
            float[,] grasGewicht = MaleTexturen();

            var mats = ErzeugeMaterialien();
            Fortschritt("Bäume erzeugen", 0.45f);
            var baeume = ErzeugeBaumPrefabs(mats);
            Fortschritt("Wald pflanzen", 0.55f);
            PflanzeVegetation(baeume);
            if (grasErzeugen)
            {
                Fortschritt("Gras", 0.65f);
                PflanzeGras(grasGewicht);
            }

            Fortschritt("Felsen und Totholz", 0.72f);
            var hind = ErzeugeHindernisPrefabs(mats);
            PlatziereFelsenUndTotholz(hind);
            Fortschritt("Bach", 0.76f);
            ErzeugeBach(mats);

            Fortschritt("Lichtung und Berghütte bauen", 0.8f);
            BaueStartLichtung(mats);
            BaueBerghuette(mats);
            if (seilbahnAktiv)
            {
                Fortschritt("Materialseilbahn", 0.86f);
                BaueSeilbahn(mats);
            }
            if (detailsErzeugen)
            {
                Fortschritt("Almen, Wege, Wasser, Hindernisse", 0.89f);
                BaueDetails(mats);
            }

            Fortschritt("Drohne, Licht, Grenzen", 0.92f);
            SetzeDrohne();
            Fortschritt("Bergkulisse", 0.94f);
            ErzeugeKulisse();
            ErzeugeSchuerze(mats);
            ErzeugeGrenzen();
            RichteLichtUndKameraEin();
            if (wetterErzeugen) ErzeugeWetter();
            ErzeugeAuftrag();
            ErzeugeWaldRenderer();
            if (detailsErzeugen && wetterErzeugen) ErzeugeTraining(mats);
            FasseZusammen();

            Fortschritt("Speichern", 0.97f);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(szene, SzenenPfad);
            ZuBuildSettings(SzenenPfad);
            Debug.Log($"Wald-Szene erzeugt: {SzenenPfad} – {td.treeInstanceCount} Bäume/Sträucher. " +
                      $"Start {NN(HoeheWelt(startPos)):0} m ü. NN, Berghütte {NN(HoeheWelt(huettePos)):0} m ü. NN, " +
                      $"Luftlinie {Vector2.Distance(startPos, huettePos):0} m");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // ---------------------------------------------------------------- Gebirge

    /// <summary>Z-Koordinate der Talachse (Tal verläuft grob von West nach Ost).</summary>
    float TalZ(float x)
    {
        float t = x / groesse;
        return groesse * (0.33f + 0.045f * Mathf.Sin(t * Mathf.PI * 2.6f + off[0].x) +
                          0.05f * (Mathf.PerlinNoise(t * 3f + off[0].y, 0.5f) - 0.5f));
    }

    /// <summary>Höhe des Talbodens – steigt sanft nach Osten (Bach fließt nach Westen).</summary>
    float TalBoden(float x) => 30f + 70f * (x / groesse);

    void BerechneGebirge()
    {
        int n = HeightRes;
        hoehe = new float[n, n];
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
            hoehe[z, x] = GebirgsHoehe(x * zelle, z * zelle);
    }

    /// <summary>Geländehöhe an einem Weltpunkt – auch außerhalb der Karte gültig (für die Bergkulisse).</summary>
    float GebirgsHoehe(float wx, float wz)
    {
        float nx = wx / groesse, nz = wz / groesse;
        float d = wz - TalZ(wx);
        float ad = Mathf.Abs(d);

        // leichte Verzerrung der Koordinaten -> natürlichere Kämme
        float qx = nx + 0.1f * (Mathf.PerlinNoise(nx * 3f + off[1].x, nz * 3f + off[1].y) - 0.5f);
        float qz = nz + 0.1f * (Mathf.PerlinNoise(nx * 3f + off[2].x, nz * 3f + off[2].y) - 0.5f);

        // U-förmiges Trogtal: flacher Boden, dann immer steilere Flanken
        float flanke = Mathf.Pow(Mathf.Clamp01((ad - 130f) / 1650f), 1.3f) * 880f *
                       (0.65f + 0.55f * Fbm(qx * 2f + off[3].x, qz * 2f + off[3].y, 3));
        if (d < 0f) flanke *= 0.65f; // südliche Talseite etwas niedriger

        float kaemme = Ridged(qx * 5f + off[4].x, qz * 5f + off[4].y, 5) * 430f * SS(250f, 1400f, ad);
        float huegel = (Fbm(nx * 28f + off[5].x, nz * 28f + off[5].y, 3) - 0.5f) * 2f * (4f + 9f * SS(100f, 400f, ad));
        float bachbett = 2.4f * (1f - SS(3f, 12f, ad));

        float h = TalBoden(Mathf.Clamp(wx, -groesse, 2f * groesse)) + flanke + kaemme + huegel * SS(10f, 50f, ad) - bachbett;
        return Mathf.Clamp(h, 1f, maxHoehe - 5f);
    }

    // ---------------------------------------------------------------- Bergkulisse

    /// <summary>
    /// 8 Terrains rund um die Karte, die das Gebirge fortsetzen – damit man am Kartenrand
    /// nicht ins Leere schaut. Ohne Bäume (Performance); fliegen kann man dort wegen der Weltgrenzen nicht.
    /// </summary>
    void ErzeugeKulisse()
    {
        const int res = 257;
        var parent = new GameObject("Bergkulisse").transform;
        var fern = Layer("WaldFern", new Color(0.045f, 0.085f, 0.045f), new Color(0.085f, 0.14f, 0.07f), 0.4f, 40f);
        var layers = new List<TerrainLayer>(td.terrainLayers) { fern };
        int iWiese = 0, iAlm = 2, iFels = 3, iGeroell = 4, iSchnee = 5, iFern = layers.Count - 1;

        var gitter = new Terrain[3, 3];
        gitter[1, 1] = terrain;
        for (int gz = -1; gz <= 1; gz++)
        for (int gx = -1; gx <= 1; gx++)
        {
            if (gx == 0 && gz == 0) continue;
            float x0 = gx * groesse, z0 = gz * groesse, c = groesse / (res - 1);
            var kd = new TerrainData { heightmapResolution = res };
            kd.size = new Vector3(groesse, maxHoehe, groesse);
            var h = new float[res, res];
            var hm = new float[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                hm[z, x] = GebirgsHoehe(x0 + x * c, z0 + z * c);
                h[z, x] = hm[z, x] / maxHoehe;
            }
            kd.SetHeights(0, 0, h);
            kd.terrainLayers = layers.ToArray();
            kd.alphamapResolution = 256;
            var a = new float[256, 256, layers.Count];
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                int hx = Mathf.Min(res - 1, x * (res - 1) / 255), hz = Mathf.Min(res - 1, y * (res - 1) / 255);
                float nn = NN(hm[hz, hx]);
                float wx = x0 + x / 255f * groesse, wz = z0 + y / 255f * groesse;
                // Neigung wie auf der Hauptkarte (über ~12 m), damit an der Naht keine Farbkante entsteht
                float gxs = (GebirgsHoehe(wx + 6f, wz) - GebirgsHoehe(wx - 6f, wz)) / 12f;
                float gzs = (GebirgsHoehe(wx, wz + 6f) - GebirgsHoehe(wx, wz - 6f)) / 12f;
                float st = Mathf.Atan(Mathf.Sqrt(gxs * gxs + gzs * gzs)) * Mathf.Rad2Deg;
                float rausch = Mathf.PerlinNoise(wx * 0.004f + off[13].x, wz * 0.004f + off[13].y) - 0.5f;
                float tl = waldgrenze + rausch * 120f;
                float schnee = SS(schneegrenze - 60f, schneegrenze + 60f, nn + rausch * 160f) * (1f - SS(38f, 50f, st));
                float fels = SS(42f, 52f, st);
                float geroell = SS(tl + 420f, tl + 650f, nn);
                float alm = SS(tl - 120f, tl + 40f, nn);
                float tal = 1f - SS(90f, 180f, Mathf.Abs(wz - TalZ(wx)));
                float rest = 1f;
                a[y, x, iSchnee] = schnee; rest *= 1f - schnee;
                a[y, x, iFels] = rest * fels; rest *= 1f - fels;
                a[y, x, iGeroell] = rest * geroell; rest *= 1f - geroell;
                a[y, x, iAlm] = rest * alm; rest *= 1f - alm;
                a[y, x, iWiese] = rest * tal; rest *= 1f - tal;
                a[y, x, iFern] = rest;
            }
            AssetDatabase.CreateAsset(kd, $"{GenOrdner}/Kulisse_{gx + 1}{gz + 1}.asset");
            kd.SetAlphamaps(0, 0, a); // erst nach CreateAsset, sonst geht die Textur-Verteilung verloren

            var go = Terrain.CreateTerrainGameObject(kd);
            go.name = $"Kulisse {gx + 1}/{gz + 1}";
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x0, 0f, z0);
            DestroyImmediate(go.GetComponent<TerrainCollider>());
            var t = go.GetComponent<Terrain>();
            t.heightmapPixelError = 6f;
            t.basemapDistance = 20000f;
            t.drawTreesAndFoliage = false;
            t.drawInstanced = true;
            t.materialTemplate = terrain.materialTemplate;
            gitter[gx + 1, gz + 1] = t;
        }
        for (int gz = 0; gz < 3; gz++)
        for (int gx = 0; gx < 3; gx++)
            gitter[gx, gz].SetNeighbors(gx > 0 ? gitter[gx - 1, gz] : null, gz < 2 ? gitter[gx, gz + 1] : null,
                                        gx < 2 ? gitter[gx + 1, gz] : null, gz > 0 ? gitter[gx, gz - 1] : null);
    }

    /// <summary>Schürze unter der Kartenkante: verdeckt feine Ritzen zwischen den unterschiedlich fein aufgelösten Terrains.</summary>
    void ErzeugeSchuerze(Mats m)
    {
        var mat = new Material(m.fels) { name = "Schuerze" };
        Faerbe(mat, new Color(0.22f, 0.27f, 0.20f));
        mat.SetFloat("_Cull", 0f);
        AssetDatabase.CreateAsset(mat, GenOrdner + "/Materialien/Schuerze.mat");
        var mb = new MeshBau(1);
        for (int seite = 0; seite < 4; seite++)
        for (int i = 0; i < HeightRes; i += 2)
        {
            float a = i * zelle;
            Vector2 p = seite == 0 ? new Vector2(a, 0f) : seite == 1 ? new Vector2(a, groesse) : seite == 2 ? new Vector2(0f, a) : new Vector2(groesse, a);
            // Oberkante = höhere der beiden Geländekanten (die Kulisse hat nur jeden 4. Stützpunkt)
            Vector2 laengs = seite < 2 ? Vector2.right : Vector2.up;
            float grob = 4f * zelle, rest = a % grob;
            float nachbar = Mathf.Lerp(GebirgsHoehe(p.x - laengs.x * rest, p.y - laengs.y * rest),
                                       GebirgsHoehe(p.x + laengs.x * (grob - rest), p.y + laengs.y * (grob - rest)), rest / grob);
            float h = Mathf.Max(HoeheWelt(p), nachbar);
            mb.Quad(0, new Vector3(p.x, h, p.y), new Vector3(p.x, h - 45f, p.y), i > 0 ? Vector3.zero : (Vector3?)null);
        }
        var go = EinfachObjekt("Kantenschuerze", mb.Bauen("Kantenschuerze"), mat);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh, GenOrdner + "/Meshes/Kantenschuerze.asset");
    }

    void BerechneNeigung()
    {
        int n = HeightRes;
        steil = new float[n, n];
        sued = new float[n, n];
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            // über ~12 m gemittelt, damit kleine Bodenwellen nicht als Felswand zählen
            int x0 = Mathf.Max(0, x - 2), x1 = Mathf.Min(n - 1, x + 2);
            int z0 = Mathf.Max(0, z - 2), z1 = Mathf.Min(n - 1, z + 2);
            float gx = (hoehe[z, x1] - hoehe[z, x0]) / ((x1 - x0) * zelle);
            float gz = (hoehe[z1, x] - hoehe[z0, x]) / ((z1 - z0) * zelle);
            float g = Mathf.Sqrt(gx * gx + gz * gz);
            steil[z, x] = Mathf.Atan(g) * Mathf.Rad2Deg;
            // Hang fällt nach Süden ab, wenn die Höhe nach Norden zunimmt
            sued[z, x] = g > 0.02f ? Mathf.Clamp(gz / g, -1f, 1f) * Mathf.Clamp01(g / 0.3f) : 0f;
        }
    }

    void WaehleStartUndZiel()
    {
        BerechneNeigung();

        // Start: möglichst flache Stelle im Bergwald nördlich des Tals (Lichtung)
        float best = float.MaxValue;
        for (float x = groesse * 0.18f; x < groesse * 0.5f; x += 10f)
        for (float o = 170f; o <= 320f; o += 10f)
        {
            Vector2 p = new Vector2(x, TalZ(x) + o);
            float s = MittlereNeigung(p, 25f);
            if (s < best) { best = s; startPos = p; }
        }
        Einebnen(startPos, 24f, 45f);

        // Ziel: Berghütte knapp über der Waldgrenze, auf einer flachen Geländeschulter
        float hMin = waldgrenze + 60f - meereshoeheNull, hMax = waldgrenze + 220f - meereshoeheNull;
        best = float.MaxValue;
        bool gefunden = false;
        for (int lauf = 0; lauf < 3 && !gefunden; lauf++)
        {
            float lockern = lauf * 80f;
            for (int z = 8; z < HeightRes - 8; z += 3)
            for (int x = 8; x < HeightRes - 8; x += 3)
            {
                float h = hoehe[z, x];
                if (h < hMin - lockern || h > hMax + lockern) continue;
                Vector2 p = new Vector2(x * zelle, z * zelle);
                if (p.x < 120f || p.y < 120f || p.x > groesse - 120f || p.y > groesse - 120f) continue;
                float dist = Vector2.Distance(p, startPos);
                if (dist < 1100f || dist > 2500f) continue;
                float s = steil[z, x];
                if (s > 22f + lockern * 0.1f) continue;
                float score = MittlereNeigung(p, 20f) + Mathf.Abs(dist - 1700f) * 0.008f;
                if (score < best) { best = score; huettePos = p; gefunden = true; }
            }
        }
        if (!gefunden) huettePos = startPos + new Vector2(600f, 700f);

        // talwärts zeigende Richtung an der Hütte (vor dem Einebnen bestimmen)
        Vector2 g = Gradient(huettePos);
        huetteRichtung = g.sqrMagnitude > 1e-6f ? -g.normalized : (startPos - huettePos).normalized;
        Einebnen(huettePos, 26f, 50f);

        // Stationen der Materialseilbahn
        Vector2 zurHuette = (huettePos - startPos).normalized;
        Vector2 zumStart = -zurHuette;
        talstationPos = startPos + zurHuette * 20f;
        bergstationPos = huettePos + zumStart * 19f;
        seilbahnAktiv = seilbahnErzeugen;
    }

    float MittlereNeigung(Vector2 p, float r)
    {
        float sum = 0f; int cnt = 0;
        for (float dz = -r; dz <= r; dz += r / 2f)
        for (float dx = -r; dx <= r; dx += r / 2f)
        {
            Vector2 q = p + new Vector2(dx, dz);
            int x = Mathf.Clamp(Mathf.RoundToInt(q.x / zelle), 0, HeightRes - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt(q.y / zelle), 0, HeightRes - 1);
            sum += steil[z, x]; cnt++;
        }
        return sum / cnt;
    }

    Vector2 Gradient(Vector2 p)
    {
        float e = 8f;
        return new Vector2(HoeheWelt(p + Vector2.right * e) - HoeheWelt(p - Vector2.right * e),
                           HoeheWelt(p + Vector2.up * e) - HoeheWelt(p - Vector2.up * e)) / (2f * e);
    }

    void Einebnen(Vector2 mitte, float innen, float aussen)
    {
        float hc = HoeheWelt(mitte);
        int n = HeightRes;
        int rc = Mathf.CeilToInt(aussen / zelle) + 1;
        int cx = Mathf.RoundToInt(mitte.x / zelle), cz = Mathf.RoundToInt(mitte.y / zelle);
        for (int dz = -rc; dz <= rc; dz++)
        for (int dx = -rc; dx <= rc; dx++)
        {
            int x = cx + dx, z = cz + dz;
            if (x < 0 || z < 0 || x >= n || z >= n) continue;
            float d = Vector2.Distance(new Vector2(x * zelle, z * zelle), mitte);
            float w = 1f - SS(innen, aussen, d);
            hoehe[z, x] = Mathf.Lerp(hoehe[z, x], hc, w);
        }
    }

    // ---------------------------------------------------------------- Wege

    void LegeWegeAn()
    {
        weg = new float[HeightRes, HeightRes];
        // Talstraße entlang des Bachs
        var strasse = new List<Vector2>();
        for (float x = 0f; x <= groesse; x += 10f) strasse.Add(new Vector2(x, TalZ(x) - 45f));
        Rastere(strasse, 3f);

        // Forstweg in Serpentinen von der Talstraße hinauf zur Lichtung
        float xs = startPos.x;
        float z0 = TalZ(xs) - 45f;
        float hub = startPos.y - z0;
        var forstweg = new List<Vector2>
        {
            new(xs - 140f, z0),
            new(xs + 60f, z0 + hub * 0.3f),
            new(xs - 90f, z0 + hub * 0.6f),
            new(xs + 40f, z0 + hub * 0.85f),
            startPos
        };
        forstwegPunkte = Glaetten(forstweg);
        Rastere(forstwegPunkte, 2.2f);
    }

    void Rastere(List<Vector2> pts, float halb, float[,] feld = null)
    {
        feld ??= weg;
        int rc = Mathf.CeilToInt((halb + 2f) / zelle) + 1;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            float len = Vector2.Distance(pts[i], pts[i + 1]);
            for (float t = 0f; t <= len; t += 1f)
            {
                Vector2 p = Vector2.Lerp(pts[i], pts[i + 1], t / Mathf.Max(len, 0.01f));
                int cx = Mathf.RoundToInt(p.x / zelle), cz = Mathf.RoundToInt(p.y / zelle);
                for (int dz = -rc; dz <= rc; dz++)
                for (int dx = -rc; dx <= rc; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= HeightRes || z >= HeightRes) continue;
                    float d = Vector2.Distance(new Vector2(x * zelle, z * zelle), p);
                    feld[z, x] = Mathf.Max(feld[z, x], 1f - SS(halb, halb + 2f, d));
                }
            }
        }
    }

    static List<Vector2> Glaetten(List<Vector2> ctrl)
    {
        var res = new List<Vector2>();
        for (int i = 0; i < ctrl.Count - 1; i++)
        {
            Vector2 p0 = ctrl[Mathf.Max(i - 1, 0)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Mathf.Min(i + 2, ctrl.Count - 1)];
            for (int k = 0; k < 40; k++)
            {
                float t = k / 40f, t2 = t * t, t3 = t2 * t;
                res.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
            }
        }
        res.Add(ctrl[ctrl.Count - 1]);
        return res;
    }

    // ---------------------------------------------------------------- Terrain + Texturen

    void ErzeugeTerrain()
    {
        td = new TerrainData();
        td.heightmapResolution = HeightRes;
        td.size = new Vector3(groesse, maxHoehe, groesse);
        var h01 = new float[HeightRes, HeightRes];
        for (int z = 0; z < HeightRes; z++)
        for (int x = 0; x < HeightRes; x++)
            h01[z, x] = Mathf.Clamp01(hoehe[z, x] / maxHoehe);
        td.SetHeights(0, 0, h01);
        AssetDatabase.CreateAsset(td, GenOrdner + "/WaldTerrain.asset");

        GameObject go = Terrain.CreateTerrainGameObject(td);
        go.name = "Berg-Terrain";
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
        terrain = go.GetComponent<Terrain>();
        terrain.heightmapPixelError = 5f;
        terrain.basemapDistance = 20000f; // immer volle Texturen – die Basemap wirkt aus der Ferne grau
        terrain.treeDistance = 0f; // die Bäume zeichnet der WaldRenderer (viel schneller)
        terrain.detailObjectDistance = 120f;
        terrain.detailObjectDensity = 1f;
        terrain.drawInstanced = true;

        Shader ts = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        if (ts != null)
        {
            var tm = new Material(ts) { name = "BergTerrain" };
            AssetDatabase.CreateAsset(tm, GenOrdner + "/Materialien/BergTerrain.mat");
            terrain.materialTemplate = tm;
        }
    }

    struct Standort
    {
        public float nn, steil, sued, waldgrenzeLokal, dichte, talAbstand, weg;
    }

    /// <summary>Alle Vegetations-relevanten Größen an einem Weltpunkt.</summary>
    Standort Lage(Vector2 p)
    {
        int x = Mathf.Clamp(Mathf.RoundToInt(p.x / zelle), 0, HeightRes - 1);
        int z = Mathf.Clamp(Mathf.RoundToInt(p.y / zelle), 0, HeightRes - 1);
        var s = new Standort
        {
            nn = NN(hoehe[z, x]),
            steil = steil[z, x],
            sued = sued[z, x],
            talAbstand = Mathf.Abs(p.y - TalZ(p.x)),
            weg = weg[z, x]
        };
        float nx = p.x / groesse, nz = p.y / groesse;
        // Waldgrenze: an Südhängen höher, an Nordhängen tiefer, mit natürlicher Streuung
        s.waldgrenzeLokal = waldgrenze + 90f * s.sued + (Mathf.PerlinNoise(nx * 9f + off[6].x, nz * 9f + off[6].y) - 0.5f) * 90f;

        float flecken = SS(0.27f, 0.48f, Fbm(nx * 7f + off[7].x, nz * 7f + off[7].y, 3));      // natürliche Lichtungen
        float talwiese = 1f - SS(90f, 180f, s.talAbstand);                                       // gerodeter Talboden
        float hoehenFaktor = 1f - SS(s.waldgrenzeLokal - 200f, s.waldgrenzeLokal, s.nn);         // lichter werdend bis zur Waldgrenze
        float neigung = 1f - SS(38f, 48f, s.steil);                                              // Felswände
        float lawine = SS(0.72f, 0.82f, Mathf.PerlinNoise(p.x * 0.011f + off[8].x, 0.37f)) *    // Lawinenstriche
                       SS(24f, 32f, s.steil) * SS(1250f, 1450f, s.nn);
        s.dichte = flecken * (1f - talwiese * 0.93f) * hoehenFaktor * neigung * (1f - lawine) * (1f - s.weg);
        return s;
    }

    float[,] MaleTexturen()
    {
        var layers = new[]
        {
            Layer("Wiese", new Color(0.27f, 0.40f, 0.14f), new Color(0.40f, 0.52f, 0.20f), 0.15f, 9f),
            Layer("Waldboden", new Color(0.19f, 0.15f, 0.09f), new Color(0.30f, 0.25f, 0.14f), 0.3f, 7f),
            Layer("Almwiese", new Color(0.38f, 0.42f, 0.20f), new Color(0.55f, 0.53f, 0.30f), 0.25f, 9f),
            Layer("Fels", new Color(0.36f, 0.35f, 0.34f), new Color(0.58f, 0.57f, 0.54f), 0.05f, 18f),
            Layer("Geroell", new Color(0.50f, 0.49f, 0.46f), new Color(0.70f, 0.69f, 0.66f), 0.5f, 6f),
            Layer("Schnee", new Color(0.86f, 0.89f, 0.93f), new Color(0.98f, 0.98f, 1.00f), 0.05f, 12f),
            Layer("Schotter", new Color(0.42f, 0.37f, 0.30f), new Color(0.58f, 0.53f, 0.45f), 0.5f, 5f),
        };
        td.terrainLayers = layers;
        td.alphamapResolution = AlphaRes;
        td.baseMapResolution = 1024;

        int L = layers.Length;
        var maps = new float[AlphaRes, AlphaRes, L];
        var gras = new float[AlphaRes, AlphaRes];
        var w = new float[L];
        for (int ay = 0; ay < AlphaRes; ay++)
        for (int ax = 0; ax < AlphaRes; ax++)
        {
            Vector2 p = new Vector2(ax / (float)(AlphaRes - 1) * groesse, ay / (float)(AlphaRes - 1) * groesse);
            Standort s = Lage(p);
            float rausch = (Mathf.PerlinNoise(p.x * 0.02f + off[9].x, p.y * 0.02f + off[9].y) - 0.5f);

            float schnee = SS(schneegrenze - 60f, schneegrenze + 60f, s.nn + rausch * 160f) * (1f - SS(38f, 50f, s.steil));
            float fels = SS(42f, 52f, s.steil + rausch * 6f);
            float geroell = Mathf.Max(SS(s.waldgrenzeLokal + 420f, s.waldgrenzeLokal + 650f, s.nn + rausch * 200f),
                                      1f - SS(5f, 9f, s.talAbstand)); // Kiesbett am Bach
            geroell = Mathf.Max(geroell, 0.85f * Feld(ufer, p));
            float alm = SS(s.waldgrenzeLokal - 150f, s.waldgrenzeLokal + 40f, s.nn + rausch * 80f);
            float platz = Mathf.Max(1f - SS(7f, 12f, Vector2.Distance(p, startPos) + rausch * 6f),
                                    1f - SS(10f, 16f, Vector2.Distance(p, huettePos)));
            float schotter = Mathf.Max(s.weg, platz * 0.7f);
            float lichtung = 1f - SS(LichtungRadius(p) - 8f, LichtungRadius(p) + 2f, Vector2.Distance(p, startPos));

            float rest = 1f;
            w[5] = schnee; rest *= 1f - schnee;
            w[3] = rest * fels; rest *= 1f - fels;
            w[4] = rest * geroell; rest *= 1f - geroell;
            w[6] = rest * schotter; rest *= 1f - schotter;
            w[2] = rest * alm; rest *= 1f - alm;
            float wald = Mathf.Clamp01(s.dichte * 1.3f) * (1f - lichtung);
            w[1] = rest * wald;
            w[0] = rest * (1f - wald);
            float sum = 1e-5f;
            for (int i = 0; i < L; i++) sum += w[i];
            for (int i = 0; i < L; i++) maps[ay, ax, i] = w[i] / sum;
            gras[ay, ax] = s.steil < 32f ? (w[0] + w[2] * 0.8f + w[1] * 0.15f) / sum : 0f;
        }
        td.SetAlphamaps(0, 0, maps);
        return gras;
    }

    TerrainLayer Layer(string name, Color a, Color b, float flecken, float kachel)
    {
        const int sz = 512;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        var px = new Color[sz * sz];
        Vector2 o = new Vector2(R(0f, 200f), R(0f, 200f));
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float u = x / (float)sz, v = y / (float)sz;
            float grob = KachelRauschen(u, v, 4f, o) * 0.6f + KachelRauschen(u, v, 16f, o * 1.7f) * 0.3f +
                         KachelRauschen(u, v, 48f, o * 2.3f) * 0.1f;
            Color c = Color.Lerp(a, b, Mathf.Clamp01(grob * 1.4f - 0.2f));
            float fein = Rand();
            if (fein < flecken * 0.1f) c = Color.Lerp(c, a * 0.6f, 0.6f);
            else if (fein > 1f - flecken * 0.05f) c = Color.Lerp(c, b * 1.15f, 0.5f);
            c *= 0.93f + 0.14f * Rand();
            c.a = name == "Schnee" ? 0.35f : 0f; // Smoothness im Alpha-Kanal
            px[y * sz + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply();
        Texture2D asset = SpeicherePng(tex, GenOrdner + "/Texturen/" + name + ".png", false);
        var layer = new TerrainLayer { name = name, diffuseTexture = asset, tileSize = new Vector2(kachel, kachel) };
        AssetDatabase.CreateAsset(layer, GenOrdner + "/Texturen/" + name + ".terrainlayer");
        return layer;
    }

    Texture2D SpeicherePng(Texture2D tex, string assetPfad, bool transparent)
    {
        string voll = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", assetPfad);
        File.WriteAllBytes(voll, tex.EncodeToPNG());
        DestroyImmediate(tex);
        AssetDatabase.ImportAsset(assetPfad, ImportAssetOptions.ForceSynchronousImport);
        var imp = (TextureImporter)AssetImporter.GetAtPath(assetPfad);
        if (transparent)
        {
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
        }
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPfad);
    }

    // ---------------------------------------------------------------- Materialien

    class Mats
    {
        public Material rinde, nadelnA, nadelnB, laerche, laubA, laubB, busch, latsche, fels, totholz,
            stein, holz, holzDunkel, dach, fenster, laden, metall, seil, beton, pad, markierung, fracht,
            kisteRot, kisteBlau, palette, wasser, fahneRot, fahneWeiss;
    }

    Mats ErzeugeMaterialien()
    {
        var nadeln = Struktur("StrukturNadeln", 0);
        var laub = Struktur("StrukturLaub", 1);
        var bretter = Struktur("StrukturBretter", 2);
        var stein = Struktur("StrukturStein", 3);
        var m = new Mats
        {
            rinde = Mat("Rinde", new Color(0.29f, 0.21f, 0.14f)),
            totholz = Mat("Totholz", new Color(0.35f, 0.30f, 0.24f)),
            nadelnA = Mat("NadelnFichteA", new Color(0.11f, 0.23f, 0.11f)),
            nadelnB = Mat("NadelnFichteB", new Color(0.09f, 0.19f, 0.12f)),
            laerche = Mat("NadelnLaerche", new Color(0.36f, 0.50f, 0.20f)),
            laubA = Mat("LaubBuche", new Color(0.21f, 0.37f, 0.13f)),
            laubB = Mat("LaubAhorn", new Color(0.30f, 0.41f, 0.15f)),
            busch = Mat("Busch", new Color(0.17f, 0.31f, 0.11f)),
            latsche = Mat("Latsche", new Color(0.08f, 0.18f, 0.08f)),
            fels = Mat("Fels", new Color(0.47f, 0.46f, 0.44f)),
            stein = Mat("Bruchstein", new Color(0.52f, 0.50f, 0.47f)),
            holz = Mat("Laerchenholz", new Color(0.45f, 0.29f, 0.16f)),
            holzDunkel = Mat("HolzDunkel", new Color(0.26f, 0.16f, 0.09f)),
            dach = Mat("Dach", new Color(0.24f, 0.22f, 0.22f)),
            fenster = Mat("Fenster", new Color(0.12f, 0.15f, 0.2f), null, 0.85f),
            laden = Mat("Fensterladen", new Color(0.12f, 0.32f, 0.16f)),
            metall = Mat("Stahl", new Color(0.55f, 0.57f, 0.6f), null, 0.5f),
            seil = Mat("Stahlseil", new Color(0.15f, 0.15f, 0.16f), null, 0.6f),
            beton = Mat("Beton", new Color(0.62f, 0.61f, 0.58f)),
            pad = Mat("Landeplatz", new Color(0.22f, 0.23f, 0.24f)),
            markierung = Mat("Markierung", new Color(0.95f, 0.95f, 0.95f)),
            fracht = Mat("Karton", new Color(0.62f, 0.47f, 0.28f)),
            kisteRot = Mat("KisteRot", new Color(0.60f, 0.10f, 0.08f)),
            kisteBlau = Mat("KisteBlau", new Color(0.10f, 0.22f, 0.55f)),
            palette = Mat("Palette", new Color(0.62f, 0.50f, 0.34f)),
            fahneRot = Mat("FahneRot", new Color(0.78f, 0.06f, 0.1f)),
            fahneWeiss = Mat("FahneWeiss", new Color(0.95f, 0.95f, 0.95f)),
            wasser = WasserMat(),
        };
        MitTextur(m.laerche, nadeln, 0.35f);
        foreach (var x in new[] { m.nadelnA, m.nadelnB, m.latsche }) { MitTextur(x, nadeln, 0.35f); Faerbe(x, x.color * 1.45f); } // Textur dunkelt ab
        foreach (var x in new[] { m.laubA, m.laubB, m.busch }) { MitTextur(x, laub, 0.4f); Faerbe(x, x.color * 1.25f); }
        foreach (var x in new[] { m.holz, m.holzDunkel, m.dach, m.palette }) MitTextur(x, bretter, 1f);
        foreach (var x in new[] { m.rinde, m.totholz }) MitTextur(x, nadeln, 0.6f);
        foreach (var x in new[] { m.fels, m.stein, m.beton }) MitTextur(x, stein, 1f);
        return m;
    }

    Material Mat(string name, Color farbe, Color? leuchten = null, float glanz = 0.08f)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(s) { name = name, enableInstancing = true, color = farbe };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", farbe);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", glanz);
        if (leuchten.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", leuchten.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, GenOrdner + "/Materialien/" + name + ".mat");
        return m;
    }

    Material WasserMat()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(s) { name = "Bachwasser" };
        Color c = new Color(0.16f, 0.30f, 0.34f, 0.72f);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.92f);
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_BlendModePreserveSpecular")) m.SetFloat("_BlendModePreserveSpecular", 0f); // sonst leuchtet Wasser durch den Nebel
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(m, GenOrdner + "/Materialien/Bachwasser.mat");
        return m;
    }

    // ---------------------------------------------------------------- Bäume (mit LOD)

    // Reihenfolge der Prototypen
    const int FichteA = 0, FichteB = 1, FichteC = 2, Laerche = 3, Buche = 4, Ahorn = 5, BuschA = 6, BuschB = 7, LatscheA = 8, LatscheB = 9;

    GameObject[] ErzeugeBaumPrefabs(Mats m)
    {
        return new[]
        {
            Nadelbaum("FichteA", m.rinde, m.nadelnA, 18f, 6, 2.9f, 1f),
            Nadelbaum("FichteB", m.rinde, m.nadelnB, 24f, 7, 3.2f, 1f),
            Nadelbaum("FichteC", m.rinde, m.nadelnA, 14f, 5, 2.5f, 1f),
            Nadelbaum("Laerche", m.rinde, m.laerche, 20f, 7, 2.6f, 0.75f),
            Laubbaum("Buche", m.rinde, m.laubA, 17f),
            Laubbaum("Ahorn", m.rinde, m.laubB, 14f),
            Busch("BuschA", m.busch, 1.2f, new Vector3(1f, 0.75f, 1f)),
            Busch("BuschB", m.laubA, 1.6f, new Vector3(1f, 0.75f, 1f)),
            Busch("LatscheA", m.latsche, 1.2f, new Vector3(1.25f, 0.65f, 1.2f)),
            Busch("LatscheB", m.latsche, 1.4f, new Vector3(1.35f, 0.6f, 1.15f)),
        };
    }

    GameObject Nadelbaum(string name, Material rinde, Material nadeln, float h, int ebenen, float radius, float fuelle)
    {
        var lod0 = new MeshBau(2);
        lod0.Zylinder(0, Vector3.zero, Vector3.up * h * 0.7f, 0.35f, 0.12f, 8, false);
        for (int i = 0; i < ebenen; i++)
        {
            float t = i / (float)ebenen;
            float y0 = h * (0.2f + t * 0.62f);
            float r = radius * (1f - t * 0.82f) * R(0.9f, 1.1f) * fuelle;
            lod0.Kegel(1, new Vector3(0f, y0, 0f), h * 0.26f, r, 9, R(0f, 360f));
        }
        var lod1 = new MeshBau(2);
        lod1.Zylinder(0, Vector3.zero, Vector3.up * h * 0.3f, 0.35f, 0.2f, 4, false);
        lod1.Kegel(1, new Vector3(0f, h * 0.2f, 0f), h * 0.8f, radius * fuelle, 6, 0f);
        return LodPrefab(name, lod0, lod1, new[] { rinde, nadeln }, h, 1.3f);
    }

    GameObject Laubbaum(string name, Material rinde, Material laub, float h)
    {
        var lod0 = new MeshBau(2);
        Vector3 oben = new Vector3(R(-0.3f, 0.3f), h * 0.55f, R(-0.3f, 0.3f));
        lod0.Zylinder(0, Vector3.zero, oben, 0.42f, 0.22f, 8, false);
        for (int i = 0; i < 3; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 120f + R(-20f, 20f), 0f) * new Vector3(1f, 1.2f, 0f).normalized;
            lod0.Zylinder(0, oben * 0.8f, oben * 0.8f + dir * h * 0.25f, 0.17f, 0.06f, 6, false);
        }
        for (int i = 0; i < 6; i++)
        {
            Vector3 p = oben + Quaternion.Euler(0f, i * 60f + R(-25f, 25f), 0f) * new Vector3(R(1.4f, 2.3f), R(0f, h * 0.25f), 0f);
            lod0.Klumpen(1, p, R(2.3f, 3.1f), new Vector3(1f, 0.85f, 1f), 0.18f, 7, 9);
        }
        lod0.Klumpen(1, oben + Vector3.up * h * 0.3f, 2.9f, new Vector3(1f, 0.8f, 1f), 0.18f, 7, 9);
        var lod1 = new MeshBau(2);
        lod1.Zylinder(0, Vector3.zero, oben, 0.42f, 0.25f, 4, false);
        lod1.Klumpen(1, oben + Vector3.up * h * 0.15f, 4.2f, new Vector3(1f, 0.85f, 1f), 0.1f, 4, 6);
        return LodPrefab(name, lod0, lod1, new[] { rinde, laub }, h * 1.05f, 2f);
    }

    GameObject Busch(string name, Material laub, float groesse, Vector3 streckung)
    {
        var lod0 = new MeshBau(1);
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = new Vector3(R(-0.7f, 0.7f) * streckung.x, groesse * streckung.y * R(0.05f, 0.4f), R(-0.7f, 0.7f) * streckung.z);
            lod0.Klumpen(0, p, groesse * R(0.6f, 0.85f), streckung, 0.2f, 6, 8);
        }
        var lod1 = new MeshBau(1);
        // reicht in den Boden, damit es am Hang nicht schwebt
        lod1.Klumpen(0, new Vector3(0f, groesse * 0.1f, 0f), groesse * 1.1f, new Vector3(streckung.x, streckung.y * 1.5f, streckung.z), 0.12f, 4, 6);
        float hoch = Mathf.Max(groesse * streckung.y * 1.6f, groesse * 1.1f * 2f);
        return LodPrefab(name, lod0, lod1, new[] { laub }, hoch, groesse * 1.0f);
    }

    GameObject LodPrefab(string name, MeshBau lod0, MeshBau lod1, Material[] mats, float hoehe, float colliderRadius)
    {
        var root = new GameObject(name);
        var r0 = LodKind(root, name + "_LOD0", lod0.Bauen(name + "_LOD0"), mats);
        var r1 = LodKind(root, name + "_LOD1", lod1.Bauen(name + "_LOD1"), mats);
        var lg = root.AddComponent<LODGroup>();
        lg.SetLODs(new[] { new LOD(0.1f, new Renderer[] { r0 }), new LOD(0.0008f, new Renderer[] { r1 }) });
        lg.RecalculateBounds();
        var col = root.AddComponent<CapsuleCollider>();
        col.radius = colliderRadius;
        col.height = Mathf.Max(hoehe, colliderRadius * 2f);
        col.center = new Vector3(0f, col.height * 0.5f, 0f);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, GenOrdner + "/Prefabs/" + name + ".prefab");
        DestroyImmediate(root);
        return prefab;
    }

    Renderer LodKind(GameObject root, string name, Mesh mesh, Material[] mats)
    {
        AssetDatabase.CreateAsset(mesh, GenOrdner + "/Meshes/" + name + ".asset");
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
        return mr;
    }

    // ---------------------------------------------------------------- Bepflanzung

    void PflanzeVegetation(GameObject[] generiert)
    {
        bool eigene = eigeneBaumPrefabs != null && eigeneBaumPrefabs.Length > 0 &&
                      System.Array.TrueForAll(eigeneBaumPrefabs, p => p != null);
        var protos = new List<TreePrototype>();
        foreach (var p in generiert) protos.Add(new TreePrototype { prefab = p, bendFactor = 0.2f });
        int eigeneStart = protos.Count;
        if (eigene) foreach (var p in eigeneBaumPrefabs) protos.Add(new TreePrototype { prefab = p, bendFactor = 0.2f });
        td.treePrototypes = protos.ToArray();

        var inst = new List<TreeInstance>();
        for (float z = baumAbstand * 0.5f; z < groesse; z += baumAbstand)
        for (float x = baumAbstand * 0.5f; x < groesse; x += baumAbstand)
        {
            Vector2 p = new Vector2(x, z) + new Vector2(R(-0.45f, 0.45f), R(-0.45f, 0.45f)) * baumAbstand;
            if (!Frei(p)) continue;
            Standort s = Lage(p);
            if (s.steil > 50f) continue;

            // Hochwald
            if (Rand() < s.dichte * baumDichte)
            {
                int typ;
                if (eigene) typ = eigeneStart + rng.Next(0, eigeneBaumPrefabs.Length);
                else typ = Baumart(s.nn, s.waldgrenzeLokal);
                // Bäume werden zur Waldgrenze hin kleiner
                float wuchs = 1f - 0.45f * SS(s.waldgrenzeLokal - 250f, s.waldgrenzeLokal, s.nn);
                inst.Add(Instanz(typ, p, R(0.75f, 1.25f) * wuchs));
            }
            // Kampfzone: einzelne Krüppelbäume knapp über der Waldgrenze
            else if (s.nn > s.waldgrenzeLokal && s.nn < s.waldgrenzeLokal + 170f && s.steil < 38f && Rand() < 0.05f)
            {
                inst.Add(Instanz(Rand() < 0.5f ? Laerche : FichteC, p, R(0.3f, 0.6f)));
            }

            // Unterholz im Wald, Latschen (Bergkiefern) im Bereich der Waldgrenze
            Vector2 b = p + new Vector2(R(-2.5f, 2.5f), R(-2.5f, 2.5f));
            if (!Frei(b)) continue;
            Standort sb = Lage(b);
            float latschenZone = SS(sb.waldgrenzeLokal - 150f, sb.waldgrenzeLokal - 30f, sb.nn) *
                                 (1f - SS(sb.waldgrenzeLokal + 280f, sb.waldgrenzeLokal + 380f, sb.nn));
            float latschenFlecken = SS(0.4f, 0.6f, Mathf.PerlinNoise(b.x * 0.02f + off[10].x, b.y * 0.02f + off[10].y));
            if (sb.steil < 40f && Rand() < 0.8f * latschenZone * latschenFlecken)
                inst.Add(Instanz(Rand() < 0.5f ? LatscheA : LatscheB, b, R(0.65f, 1.2f)));
            else if (sb.nn < 1500f && sb.steil < 35f && Rand() < 0.22f * sb.dichte + 0.03f * (1f - SS(60f, 160f, sb.talAbstand)))
                inst.Add(Instanz(Rand() < 0.6f ? BuschA : BuschB, b, R(0.7f, 1.4f)));
        }
        td.SetTreeInstances(inst.ToArray(), true);
    }

    /// <summary>Baumartenwahl nach Höhenstufe (montan: Buchen-Fichten-Mischwald, subalpin: Fichte/Lärche).</summary>
    int Baumart(float nn, float wg)
    {
        float laub = nn < 1250f ? 0.45f : Mathf.Lerp(0.45f, 0f, Mathf.InverseLerp(1250f, 1550f, nn));
        float laerche = Mathf.Lerp(0.05f, 0.45f, Mathf.InverseLerp(wg - 500f, wg, nn));
        float r = Rand();
        if (r < laub) return Rand() < 0.65f ? Buche : Ahorn;
        if (r < laub + laerche * (1f - laub)) return Laerche;
        float f = Rand();
        return f < 0.4f ? FichteA : f < 0.75f ? FichteB : FichteC;
    }

    TreeInstance Instanz(int proto, Vector2 p, float hs)
    {
        float nx = p.x / groesse, nz = p.y / groesse;
        return new TreeInstance
        {
            prototypeIndex = proto,
            position = new Vector3(nx, td.GetInterpolatedHeight(nx, nz) / maxHoehe, nz),
            heightScale = hs,
            widthScale = hs * R(0.85f, 1.15f),
            rotation = R(0f, Mathf.PI * 2f),
            color = Color.white,
            lightmapColor = Color.white
        };
    }

    /// <summary>Darf hier etwas wachsen / stehen? (Rand, Bach, Wege, Lichtung, Hütte, Seilbahnschneise)</summary>
    bool Frei(Vector2 p, float extra = 0f)
    {
        if (p.x < 5f || p.y < 5f || p.x > groesse - 5f || p.y > groesse - 5f) return false;
        if (Mathf.Abs(p.y - TalZ(p.x)) < 9f + extra) return false;
        int x = Mathf.RoundToInt(p.x / zelle), z = Mathf.RoundToInt(p.y / zelle);
        if (weg[z, x] > 0.05f || sperr[z, x] > 0.05f) return false;
        if (Vector2.Distance(p, startPos) < LichtungRadius(p) + extra) return false;
        if (Vector2.Distance(p, huettePos) < 40f + extra) return false;
        if (seilbahnAktiv && AbstandZuStrecke(p, talstationPos, bergstationPos) < 9f + extra) return false;
        return true;
    }

    /// <summary>Unregelmäßiger Rand der Start-Lichtung.</summary>
    float LichtungRadius(Vector2 p)
    {
        Vector2 d = p - startPos;
        return 42f + 16f * Mathf.PerlinNoise(Mathf.Atan2(d.y, d.x) * 1.3f + off[11].x, off[11].y);
    }

    static float AbstandZuStrecke(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    void PflanzeGras(float[,] gewicht)
    {
        const int sz = 128;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        var px = new Color[sz * sz];
        for (int i = 0; i < 28; i++)
        {
            float x0 = R(10f, sz - 10f), hoch = R(sz * 0.45f, sz * 0.98f), breite = R(2f, 4.5f), biegung = R(-18f, 18f);
            Color unten = new Color(0.16f, 0.28f, 0.08f), oben = new Color(0.45f, 0.58f, 0.22f) * R(0.85f, 1.1f);
            for (int y = 0; y < hoch; y++)
            {
                float t = y / hoch;
                float cx = x0 + biegung * t * t;
                float w = breite * (1f - t);
                for (int x = Mathf.FloorToInt(cx - w); x <= Mathf.CeilToInt(cx + w); x++)
                {
                    if (x < 0 || x >= sz) continue;
                    Color c = Color.Lerp(unten, oben, t);
                    c.a = 1f;
                    px[y * sz + x] = c;
                }
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        Texture2D grasTex = SpeicherePng(tex, GenOrdner + "/Texturen/Grashalme.png", true);

        td.SetDetailResolution(AlphaRes * 2, 32);
        td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        td.detailPrototypes = new[]
        {
            new DetailPrototype
            {
                prototypeTexture = grasTex,
                usePrototypeMesh = false,
                renderMode = DetailRenderMode.Grass,
                minWidth = 0.5f, maxWidth = 1.0f,
                minHeight = 0.3f, maxHeight = 0.8f,
                healthyColor = new Color(0.62f, 0.75f, 0.42f),
                dryColor = new Color(0.72f, 0.68f, 0.40f),
                noiseSpread = 0.3f
            }
        };
        int dr = AlphaRes * 2;
        var layer = new int[dr, dr];
        for (int y = 0; y < dr; y++)
        for (int x = 0; x < dr; x++)
        {
            float g = gewicht[y / 2, x / 2];
            if (g > 0.3f) layer[y, x] = Mathf.RoundToInt(g * 4f * Rand());
        }
        td.SetDetailLayer(0, 0, 0, layer);
    }

    // ---------------------------------------------------------------- Felsen, Totholz, Bach

    class Hindernisse
    {
        public GameObject stamm;
        public GameObject[] felsen;
    }

    Hindernisse ErzeugeHindernisPrefabs(Mats mats)
    {
        var h = new Hindernisse { felsen = new GameObject[4] };
        var mb = new MeshBau(1);
        mb.Zylinder(0, new Vector3(-7f, 0f, 0f), new Vector3(7f, 0f, 0f), 0.5f, 0.38f, 10, true);
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = new Vector3(R(-5.5f, 5.5f), 0f, 0f);
            Vector3 d = Quaternion.Euler(R(0f, 360f), 0f, 0f) * Vector3.up;
            mb.Zylinder(0, a, a + d * R(0.8f, 1.8f) + Vector3.right * R(-0.5f, 0.5f), 0.15f, 0.06f, 6, true);
        }
        var stamm = EinfachObjekt("Totholz", mb.Bauen("Totholz"), mats.totholz);
        var col = stamm.AddComponent<CapsuleCollider>();
        col.direction = 0; col.height = 14f; col.radius = 0.5f;
        h.stamm = AlsPrefab(stamm);

        for (int i = 0; i < h.felsen.Length; i++)
        {
            var fb = new MeshBau(1);
            fb.Klumpen(0, Vector3.zero, 1f, new Vector3(R(1f, 1.5f), R(0.55f, 0.9f), R(0.8f, 1.2f)), 0.32f, 7, 10);
            string n = "Fels" + (char)('A' + i);
            var go = EinfachObjekt(n, fb.Bauen(n), mats.fels);
            go.AddComponent<MeshCollider>().convex = true;
            h.felsen[i] = AlsPrefab(go);
        }
        return h;
    }

    void PlatziereFelsenUndTotholz(Hindernisse h)
    {
        var felsen = new GameObject("Felsen").transform;
        var totholz = new GameObject("Totholz").transform;
        int anzahl = 0;
        for (int versuch = 0; versuch < 20000 && anzahl < 900; versuch++)
        {
            Vector2 p = new Vector2(R(0f, groesse), R(0f, groesse));
            if (!Frei(p, 3f)) continue;
            Standort s = Lage(p);
            // Felsblöcke vor allem im Geröll / auf Almen und unter Felswänden, wenig im Wald
            float chance = s.nn > s.waldgrenzeLokal + 150f ? 0.5f : s.nn > s.waldgrenzeLokal - 100f ? 0.25f : 0.04f;
            if (s.steil > 30f) chance += 0.2f;
            if (Rand() > chance) continue;
            float sc = R(0.8f, 4f) * (s.nn > s.waldgrenzeLokal ? 1.3f : 1f);
            float y = td.GetInterpolatedHeight(p.x / groesse, p.y / groesse);
            Setze(h.felsen[rng.Next(0, h.felsen.Length)], new Vector3(p.x, y - sc * 0.25f, p.y),
                  Quaternion.Euler(R(0f, 25f), R(0f, 360f), R(0f, 25f)), Vector3.one * sc, felsen);
            anzahl++;
        }
        int staemme = 0;
        for (int versuch = 0; versuch < 20000 && staemme < 220; versuch++)
        {
            Vector2 p = new Vector2(R(0f, groesse), R(0f, groesse));
            if (!Frei(p, 8f)) continue;
            Standort s = Lage(p);
            if (s.dichte < 0.5f || s.steil > 30f) continue;
            float y = td.GetInterpolatedHeight(p.x / groesse, p.y / groesse);
            Setze(h.stamm, new Vector3(p.x, y + 0.3f, p.y), Quaternion.Euler(0f, R(0f, 360f), R(-8f, 8f)), Vector3.one * R(0.7f, 1.2f), totholz);
            staemme++;
        }
    }

    void ErzeugeBach(Mats mats)
    {
        var mb = new MeshBau(1);
        var links = new List<int>();
        Vector3? vorher = null;
        for (float x = 0f; x <= groesse; x += 4f)
        {
            float z = TalZ(x);
            Vector2 t = new Vector2(4f, TalZ(x + 2f) - TalZ(x - 2f)).normalized;
            Vector2 n = new Vector2(-t.y, t.x);
            float breite = 4.5f + 1.5f * Mathf.PerlinNoise(x * 0.01f + off[12].x, 0.3f);
            float y = TalBoden(x) - 1.1f;
            Vector3 l = new Vector3(x + n.x * breite, y, z + n.y * breite);
            Vector3 r = new Vector3(x - n.x * breite, y, z - n.y * breite);
            mb.Quad(0, l, r, vorher, x / 12f);
            vorher = Vector3.zero;
        }
        var go = EinfachObjekt("Bach", mb.Bauen("Bach"), mats.wasser);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        go.AddComponent<FliessendesWasser>().tempo = -0.12f;
        AssetDatabase.CreateAsset(go.GetComponent<MeshFilter>().sharedMesh, GenOrdner + "/Meshes/Bach.asset");
    }

    // ---------------------------------------------------------------- Lichtung (Start)

    void BaueStartLichtung(Mats m)
    {
        Vector3 basis = Welt(startPos);
        Vector2 zurHuette = (huettePos - startPos).normalized;
        var root = new GameObject("Start-Lichtung").transform;
        root.position = basis;
        root.rotation = Quaternion.LookRotation(new Vector3(zurHuette.x, 0f, zurHuette.y));

        // Landeplatz
        var pad = Box("Landeplatz", root, new Vector3(0f, 0.15f, 0f), new Vector3(6f, 0.3f, 6f), m.pad);
        Markierung(pad.transform.parent, new Vector3(0f, 0.31f, 0f), m.markierung, "H");

        // Palette mit Lebensmitteln (Fracht)
        var fracht = new GameObject("Fracht-Lebensmittel").transform;
        fracht.SetParent(root, false);
        fracht.localPosition = new Vector3(5.5f, 0f, -1f);
        Box("Palette", fracht, new Vector3(0f, 0.07f, 0f), new Vector3(1.2f, 0.14f, 0.8f), m.palette);
        Box("Getraenkekiste", fracht, new Vector3(-0.3f, 0.3f, -0.2f), new Vector3(0.4f, 0.3f, 0.3f), m.kisteRot);
        Box("Getraenkekiste", fracht, new Vector3(-0.3f, 0.3f, 0.15f), new Vector3(0.4f, 0.3f, 0.3f), m.kisteBlau);
        Box("Karton", fracht, new Vector3(0.3f, 0.35f, 0f), new Vector3(0.5f, 0.4f, 0.6f), m.fracht);
        Box("Karton", fracht, new Vector3(0.25f, 0.72f, 0.05f), new Vector3(0.4f, 0.34f, 0.45f), m.fracht);
        Box("Transportbox", root, new Vector3(4f, 0.25f, 1.2f), new Vector3(0.6f, 0.5f, 0.4f), m.kisteRot).name = "Fracht";

        // Lagerhütte der Forstverwaltung
        var lager = new GameObject("Lagerhuette").transform;
        lager.SetParent(root, false);
        lager.localPosition = new Vector3(-13f, 0f, -4f);
        lager.localRotation = Quaternion.Euler(0f, 90f, 0f);
        Box("Wand", lager, new Vector3(0f, 1.4f, 0f), new Vector3(6f, 2.8f, 4f), m.holz);
        Box("Tor", lager, new Vector3(0f, 1.1f, 2.01f), new Vector3(2.4f, 2.2f, 0.05f), m.holzDunkel);
        Satteldach(lager, new Vector3(0f, 2.8f, 0f), 6f, 4f, 22f, m.dach, m.holz);

        // Brennholzstapel
        for (int i = 0; i < 4; i++)
            Zylinder("Holzstoss", root, new Vector3(-9f + i * 0.5f, 0.25f + (i % 2) * 0.45f, 5f), new Vector3(0.45f, 1.5f, 0.45f),
                     Quaternion.Euler(0f, 0f, 90f), m.totholz);
    }

    // ---------------------------------------------------------------- Berghütte (Ziel)

    void BaueBerghuette(Mats m)
    {
        Vector3 basis = Welt(huettePos);
        var root = new GameObject("Berghuette").transform;
        root.position = basis;
        root.rotation = Quaternion.LookRotation(new Vector3(huetteRichtung.x, 0f, huetteRichtung.y)); // Terrasse talwärts

        const float L = 13f, B = 9f;
        Box("Sockel-Bruchstein", root, new Vector3(0f, 0.8f, 0f), new Vector3(L, 3.2f, B), m.stein);     // ragt in den Hang
        Box("Holzaufbau", root, new Vector3(0f, 4.2f, 0f), new Vector3(L, 3.6f, B), m.holz);
        Satteldach(root, new Vector3(0f, 6f, 0f), L, B, 24f, m.dach, m.holz);
        Box("Kamin", root, new Vector3(3.5f, 8.6f, -1.5f), new Vector3(0.8f, 2.2f, 0.8f), m.stein);

        // Fenster mit grünen Läden auf der Talseite und den Giebelseiten
        for (int i = -2; i <= 2; i++)
        {
            if (i == 0) continue;
            Fenster(root, new Vector3(i * 2.6f, 4.3f, B / 2f + 0.03f), Quaternion.identity, m);
            Fenster(root, new Vector3(i * 2.6f, 1.6f, B / 2f + 0.03f), Quaternion.identity, m);
        }
        Fenster(root, new Vector3(L / 2f + 0.03f, 4.3f, 1.5f), Quaternion.Euler(0f, 90f, 0f), m);
        Fenster(root, new Vector3(-L / 2f - 0.03f, 4.3f, -1.5f), Quaternion.Euler(0f, -90f, 0f), m);
        Box("Eingangstuer", root, new Vector3(0f, 1.2f, B / 2f + 0.04f), new Vector3(1.2f, 2.2f, 0.08f), m.holzDunkel);

        // Terrasse mit Tischen und Bänken
        Box("Terrasse", root, new Vector3(0f, 0.2f, B / 2f + 2.5f), new Vector3(L, 0.4f, 5f), m.holz);
        for (int i = -1; i <= 1; i++)
        {
            Vector3 t = new Vector3(i * 4f, 0.4f, B / 2f + 2.6f);
            Box("Tisch", root, t + new Vector3(0f, 0.75f, 0f), new Vector3(1.8f, 0.08f, 0.8f), m.holzDunkel);
            Box("Tischbein", root, t + new Vector3(0f, 0.37f, 0f), new Vector3(0.15f, 0.74f, 0.5f), m.holzDunkel);
            Box("Bank", root, t + new Vector3(0f, 0.45f, -0.8f), new Vector3(1.8f, 0.08f, 0.35f), m.holzDunkel);
            Box("Bank", root, t + new Vector3(0f, 0.45f, 0.8f), new Vector3(1.8f, 0.08f, 0.35f), m.holzDunkel);
        }

        // Fahnenmast (rot-weiß-rot)
        Vector3 mast = new Vector3(L / 2f + 2f, 0f, B / 2f + 4f);
        Zylinder("Fahnenmast", root, mast + new Vector3(0f, 4f, 0f), new Vector3(0.12f, 4f, 0.12f), Quaternion.identity, m.metall);
        Box("Fahne", root, mast + new Vector3(0.8f, 7.5f, 0f), new Vector3(1.5f, 0.3f, 0.02f), m.fahneRot).GetComponent<Collider>().enabled = false;
        Box("Fahne", root, mast + new Vector3(0.8f, 7.2f, 0f), new Vector3(1.5f, 0.3f, 0.02f), m.fahneWeiss).GetComponent<Collider>().enabled = false;
        Box("Fahne", root, mast + new Vector3(0.8f, 6.9f, 0f), new Vector3(1.5f, 0.3f, 0.02f), m.fahneRot).GetComponent<Collider>().enabled = false;

        // Drohnen-Landeplatz neben der Hütte (auf der der Seilbahn abgewandten Seite)
        Vector3 zurTal = Quaternion.Inverse(root.rotation) * new Vector3(talstationPos.x - huettePos.x, 0f, talstationPos.y - huettePos.y).normalized;
        float seite = zurTal.x > 0f ? -1f : 1f;
        var lande = new GameObject("Landeplatz-Huette").transform;
        lande.SetParent(root, false);
        lande.localPosition = new Vector3(seite * 15f, 0f, 3f);
        var pad = Box("Landeplatz", lande, new Vector3(0f, 0.15f, 0f), new Vector3(6f, 0.3f, 6f), m.pad);
        Markierung(lande, new Vector3(0f, 0.31f, 0f), m.markierung, "H");
        var trigger = new GameObject("Ziel-Trigger");
        trigger.transform.SetParent(lande, false);
        trigger.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        var tc = trigger.AddComponent<BoxCollider>();
        tc.isTrigger = true;
        tc.size = new Vector3(6f, 4.5f, 6f);
        trigger.AddComponent<WaldZiel>().markierung = pad.GetComponent<Renderer>();
        // Windsack als Orientierungshilfe
        Zylinder("Windsack-Mast", lande, new Vector3(3.6f, 2.5f, 3.6f), new Vector3(0.08f, 2.5f, 0.08f), Quaternion.identity, m.metall);
        var sack = Zylinder("Windsack", lande, new Vector3(3.6f, 4.7f, 4.3f), new Vector3(0.35f, 0.6f, 0.35f), Quaternion.Euler(80f, 0f, 0f), m.fahneRot);
        sack.GetComponent<Collider>().enabled = false;
    }

    void Fenster(Transform root, Vector3 pos, Quaternion rot, Mats m)
    {
        var f = new GameObject("Fenster").transform;
        f.SetParent(root, false);
        f.localPosition = pos;
        f.localRotation = rot;
        Box("Glas", f, Vector3.zero, new Vector3(1.0f, 1.2f, 0.05f), m.fenster).GetComponent<Collider>().enabled = false;
        Box("Laden", f, new Vector3(-0.8f, 0f, 0.02f), new Vector3(0.5f, 1.2f, 0.05f), m.laden).GetComponent<Collider>().enabled = false;
        Box("Laden", f, new Vector3(0.8f, 0f, 0.02f), new Vector3(0.5f, 1.2f, 0.05f), m.laden).GetComponent<Collider>().enabled = false;
    }

    /// <summary>Satteldach: Giebel als geschertes Prisma + zwei Dachflächen mit Überstand.</summary>
    void Satteldach(Transform parent, Vector3 traufe, float laenge, float breite, float neigung, Material dach, Material giebel)
    {
        float halb = breite / 2f;
        float firstHoehe = halb * Mathf.Tan(neigung * Mathf.Deg2Rad);
        var g = new GameObject("Giebel").transform;
        g.SetParent(parent, false);
        g.localPosition = traufe;
        g.localScale = new Vector3(1f, firstHoehe / halb, 1f);
        var prisma = GameObject.CreatePrimitive(PrimitiveType.Cube);
        prisma.name = "Giebelprisma";
        DestroyImmediate(prisma.GetComponent<Collider>());
        prisma.transform.SetParent(g, false);
        prisma.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
        float s = breite / Mathf.Sqrt(2f);
        prisma.transform.localScale = new Vector3(laenge, s, s);
        prisma.GetComponent<Renderer>().sharedMaterial = giebel;

        float flaeche = Mathf.Sqrt(halb * halb + firstHoehe * firstHoehe) + 0.9f;
        for (int seite = -1; seite <= 1; seite += 2)
        {
            var d = Box("Dachflaeche", parent, Vector3.zero, new Vector3(laenge + 1.6f, 0.25f, flaeche), dach);
            d.transform.localRotation = Quaternion.Euler(seite * neigung, 0f, 0f);
            Vector3 mitteFlaeche = new Vector3(0f, firstHoehe / 2f + 0.15f, seite * halb / 2f);
            d.transform.localPosition = traufe + mitteFlaeche + d.transform.localRotation * new Vector3(0f, 0f, seite * 0.35f);
        }
    }

    void Markierung(Transform parent, Vector3 pos, Material mat, string art)
    {
        // "H" aus drei Balken, ohne Collider
        foreach (var (p, s) in new[] { (new Vector3(-1f, 0f, 0f), new Vector3(0.35f, 0.02f, 3f)),
                                       (new Vector3(1f, 0f, 0f), new Vector3(0.35f, 0.02f, 3f)),
                                       (Vector3.zero, new Vector3(2f, 0.02f, 0.35f)) })
            Box("Markierung-" + art, parent, pos + p, s, mat).GetComponent<Collider>().enabled = false;
    }

    // ---------------------------------------------------------------- Materialseilbahn

    void BaueSeilbahn(Mats m)
    {
        var root = new GameObject("Materialseilbahn").transform;
        Vector3 tal = Welt(talstationPos), berg = Welt(bergstationPos);
        Vector3 richtung = new Vector3(berg.x - tal.x, 0f, berg.z - tal.z).normalized;
        Quaternion rot = Quaternion.LookRotation(richtung);

        Station("Talstation", root, tal, rot, m);
        Station("Bergstation", root, berg, rot * Quaternion.Euler(0f, 180f, 0f), m);

        // Stützen wie bei einer echten Seilbahn planen: entlang des Geländeprofils jeweils die
        // am weitesten entfernte Stütze wählen, von der aus das Seil überall frei über dem Gelände hängt
        // (z. B. direkt auf Kuppen und Graten). Kein Seilfeld darf das Gelände berühren.
        float horiz = Vector2.Distance(talstationPos, bergstationPos);
        Vector3 ende = berg + Vector3.up * 5.5f;
        var punkte = new List<Vector3> { tal + Vector3.up * 5.5f };
        float letzte = 0f;
        for (int schutz = 0; schutz < 60; schutz++)
        {
            Vector3 von = punkte[punkte.Count - 1];
            if (horiz - letzte <= 700f && SeilFrei(von, ende)) { punkte.Add(ende); break; }

            float bestS = -1f;
            Vector3 bestP = Vector3.zero;
            for (float s = letzte + 30f; s < horiz - 15f && s - letzte <= 700f; s += 5f)
            {
                Vector2 p2 = Vector2.Lerp(talstationPos, bergstationPos, s / horiz);
                float boden = HoeheWelt(p2);
                for (float h = 14f; h <= 36f; h += 4f) // niedrigste Stütze, die passt
                {
                    var kandidat = new Vector3(p2.x, boden + h, p2.y);
                    if (SeilFrei(von, kandidat)) { bestS = s; bestP = kandidat; break; }
                }
            }
            if (bestS < 0f) // nichts passt (sehr steile Kuppe): hohe Stütze kurz dahinter
            {
                bestS = Mathf.Min(letzte + 30f, horiz - 15f);
                Vector2 p2 = Vector2.Lerp(talstationPos, bergstationPos, bestS / horiz);
                bestP = new Vector3(p2.x, HoeheWelt(p2) + 36f, p2.y);
            }
            punkte.Add(bestP);
            letzte = bestS;
        }
        if (punkte[punkte.Count - 1] != ende) punkte.Add(ende);

        for (int i = 1; i < punkte.Count - 1; i++) Stuetze(root, punkte[i], rot, m);

        // Zwei Seile (Trag- und Zugseil) mit Collidern – für Drohnen kaum sichtbar, wie in echt!
        Vector3 seitlich = rot * Vector3.right;
        for (int k = -1; k <= 1; k += 2)
        {
            var seil = new GameObject(k < 0 ? "Tragseil" : "Zugseil").transform;
            seil.SetParent(root, false);
            var mb = new MeshBau(1);
            for (int s = 0; s < punkte.Count - 1; s++)
            {
                Vector3 a = punkte[s] + seitlich * k * 1.1f, b = punkte[s + 1] + seitlich * k * 1.1f;
                int segs = Mathf.Max(4, Mathf.CeilToInt(Vector3.Distance(a, b) / 8f));
                for (int j = 0; j < segs; j++)
                {
                    Vector3 p0 = SeilPunkt(a, b, j / (float)segs), p1 = SeilPunkt(a, b, (j + 1f) / segs);
                    mb.Zylinder(0, p0, p1, 0.045f, 0.045f, 5, false);
                    var c = new GameObject("Seil-Collider");
                    c.transform.SetParent(seil, false);
                    c.transform.SetPositionAndRotation((p0 + p1) / 2f, Quaternion.LookRotation(p1 - p0));
                    var cap = c.AddComponent<CapsuleCollider>();
                    cap.direction = 2;
                    cap.radius = 0.12f;
                    cap.height = Vector3.Distance(p0, p1) + 0.24f;
                }
            }
            var vis = EinfachObjekt("SeilMesh", mb.Bauen(seil.name), m.seil);
            vis.transform.SetParent(seil, false);
            AssetDatabase.CreateAsset(vis.GetComponent<MeshFilter>().sharedMesh, GenOrdner + "/Meshes/" + seil.name + ".asset");
        }

        // eine Materialkiste hängt auf halber Strecke des ersten Seilfelds
        Vector3 kp = SeilPunkt(punkte[0] + seitlich * 1.1f, punkte[1] + seitlich * 1.1f, 0.4f);
        Box("Gehaenge", root, kp - Vector3.up * 1f, new Vector3(0.08f, 2f, 0.08f), m.metall);
        var kiste = Box("Materialkiste", root, kp - Vector3.up * 2.6f, new Vector3(1.6f, 1.2f, 1.1f), m.metall);
        kiste.transform.rotation = rot;
    }

    /// <summary>
    /// Hängt das Seil zwischen a und b überall frei? Gefordert sind 10 m Bodenabstand,
    /// in der Nähe der Stützen/Stationen weniger (dort kommt das Seil ja von oben herunter).
    /// </summary>
    bool SeilFrei(Vector3 a, Vector3 b)
    {
        float laenge = new Vector2(b.x - a.x, b.z - a.z).magnitude;
        int schritte = Mathf.Max(4, Mathf.CeilToInt(laenge / 3f));
        for (int i = 1; i < schritte; i++)
        {
            float t = i / (float)schritte;
            Vector3 q = SeilPunkt(a, b, t);
            float abstandZurStuetze = Mathf.Min(t, 1f - t) * laenge;
            float gefordert = Mathf.Min(10f, 2f + 0.3f * abstandZurStuetze);
            if (q.y - HoeheWelt(new Vector2(q.x, q.z)) < gefordert) return false;
        }
        return true;
    }

    static Vector3 SeilPunkt(Vector3 a, Vector3 b, float t)
    {
        float durchhang = Vector3.Distance(a, b) * 0.025f;
        return Vector3.Lerp(a, b, t) - Vector3.up * durchhang * 4f * t * (1f - t);
    }

    void Station(string name, Transform parent, Vector3 pos, Quaternion rot, Mats m)
    {
        var s = new GameObject(name).transform;
        s.SetParent(parent, false);
        s.SetPositionAndRotation(pos, rot);
        Box("Fundament", s, new Vector3(0f, 0.2f, 0f), new Vector3(5f, 1.4f, 4f), m.beton);
        Box("Gebaeude", s, new Vector3(0f, 2.4f, -0.5f), new Vector3(5f, 3f, 3f), m.holz);
        Satteldach(s, new Vector3(0f, 3.9f, -0.5f), 5f, 3f, 20f, m.dach, m.holz);
        Box("Seilausfahrt", s, new Vector3(0f, 5f, 1.4f), new Vector3(3.2f, 0.4f, 1.6f), m.metall);
    }

    void Stuetze(Transform parent, Vector3 oben, Quaternion rot, Mats m)
    {
        float boden = HoeheWelt(new Vector2(oben.x, oben.z));
        float h = oben.y - boden + 1f;
        var s = new GameObject("Stuetze").transform;
        s.SetParent(parent, false);
        s.SetPositionAndRotation(new Vector3(oben.x, boden, oben.z), rot);
        Box("Betonsockel", s, new Vector3(0f, 0.3f, 0f), new Vector3(2.2f, 1.2f, 2.2f), m.beton);
        for (int ix = -1; ix <= 1; ix += 2)
            Box("Mast", s, new Vector3(ix * 0.5f, h / 2f, 0f), new Vector3(0.3f, h, 0.3f), m.metall);
        Box("Traverse", s, new Vector3(0f, h - 0.6f, 0f), new Vector3(3.2f, 0.35f, 0.5f), m.metall);
        for (float y = 3f; y < h - 2f; y += 4f)
            Box("Strebe", s, new Vector3(0f, y, 0f), new Vector3(1.0f, 0.15f, 0.15f), m.metall);
    }

    // ---------------------------------------------------------------- Drohne, Grenzen, Licht

    void SetzeDrohne()
    {
        Vector3 pos = Welt(startPos) + Vector3.up * 1.5f;
        Vector2 zh = (huettePos - startPos).normalized;
        Quaternion rot = Quaternion.LookRotation(new Vector3(zh.x, 0f, zh.y));

        GameObject d = null;
        if (drohnenPrefab != null) d = (GameObject)PrefabUtility.InstantiatePrefab(drohnenPrefab);
        else d = KopiereDrohneAusSzene();
        if (d == null)
        {
            Debug.LogWarning("Keine Drohne gefunden – bitte manuell auf den Landeplatz der Start-Lichtung setzen.");
            return;
        }
        d.transform.SetPositionAndRotation(pos, rot);
        var rb = d.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
        ErgaenzeDrohnenCollider(d);
        drohne = d.transform;
    }

    /// <summary>Ohne Collider fliegt die Drohne durch Bäume und Seile. Nur ergänzen, wenn sie noch keinen hat.</summary>
    static void ErgaenzeDrohnenCollider(GameObject d)
    {
        if (d.GetComponentInChildren<Collider>() != null) return;
        Bounds b = default;
        bool erster = true;
        foreach (var mf in d.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 ecke = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                Vector3 p = d.transform.InverseTransformPoint(mf.transform.TransformPoint(ecke));
                if (erster) { b = new Bounds(p, Vector3.zero); erster = false; } else b.Encapsulate(p);
            }
        }
        if (erster) return;
        var c = d.AddComponent<BoxCollider>();
        // etwas enger als das Modell: Antenne und Rotorspitzen sollen nicht "unsichtbar" anstoßen
        c.size = Vector3.Scale(b.size, new Vector3(0.85f, 0.75f, 0.85f));
        c.center = new Vector3(b.center.x, b.min.y + c.size.y / 2f, b.center.z);
    }

    GameObject KopiereDrohneAusSzene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DrohnenSzene) == null) return null;
        Scene ziel = SceneManager.GetActiveScene();
        Scene quelle = EditorSceneManager.OpenScene(DrohnenSzene, OpenSceneMode.Additive);
        GameObject kopie = null;
        foreach (var r in quelle.GetRootGameObjects())
        {
            var dc = r.GetComponentInChildren<DroneController>(true);
            if (dc == null) continue;
            kopie = Object.Instantiate(dc.gameObject);
            kopie.name = dc.gameObject.name;
            // Meshes, die nur in der Quell-Szene existieren (z. B. ProBuilder), mitkopieren
            foreach (var mf in kopie.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && !AssetDatabase.Contains(mf.sharedMesh)) mf.sharedMesh = Object.Instantiate(mf.sharedMesh);
            foreach (var mc in kopie.GetComponentsInChildren<MeshCollider>(true))
                if (mc.sharedMesh != null && !AssetDatabase.Contains(mc.sharedMesh)) mc.sharedMesh = Object.Instantiate(mc.sharedMesh);
            SceneManager.MoveGameObjectToScene(kopie, ziel);
            break;
        }
        EditorSceneManager.CloseScene(quelle, true);
        SceneManager.SetActiveScene(ziel);
        return kopie;
    }

    void ErzeugeGrenzen()
    {
        var root = new GameObject("Weltgrenzen").transform;
        float s = groesse, hoch = maxHoehe * 2f, dick = 10f;
        Wand(root, "Sued", new Vector3(s / 2f, hoch / 2f, -dick / 2f), new Vector3(s + 2 * dick, hoch, dick));
        Wand(root, "Nord", new Vector3(s / 2f, hoch / 2f, s + dick / 2f), new Vector3(s + 2 * dick, hoch, dick));
        Wand(root, "West", new Vector3(-dick / 2f, hoch / 2f, s / 2f), new Vector3(dick, hoch, s));
        Wand(root, "Ost", new Vector3(s + dick / 2f, hoch / 2f, s / 2f), new Vector3(dick, hoch, s));
    }

    void Wand(Transform parent, string name, Vector3 pos, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.AddComponent<BoxCollider>().size = size;
    }

    void RichteLichtUndKameraEin()
    {
        var licht = Object.FindFirstObjectByType<Light>();
        if (licht != null)
        {
            licht.name = "Sonne";
            licht.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            licht.color = new Color(1f, 0.96f, 0.88f);
            licht.intensity = 1.25f;
            licht.shadows = LightShadows.Soft;
        }
        Shader hs = Shader.Find("Skybox/Procedural");
        if (hs != null)
        {
            var himmel = new Material(hs) { name = "Himmel" };
            himmel.SetColor("_GroundColor", new Color(0.62f, 0.70f, 0.78f)); // Horizont im Dunst statt schwarzem Boden
            himmel.SetFloat("_Exposure", 1.2f);
            himmel.SetFloat("_AtmosphereThickness", 0.9f);
            AssetDatabase.CreateAsset(himmel, GenOrdner + "/Materialien/Himmel.mat");
            RenderSettings.skybox = himmel;
        }
        RenderSettings.sun = licht;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = wetterErzeugen ? 3.912f / sichtweiteUnten : 0.0003f;
        RenderSettings.fogColor = wetterErzeugen ? new Color(0.56f, 0.60f, 0.63f) : new Color(0.68f, 0.76f, 0.84f);

        var cam = Camera.main;
        if (cam == null) return;
        cam.farClipPlane = 9000f;
        cam.nearClipPlane = 0.1f;
        if (drohne != null)
        {
            var follow = cam.GetComponent<DroneCameraFollow>();
            if (follow == null) follow = cam.gameObject.AddComponent<DroneCameraFollow>();
            follow.target = drohne;
            cam.transform.position = drohne.position - drohne.forward * 7f + Vector3.up * 4f;
            cam.transform.LookAt(drohne);
        }
        else
        {
            Vector3 start = Welt(startPos);
            cam.transform.position = start + new Vector3(0f, 6f, 0f) - (Welt(huettePos) - start).normalized * 14f;
            cam.transform.LookAt(Welt(huettePos));
        }
    }

    // ---------------------------------------------------------------- Wetter

    void ErzeugeWetter()
    {
        var root = new GameObject("Wetter");
        var wetter = root.AddComponent<WetterNebel>();
        wetter.meereshoeheNull = meereshoeheNull;
        wetter.nebelUntergrenze = nebelUntergrenze;
        wetter.nebelObergrenze = nebelObergrenze;
        wetter.sichtweiteUnten = sichtweiteUnten;
        wetter.sichtweiteImNebel = sichtweiteImNebel;
        wetter.sonne = Object.FindFirstObjectByType<Light>();

        Texture2D wolken = WolkenTextur();

        // Quad mit UVs, über die ganze Karte samt Kulisse
        float g = groesse * 3f, h = g / 2f;
        var mesh = new Mesh { name = "Wolkenebene" };
        mesh.vertices = new[] { new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, GenOrdner + "/Meshes/Wolkenebene.asset");

        // Mehrere übereinander liegende, halbtransparente Ebenen ergeben eine dicke Wolkenschicht
        const int ebenen = 8;
        var renderer = new List<Renderer>();
        for (int i = 0; i < ebenen; i++)
        {
            float t = i / (float)(ebenen - 1);
            float y = Mathf.Lerp(nebelUntergrenze, nebelObergrenze, t) - meereshoeheNull;
            float dichte = Mathf.Lerp(0.35f, 0.6f, Mathf.Sin(t * Mathf.PI)); // in der Mitte am dichtesten
            var m = WolkenMat("Wolken" + i, wolken, new Color(0.86f, 0.88f, 0.9f, dichte), new Vector2(R(0f, 1f), R(0f, 1f)));
            var go = EinfachObjekt("Wolkenebene " + (i + 1), mesh, m);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(groesse / 2f, y, groesse / 2f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            renderer.Add(mr);
        }
        wetter.wolkenEbenen = renderer.ToArray();
        wetter.regen = Niederschlag(root.transform, "Regen", true);
        wetter.schnee = Niederschlag(root.transform, "Schneefall", false);
    }

    Texture2D WolkenTextur()
    {
        const int sz = 512;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        var px = new Color[sz * sz];
        Vector2 o = new Vector2(R(0f, 100f), R(0f, 100f));
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float u = x / (float)sz, v = y / (float)sz;
            float n = KachelRauschen(u, v, 3f, o) * 0.5f + KachelRauschen(u, v, 7f, o * 1.3f) * 0.3f + KachelRauschen(u, v, 17f, o * 1.9f) * 0.2f;
            float a = SS(0.32f, 0.68f, n);
            float hell = 0.85f + 0.15f * KachelRauschen(u, v, 11f, o * 2.7f);
            px[y * sz + x] = new Color(hell, hell, hell, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        string pfad = GenOrdner + "/Texturen/Wolken.png";
        Texture2D asset = SpeicherePng(tex, pfad, true);
        var imp = (TextureImporter)AssetImporter.GetAtPath(pfad);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }

    Material WolkenMat(string name, Texture2D tex, Color farbe, Vector2 versatz)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
        var m = new Material(s) { name = name };
        if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(14f, 14f)); m.SetTextureOffset("_BaseMap", versatz); }
        m.mainTexture = tex;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", farbe);
        m.color = farbe;
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_Cull", 0f); // von oben und unten sichtbar
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(m, GenOrdner + "/Materialien/" + name + ".mat");
        return m;
    }

    void ErzeugeAuftrag()
    {
        var go = new GameObject("Lieferauftrag");
        var a = go.AddComponent<Lieferauftrag>();
        a.meereshoeheNull = meereshoeheNull;
        a.start = GameObject.Find("Start-Lichtung")?.transform;
        a.ziel = GameObject.Find("Landeplatz-Huette")?.transform;
    }

    // ---------------------------------------------------------------- Hilfen: Objekte

    GameObject Box(string name, Transform parent, Vector3 lokal, Vector3 groesse, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lokal;
        go.transform.localScale = groesse;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    GameObject Zylinder(string name, Transform parent, Vector3 lokal, Vector3 groesse, Quaternion rot, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lokal;
        go.transform.localRotation = rot;
        go.transform.localScale = groesse;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    GameObject EinfachObjekt(string name, Mesh mesh, params Material[] mats)
    {
        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        return go;
    }

    GameObject AlsPrefab(GameObject go)
    {
        var mesh = go.GetComponent<MeshFilter>().sharedMesh;
        AssetDatabase.CreateAsset(mesh, GenOrdner + "/Meshes/" + go.name + ".asset");
        var mc = go.GetComponent<MeshCollider>();
        if (mc != null) mc.sharedMesh = mesh;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, GenOrdner + "/Prefabs/" + go.name + ".prefab");
        DestroyImmediate(go);
        return prefab;
    }

    void Setze(GameObject prefab, Vector3 pos, Quaternion rot, Vector3 scale, Transform parent)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = scale;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
    }

    // ---------------------------------------------------------------- Hilfen: Mathe

    float HoeheWelt(Vector2 p)
    {
        float fx = Mathf.Clamp(p.x / zelle, 0f, HeightRes - 1.001f), fz = Mathf.Clamp(p.y / zelle, 0f, HeightRes - 1.001f);
        int x = (int)fx, z = (int)fz;
        float tx = fx - x, tz = fz - z;
        return Mathf.Lerp(Mathf.Lerp(hoehe[z, x], hoehe[z, x + 1], tx), Mathf.Lerp(hoehe[z + 1, x], hoehe[z + 1, x + 1], tx), tz);
    }

    Vector3 Welt(Vector2 p) => new Vector3(p.x, td != null ? td.GetInterpolatedHeight(p.x / groesse, p.y / groesse) : HoeheWelt(p), p.y);

    static float SS(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    static float Fbm(float x, float y, int oktaven)
    {
        float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
        for (int i = 0; i < oktaven; i++)
        {
            sum += amp * Mathf.PerlinNoise(x * freq, y * freq);
            norm += amp; amp *= 0.5f; freq *= 2f;
        }
        return sum / norm;
    }

    static float Ridged(float x, float y, int oktaven)
    {
        float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
        for (int i = 0; i < oktaven; i++)
        {
            float r = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * freq, y * freq) - 1f);
            sum += amp * r * r;
            norm += amp; amp *= 0.38f; freq *= 2f; // kleinere Oktaven schwächer -> keine Nadelspitzen
        }
        return sum / norm;
    }

    static float KachelRauschen(float u, float v, float f, Vector2 o)
    {
        float a = Mathf.PerlinNoise(u * f + o.x, v * f + o.y);
        float b = Mathf.PerlinNoise((u - 1f) * f + o.x, v * f + o.y);
        float c = Mathf.PerlinNoise(u * f + o.x, (v - 1f) * f + o.y);
        float d = Mathf.PerlinNoise((u - 1f) * f + o.x, (v - 1f) * f + o.y);
        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    float Rand() => (float)rng.NextDouble();

    static void Fortschritt(string text, float p) => EditorUtility.DisplayProgressBar("Wald-Generator", text, p);

    static void Ordner(string pfad)
    {
        if (AssetDatabase.IsValidFolder(pfad)) return;
        string parent = Path.GetDirectoryName(pfad)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) Ordner(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(pfad));
    }

    static void ZuBuildSettings(string pfad)
    {
        var szenen = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (szenen.Exists(s => s.path == pfad)) return;
        szenen.Add(new EditorBuildSettingsScene(pfad, true));
        EditorBuildSettings.scenes = szenen.ToArray();
    }

    // ---------------------------------------------------------------- Mesh-Baukasten

    class MeshBau
    {
        readonly List<Vector3> v = new();
        readonly List<Vector2> uvs = new();
        readonly List<int>[] subs;
        readonly Vector2 rauschOffset;
        int letzteL = -1, letzteR = -1;

        public MeshBau(int submeshes)
        {
            subs = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) subs[i] = new List<int>();
            rauschOffset = new Vector2(Random.Range(0f, 100f), Random.Range(0f, 100f));
        }

        // Ohne eigene Angabe: schräge Projektion in Metern (nahtlos, reicht für fleckige Texturen)
        int V(Vector3 p) => V(p, new Vector2(p.x + p.z * 0.6f, p.y + p.z * 0.4f));
        int V(Vector3 p, Vector2 uv) { v.Add(p); uvs.Add(uv); return v.Count - 1; }
        void Tri(int s, int a, int b, int c) { subs[s].Add(a); subs[s].Add(b); subs[s].Add(c); }

        /// <summary>Band (z. B. Wasseroberfläche): verbindet das neue Punktepaar mit dem vorherigen.</summary>
        public void Quad(int s, Vector3 links, Vector3 rechts, Vector3? vorher, float laengs = 0f)
        {
            int l = V(links, new Vector2(0f, laengs)), r = V(rechts, new Vector2(1f, laengs));
            if (vorher.HasValue && letzteL >= 0)
            {
                Tri(s, letzteL, l, letzteR);
                Tri(s, letzteR, l, r);
            }
            letzteL = l; letzteR = r;
        }

        static void Basis(Vector3 achse, out Vector3 u, out Vector3 w)
        {
            if (Mathf.Abs(Vector3.Dot(achse, Vector3.up)) > 0.9f) u = Vector3.right;
            else u = Vector3.Cross(Vector3.up, achse).normalized;
            w = Vector3.Cross(u, achse).normalized;
        }

        public void Zylinder(int s, Vector3 unten, Vector3 oben, float r0, float r1, int seiten, bool deckel)
        {
            Vector3 achse = (oben - unten).normalized;
            Basis(achse, out Vector3 u, out Vector3 w);
            var bu = new int[seiten + 1];
            var bo = new int[seiten + 1];
            for (int i = 0; i <= seiten; i++)
            {
                float a = i / (float)seiten * Mathf.PI * 2f;
                Vector3 d = Mathf.Cos(a) * u + Mathf.Sin(a) * w;
                bu[i] = V(unten + d * r0);
                bo[i] = V(oben + d * r1);
            }
            for (int i = 0; i < seiten; i++)
            {
                Tri(s, bu[i], bo[i], bu[i + 1]);
                Tri(s, bu[i + 1], bo[i], bo[i + 1]);
            }
            if (!deckel) return;
            int cu = V(unten), co = V(oben);
            var ru = new int[seiten + 1];
            var ro = new int[seiten + 1];
            for (int i = 0; i <= seiten; i++) { ru[i] = V(v[bu[i]]); ro[i] = V(v[bo[i]]); }
            for (int i = 0; i < seiten; i++)
            {
                Tri(s, cu, ru[i], ru[i + 1]);
                Tri(s, co, ro[i + 1], ro[i]);
            }
        }

        public void Kegel(int s, Vector3 basis, float hoehe, float r, int seiten, float drehung)
        {
            Vector3 spitze = basis + Vector3.up * hoehe;
            var ring = new Vector3[seiten + 1];
            for (int i = 0; i < seiten; i++)
            {
                float a = (i / (float)seiten * 360f + drehung) * Mathf.Deg2Rad;
                float rr = r * (0.85f + 0.3f * Mathf.PerlinNoise(i * 0.7f + rauschOffset.x, basis.y + rauschOffset.y));
                ring[i] = basis + new Vector3(Mathf.Cos(a) * rr, -0.08f * hoehe, Mathf.Sin(a) * rr);
            }
            ring[seiten] = ring[0];
            int mitte = V(basis + Vector3.up * 0.05f * hoehe);
            for (int i = 0; i < seiten; i++)
            {
                Tri(s, V(ring[i]), V(spitze), V(ring[i + 1]));
                Tri(s, mitte, V(ring[i]), V(ring[i + 1]));
            }
        }

        public void Klumpen(int s, Vector3 mitte, float r, Vector3 streckung, float rauheit, int breiten, int laengen)
        {
            var idx = new int[breiten + 1, laengen + 1];
            for (int j = 0; j <= breiten; j++)
            {
                float lat = -Mathf.PI / 2f + j / (float)breiten * Mathf.PI;
                for (int i = 0; i <= laengen; i++)
                {
                    float lon = i == laengen ? 0f : i / (float)laengen * Mathf.PI * 2f;
                    Vector3 d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    float n = Rauschen3(d * 1.7f);
                    idx[j, i] = V(mitte + Vector3.Scale(d, streckung) * r * (1f + (n - 0.5f) * 2f * rauheit));
                }
            }
            for (int j = 0; j < breiten; j++)
            for (int i = 0; i < laengen; i++)
            {
                int a = idx[j, i], b = idx[j + 1, i], c = idx[j, i + 1], d = idx[j + 1, i + 1];
                Tri(s, a, b, c);
                Tri(s, c, b, d);
            }
        }

        float Rauschen3(Vector3 p)
        {
            float ox = rauschOffset.x, oy = rauschOffset.y;
            return (Mathf.PerlinNoise(p.x + ox, p.y + oy) + Mathf.PerlinNoise(p.y + oy, p.z + ox) + Mathf.PerlinNoise(p.z + ox, p.x + oy)) / 3f;
        }

        public Mesh Bauen(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uvs);
            m.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
