using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Der Drohnenkonfigurator in der Szene "Werkstatt".
///
/// Das Script baut die komplette Oberfläche (Drohne in der Mitte, Bauteil-Liste rechts,
/// Geführter Modus mit Checkliste) beim Start selbst auf. Du musst nichts in die Szene ziehen:
/// Beim Start der Szene "Werkstatt" wird es automatisch erzeugt. Die alte Test-Oberfläche
/// (Canvas mit WerkstattUI) wird dabei ausgeblendet.
/// </summary>
public class WerkstattController : MonoBehaviour
{
    [Header("Optional")]
    [Tooltip("Eigenes Propeller-Bild für die Drohne (sonst wird ein Standard-Propeller gezeichnet)")]
    public Sprite rotorSprite;
    [Tooltip("Szene, die der Zurück-Button lädt (muss in den Build Settings stehen)")]
    public string zurueckSzene = "Startscreen";

    // ---------- Farben ----------
    // Palette "Schiefer und Messing": ruhige graue Flächen, ein einziger warmer Akzent.
    static readonly Color Hintergrund = Hex("16191D");
    static readonly Color PanelFarbe = Hex("1B1F24");
    static readonly Color KachelFarbe = Hex("232830");
    static readonly Color KachelHover = Hex("2A3039");
    static readonly Color KachelAktiv = Hex("2E2B26");
    static readonly Color RumpfLeer = Hex("1D2126");
    static readonly Color Rand = Hex("353B44");
    static readonly Color Akzent = Hex("C2A472");
    static readonly Color AkzentDunkel = Hex("6F5F43");
    static readonly Color Linie = Hex("D9D6D0");
    static readonly Color TextHell = Hex("E8E5DF");
    static readonly Color TextGedaempft = Hex("979CA4");
    static readonly Color TextDunkel = Hex("1C1A15");
    static readonly Color Erfolg = Hex("A3BF9C");
    static readonly Color Warnung = Hex("D6A76B");
    static readonly Color Fehler = Hex("D58A80");

    const float PanelBreite = 520f;
    const int RotorAnzahl = 4;

    static readonly BauteilKategorie[] Schritte =
        (BauteilKategorie[])Enum.GetValues(typeof(BauteilKategorie));

    // ---------- Daten und Zustand ----------
    List<Bauteil> katalog;
    readonly DrohnenKonfiguration konfig = new DrohnenKonfiguration();

    bool gefuehrt;
    int schritt;
    bool hatFilter;
    BauteilKategorie filter;
    string suche = "";
    Bauteil hover;

    float drehwinkel;
    float toastBis;
    float toastAlpha = -1f;

    // ---------- UI-Verweise ----------
    RectTransform root, stage, rig, gridContent, checklistRoot, chipsRoot;
    ScrollRect scroll;
    TMP_InputField suchFeld;
    GameObject suchWurzel, weiterGo, leerText;
    Button weiterButton;
    TextMeshProUGUI titelText, untertitelText, modusText;
    TextMeshProUGUI panelTitel, panelUntertitel, anzahlText, fortschrittText, toastText;
    TextMeshProUGUI detailKat, detailName, detailBeschr, detailWerte;
    TextMeshProUGUI statGewicht, statSchub, statVerhaeltnis, statFlugzeit;

    Image rumpf, rumpfRand;
    readonly List<Image> armBilder = new List<Image>();
    readonly List<Image> ringBilder = new List<Image>();
    readonly List<Image> motorBilder = new List<Image>();
    readonly List<Image> propBilder = new List<Image>();
    readonly Dictionary<BauteilKategorie, Image> slotBilder = new Dictionary<BauteilKategorie, Image>();
    readonly Dictionary<BauteilKategorie, List<RectTransform>> pulsZiele =
        new Dictionary<BauteilKategorie, List<RectTransform>>();

    readonly List<KachelAnsicht> kacheln = new List<KachelAnsicht>();
    readonly List<ChipAnsicht> chips = new List<ChipAnsicht>();
    readonly List<ZeileAnsicht> zeilen = new List<ZeileAnsicht>();

    class KachelAnsicht
    {
        public Bauteil teil;
        public Image hintergrund, rand;
        public GameObject haken;
    }

    class ChipAnsicht
    {
        public bool alle;
        public BauteilKategorie kategorie;
        public Image hintergrund, rand;
        public TextMeshProUGUI text;
    }

    class ZeileAnsicht
    {
        public BauteilKategorie kategorie;
        public Image rand, box;
        public GameObject haken;
        public TextMeshProUGUI text, wert;
    }

    // ---------- Automatischer Start ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSzeneGeladen;
        SceneManager.sceneLoaded += OnSzeneGeladen;
        ErzeugeFallsNoetig(SceneManager.GetActiveScene());
    }

    static void OnSzeneGeladen(Scene szene, LoadSceneMode modus)
    {
        ErzeugeFallsNoetig(szene);
    }

    static void ErzeugeFallsNoetig(Scene szene)
    {
        if (szene.name != "Werkstatt") return;
        if (FindFirstObjectByType<WerkstattController>() != null) return;
        new GameObject("WerkstattController").AddComponent<WerkstattController>();
    }

    // ---------- Unity ----------

    void Start()
    {
        katalog = BauteilKatalog.Erstelle();

        // Alte Test-Oberfläche (Scroll View mit "Testteil 1-4") ausblenden
        WerkstattUI alt = FindFirstObjectByType<WerkstattUI>();
        if (alt != null) alt.gameObject.SetActive(false);

        if (FindFirstObjectByType<EventSystem>() == null)
            Debug.LogWarning("Werkstatt: Kein EventSystem in der Szene. Ohne EventSystem reagieren Buttons nicht auf Klicks.");

        foreach (BauteilKategorie k in Schritte) pulsZiele[k] = new List<RectTransform>();

        BaueOberflaeche();

        konfig.Geaendert += OnKonfigGeaendert;
        konfig.Laden(katalog); // stellt die zuletzt gespeicherte Konfiguration wieder her

        // Vom Startscreen aus im Geführten Modus starten: mit Schritt 1 beginnen
        if (WerkstattModus.GefuehrtStarten)
        {
            gefuehrt = true;
            schritt = 0;
            WerkstattModus.GefuehrtStarten = false;
        }

        AnsichtNeu();
        AktualisiereDrohne();
        AktualisiereStatistik();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // Propeller drehen sich, sobald Motoren, Propeller und Akku verbaut sind
        bool antrieb = konfig.HatKategorie(BauteilKategorie.Propeller)
                       && konfig.HatKategorie(BauteilKategorie.Motoren)
                       && konfig.HatKategorie(BauteilKategorie.Akku);
        if (antrieb) drehwinkel = (drehwinkel + 720f * dt) % 360f;
        for (int i = 0; i < pulsZiele[BauteilKategorie.Propeller].Count; i++)
        {
            RectTransform prop = pulsZiele[BauteilKategorie.Propeller][i];
            if (prop != null) prop.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? -1f : 1f) * drehwinkel);
        }

        // Das Bauteil, das gerade ausgewählt wird, pulsiert leicht an der Drohne
        BauteilKategorie fokus;
        bool hatFokus = TryFokus(out fokus);
        float puls = 1f + 0.06f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f));
        foreach (var kv in pulsZiele)
        {
            float s = (hatFokus && kv.Key == fokus) ? puls : 1f;
            foreach (RectTransform rt in kv.Value)
            {
                if (rt != null) rt.localScale = new Vector3(s, s, 1f);
            }
        }

        // Hinweis-Text ausblenden
        float a = Mathf.Clamp01((toastBis - Time.unscaledTime) * 2f);
        if (!Mathf.Approximately(a, toastAlpha))
        {
            toastAlpha = a;
            toastText.alpha = a;
        }
    }

    bool TryFokus(out BauteilKategorie kategorie)
    {
        if (gefuehrt)
        {
            kategorie = Schritte[schritt];
            return true;
        }
        kategorie = filter;
        return hatFilter;
    }

    // ===================================================================
    //  Oberfläche aufbauen
    // ===================================================================

    void BaueOberflaeche()
    {
        var cgo = new GameObject("WerkstattCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.layer = 5;
        cgo.transform.SetParent(transform, false);

        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        root = (RectTransform)cgo.transform;

        Image bg = NewImage("Hintergrund", root, null, Hintergrund);
        Stretch(bg.rectTransform);


        BaueBuehne();
        BaueSeitenpanel();
    }

    // ---------- Bühne (linke Seite mit der Drohne) ----------

    void BaueBuehne()
    {
        stage = NewRect("Buehne", root);
        Stretch(stage, 0f, 0f, PanelBreite, 0f);

        titelText = NewText("Titel", stage, "Drohnenwerkstatt", 44, TextHell, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Anchor(titelText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -44f), new Vector2(800f, 58f));

        untertitelText = NewText("Untertitel", stage, "", 22, TextGedaempft, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Anchor(untertitelText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -104f), new Vector2(900f, 32f));

        Button modus = NewButton("ModusButton", stage, "Geführter Modus", false, null);
        Anchor((RectTransform)modus.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -52f), new Vector2(280f, 54f));
        modusText = modus.GetComponentInChildren<TextMeshProUGUI>();
        modus.onClick.AddListener(() => SetGefuehrt(!gefuehrt));

        BaueDrohne();
        BaueStatistik();

        Button zurueck = NewButton("ZurueckButton", stage, "Zurück", false, UiSprites.ChevronLeft());
        Anchor((RectTransform)zurueck.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(56f, 56f), new Vector2(180f, 56f));
        zurueck.onClick.AddListener(Zurueck);

        weiterButton = NewButton("WeiterButton", stage, "Weiter", false, null);
        Anchor((RectTransform)weiterButton.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(250f, 56f), new Vector2(180f, 56f));
        weiterButton.onClick.AddListener(Weiter);
        weiterGo = weiterButton.gameObject;

        Button speichern = NewButton("SpeichernButton", stage, "Konfiguration speichern", true, null);
        Anchor((RectTransform)speichern.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-56f, 56f), new Vector2(330f, 56f));
        speichern.onClick.AddListener(Speichern);

        toastText = NewText("Hinweis", stage, "", 20, Erfolg, FontStyles.Bold, TextAlignmentOptions.BottomRight);
        Anchor(toastText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-56f, 126f), new Vector2(760f, 32f));
        toastText.alpha = 0f;
    }

    void BaueDrohne()
    {
        rig = NewRect("Drohne", stage);
        Anchor(rig, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(760f, 760f));

        float d = 215f;
        Vector2[] pos =
        {
            new Vector2(-d, d), new Vector2(d, d), new Vector2(-d, -d), new Vector2(d, -d)
        };

        // Arme
        for (int i = 0; i < RotorAnzahl; i++)
        {
            Image arm = NewImage("Arm" + i, rig, UiSprites.RoundedRect(4), AkzentDunkel, true);
            RectTransform art = arm.rectTransform;
            Anchor(art, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(pos[i].magnitude - 90f, 10f));
            art.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(pos[i].y, pos[i].x) * Mathf.Rad2Deg);
            armBilder.Add(arm);
        }

        // Rumpf (um 45 Grad gedreht)
        rumpf = NewImage("Rumpf", rig, UiSprites.RoundedRect(26), KachelFarbe, true, true);
        Anchor(rumpf.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(176f, 176f));
        rumpf.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        rumpfRand = NewImage("Rand", rumpf.transform, UiSprites.RoundedOutline(26, 3f), Akzent, true);
        Stretch(rumpfRand.rectTransform);
        Klickbar(rumpf, () => FokusAuf(BauteilKategorie.Rahmen));
        pulsZiele[BauteilKategorie.Rahmen].Add(rumpf.rectTransform);

        // Kleine Symbole im Rumpf: Akku, Flugcontroller, Kamera
        BauteilKategorie[] innen = { BauteilKategorie.Akku, BauteilKategorie.Flugcontroller, BauteilKategorie.Kamera };
        float[] xs = { -46f, 0f, 46f };
        for (int i = 0; i < innen.Length; i++)
        {
            BauteilKategorie k = innen[i];
            Image ico = NewImage("Slot_" + k, rig, UiSprites.Icon(k), Akzent, false, true);
            Anchor(ico.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(xs[i], 0f), new Vector2(38f, 38f));
            Klickbar(ico, () => FokusAuf(k));
            slotBilder[k] = ico;
            pulsZiele[k].Add(ico.rectTransform);
        }

        // Vier Rotoren: Ring, Motor, Propeller
        Sprite propSprite = rotorSprite != null ? rotorSprite : UiSprites.Icon(BauteilKategorie.Propeller);
        for (int i = 0; i < RotorAnzahl; i++)
        {
            RectTransform rotor = NewRect("Rotor" + i, rig);
            Anchor(rotor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(200f, 200f));

            Image ring = NewImage("Ring", rotor, UiSprites.Ring(4f), Akzent, false, true);
            Stretch(ring.rectTransform);
            Klickbar(ring, () => FokusAuf(BauteilKategorie.Propeller));
            ringBilder.Add(ring);

            Image motor = NewImage("Motor", rotor, UiSprites.Circle(), Akzent);
            Anchor(motor.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
            motorBilder.Add(motor);
            pulsZiele[BauteilKategorie.Motoren].Add(motor.rectTransform);

            Image prop = NewImage("Propeller", rotor, propSprite, Akzent);
            Anchor(prop.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(156f, 156f));
            prop.preserveAspect = true;
            propBilder.Add(prop);
            pulsZiele[BauteilKategorie.Propeller].Add(prop.rectTransform);
        }
    }

    void BaueStatistik()
    {
        Image leiste = NewImage("Statistik", stage, UiSprites.RoundedRect(18), KachelFarbe, true);
        Anchor(leiste.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(660f, 92f));
        Image rand = NewImage("Rand", leiste.transform, UiSprites.RoundedOutline(18, 2f), Rand, true);
        Stretch(rand.rectTransform);

        RectTransform inhalt = NewRect("Inhalt", leiste.transform);
        Stretch(inhalt, 12f, 8f, 12f, 8f);
        HorizontalLayoutGroup h = inhalt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;

        statGewicht = StatZelle(inhalt, "Gewicht");
        statSchub = StatZelle(inhalt, "Max. Schub");
        statVerhaeltnis = StatZelle(inhalt, "Schub zu Gewicht");
        statFlugzeit = StatZelle(inhalt, "Flugzeit (geschätzt)");
    }

    TextMeshProUGUI StatZelle(Transform parent, string label)
    {
        RectTransform zelle = NewRect("Zelle", parent);
        VerticalLayoutGroup v = zelle.gameObject.AddComponent<VerticalLayoutGroup>();
        v.childAlignment = TextAnchor.MiddleCenter;
        v.spacing = 2f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = true;

        NewText("Label", zelle, label, 15, TextGedaempft, FontStyles.Normal, TextAlignmentOptions.Center);
        return NewText("Wert", zelle, "-", 28, TextHell, FontStyles.Normal, TextAlignmentOptions.Center);
    }

    // ---------- Seitenpanel (rechts) ----------

    void BaueSeitenpanel()
    {
        Image panel = NewImage("Seitenpanel", root, null, PanelFarbe, false, true);
        RectTransform prt = panel.rectTransform;
        prt.anchorMin = new Vector2(1f, 0f);
        prt.anchorMax = new Vector2(1f, 1f);
        prt.pivot = new Vector2(1f, 0.5f);
        prt.sizeDelta = new Vector2(PanelBreite, 0f);
        prt.anchoredPosition = Vector2.zero;

        Image linie = NewImage("Linie", panel.transform, null, Rand);
        RectTransform lrt = linie.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(0f, 1f);
        lrt.pivot = new Vector2(0f, 0.5f);
        lrt.sizeDelta = new Vector2(2f, 0f);
        lrt.anchoredPosition = Vector2.zero;

        RectTransform inhalt = NewRect("Inhalt", panel.transform);
        Stretch(inhalt);
        VerticalLayoutGroup v = inhalt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(28, 28, 32, 28);
        v.spacing = 16f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // Kopf: Titel, Untertitel, Anzahl
        RectTransform kopf = NewRect("Kopf", inhalt);
        Elem(kopf.gameObject, -1f, 70f, -1f);
        panelTitel = NewText("Titel", kopf, "Bauteile", 32, TextHell, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Anchor(panelTitel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(340f, 44f));
        panelUntertitel = NewText("Untertitel", kopf, "", 18, TextGedaempft, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Anchor(panelUntertitel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -44f), new Vector2(400f, 26f));
        Image pille = NewImage("Anzahl", kopf, UiSprites.RoundedRect(14), MitAlpha(Akzent, 0.18f), true);
        Anchor(pille.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), new Vector2(64f, 36f));
        anzahlText = NewText("Zahl", pille.transform, "0", 20, Akzent, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(anzahlText.rectTransform);

        // Suche (nur im freien Modus)
        suchFeld = NewInput(inhalt, "Bauteile suchen");
        suchWurzel = suchFeld.gameObject;
        Elem(suchWurzel, -1f, 52f, -1f);
        suchFeld.onValueChanged.AddListener(OnSuche);

        BaueChips(inhalt);
        BaueListe(inhalt);
        BaueDetails(inhalt);
        BaueCheckliste(inhalt);
    }

    TMP_InputField NewInput(Transform parent, string platzhalter)
    {
        Image bg = NewImage("Suche", parent, UiSprites.RoundedRect(14), KachelFarbe, true, true);
        Image rand = NewImage("Rand", bg.transform, UiSprites.RoundedOutline(14, 2f), Rand, true);
        Stretch(rand.rectTransform);

        TMP_InputField feld = bg.gameObject.AddComponent<TMP_InputField>();

        Image lupe = NewImage("Lupe", bg.transform, UiSprites.Search(), TextGedaempft);
        Anchor(lupe.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(22f, 22f));

        RectTransform bereich = NewRect("Textbereich", bg.transform);
        Stretch(bereich, 50f, 6f, 14f, 6f);
        bereich.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI ph = NewText("Platzhalter", bereich, platzhalter, 19, TextGedaempft, FontStyles.Italic, TextAlignmentOptions.MidlineLeft);
        Stretch(ph.rectTransform);
        TextMeshProUGUI txt = NewText("Text", bereich, "", 19, TextHell, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        Stretch(txt.rectTransform);

        feld.textViewport = bereich;
        feld.textComponent = txt;
        feld.placeholder = ph;
        feld.targetGraphic = bg;
        feld.customCaretColor = true;
        feld.caretColor = Akzent;
        feld.selectionColor = MitAlpha(Akzent, 0.3f);
        return feld;
    }

    void BaueChips(Transform parent)
    {
        chipsRoot = NewRect("Kategorien", parent);
        GridLayoutGroup g = chipsRoot.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(148f, 38f);
        g.spacing = new Vector2(10f, 8f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;

        ErzeugeChip("Alle", true, BauteilKategorie.Rahmen);
        foreach (BauteilKategorie k in Schritte) ErzeugeChip(k.Anzeigename(), false, k);
    }

    void ErzeugeChip(string label, bool alle, BauteilKategorie kategorie)
    {
        Image bg = NewImage("Chip_" + label, chipsRoot, UiSprites.RoundedRect(12), KachelFarbe, true, true);
        Image rand = NewImage("Rand", bg.transform, UiSprites.RoundedOutline(12, 2f), Rand, true);
        Stretch(rand.rectTransform);
        TextMeshProUGUI txt = NewText("Text", bg.transform, label, 16, TextGedaempft, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(txt.rectTransform, 6f, 0f, 6f, 0f);

        chips.Add(new ChipAnsicht { alle = alle, kategorie = kategorie, hintergrund = bg, rand = rand, text = txt });

        Klickbar(bg, () =>
        {
            if (alle) hatFilter = false;
            else
            {
                hatFilter = true;
                filter = kategorie;
            }
            FilterGeaendert();
        });
    }

    void BaueListe(Transform parent)
    {
        RectTransform scrollRt = NewRect("Liste", parent);
        Elem(scrollRt.gameObject, -1f, 200f, 1f);
        Image fang = scrollRt.gameObject.AddComponent<Image>();
        fang.color = new Color(0f, 0f, 0f, 0f);

        scroll = scrollRt.gameObject.AddComponent<ScrollRect>();

        RectTransform vp = NewRect("Viewport", scrollRt);
        Stretch(vp);
        vp.gameObject.AddComponent<RectMask2D>();

        gridContent = NewRect("Inhalt", vp);
        gridContent.anchorMin = new Vector2(0f, 1f);
        gridContent.anchorMax = new Vector2(1f, 1f);
        gridContent.pivot = new Vector2(0.5f, 1f);
        gridContent.anchoredPosition = Vector2.zero;
        gridContent.sizeDelta = Vector2.zero;

        float zellenBreite = (PanelBreite - 56f - 12f) * 0.5f;
        GridLayoutGroup g = gridContent.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(zellenBreite, 128f);
        g.spacing = new Vector2(12f, 12f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 2;

        ContentSizeFitter fit = gridContent.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = vp;
        scroll.content = gridContent;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        TextMeshProUGUI leer = NewText("Leer", scrollRt, "Keine Bauteile gefunden", 18, TextGedaempft, FontStyles.Normal, TextAlignmentOptions.Center);
        Stretch(leer.rectTransform);
        leerText = leer.gameObject;
        leerText.SetActive(false);
    }

    void BaueDetails(Transform parent)
    {
        Image karte = NewImage("Details", parent, UiSprites.RoundedRect(16), KachelFarbe, true);
        Elem(karte.gameObject, -1f, 138f, -1f);
        Image rand = NewImage("Rand", karte.transform, UiSprites.RoundedOutline(16, 2f), Rand, true);
        Stretch(rand.rectTransform);

        RectTransform text = NewRect("Text", karte.transform);
        Stretch(text, 18f, 14f, 18f, 14f);
        VerticalLayoutGroup v = text.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 3f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        detailKat = NewText("Kategorie", text, "", 13, Akzent, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        detailKat.gameObject.SetActive(false); // keine überflüssige Zeile über dem Namen
        detailName = NewText("Name", text, "", 22, TextHell, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        detailName.overflowMode = TextOverflowModes.Ellipsis;
        Elem(detailName.gameObject, -1f, 30f, -1f);
        detailBeschr = NewText("Beschreibung", text, "", 16, TextGedaempft, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        detailBeschr.overflowMode = TextOverflowModes.Ellipsis;
        Elem(detailBeschr.gameObject, -1f, 44f, -1f);
        detailWerte = NewText("Werte", text, "", 15, Akzent, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Elem(detailWerte.gameObject, -1f, 22f, -1f);
    }

    void BaueCheckliste(Transform parent)
    {
        checklistRoot = NewRect("Checkliste", parent);
        VerticalLayoutGroup v = checklistRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        RectTransform kopf = NewRect("Kopf", checklistRoot);
        Elem(kopf.gameObject, -1f, 34f, -1f);
        TextMeshProUGUI titel = NewText("Titel", kopf, "Checkliste", 22, TextHell, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        Stretch(titel.rectTransform);
        fortschrittText = NewText("Fortschritt", kopf, "0/6", 20, Akzent, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        Stretch(fortschrittText.rectTransform);

        foreach (BauteilKategorie k in Schritte) ErzeugeZeile(k);
    }

    void ErzeugeZeile(BauteilKategorie kategorie)
    {
        int index = Array.IndexOf(Schritte, kategorie);

        Image bg = NewImage("Zeile_" + kategorie, checklistRoot, UiSprites.RoundedRect(12), KachelFarbe, true, true);
        Elem(bg.gameObject, -1f, 46f, -1f);
        Image rand = NewImage("Rand", bg.transform, UiSprites.RoundedOutline(12, 2f), Rand, true);
        Stretch(rand.rectTransform);

        string beschriftung = kategorie.Anzeigename() + (kategorie.IstPflicht() ? "" : " (optional)");
        TextMeshProUGUI txt = NewText("Text", bg.transform, beschriftung, 18, TextHell, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        Anchor(txt.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(170f, 30f));

        TextMeshProUGUI wert = NewText("Wert", bg.transform, "", 14, TextGedaempft, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
        wert.overflowMode = TextOverflowModes.Ellipsis;
        Anchor(wert.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-56f, 0f), new Vector2(200f, 28f));

        Image box = NewImage("Box", bg.transform, UiSprites.RoundedRect(7), Hex("15181C"), true);
        Anchor(box.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(26f, 26f));
        Image boxRand = NewImage("Rand", box.transform, UiSprites.RoundedOutline(7, 2f), Rand, true);
        Stretch(boxRand.rectTransform);
        Image haken = NewImage("Haken", box.transform, UiSprites.Check(), TextDunkel);
        Stretch(haken.rectTransform, 3f, 3f, 3f, 3f);

        zeilen.Add(new ZeileAnsicht
        {
            kategorie = kategorie,
            rand = rand,
            box = box,
            haken = haken.gameObject,
            text = txt,
            wert = wert
        });

        Klickbar(bg, () =>
        {
            schritt = index;
            AnsichtNeu();
        });
    }

    // ===================================================================
    //  Bauteil-Kacheln
    // ===================================================================

    void BaueKacheln()
    {
        hover = null;
        for (int i = gridContent.childCount - 1; i >= 0; i--)
        {
            Transform c = gridContent.GetChild(i);
            c.SetParent(null);
            Destroy(c.gameObject);
        }
        kacheln.Clear();

        int anzahl = 0;
        foreach (Bauteil b in katalog)
        {
            if (!IstSichtbar(b)) continue;
            ErzeugeKachel(b);
            anzahl++;
        }

        anzahlText.text = anzahl.ToString();
        leerText.SetActive(anzahl == 0);
        scroll.normalizedPosition = new Vector2(0f, 1f);
        AktualisiereKachelZustand();
    }

    bool IstSichtbar(Bauteil b)
    {
        if (gefuehrt) return b.kategorie == Schritte[schritt];
        if (hatFilter && b.kategorie != filter) return false;

        string s = suche == null ? "" : suche.Trim();
        if (s.Length > 0)
        {
            bool imNamen = b.name.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0;
            bool inBeschreibung = !string.IsNullOrEmpty(b.description)
                                  && b.description.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0;
            if (!imNamen && !inBeschreibung) return false;
        }
        return true;
    }

    void ErzeugeKachel(Bauteil b)
    {
        Image bg = NewImage("Kachel_" + b.name, gridContent, UiSprites.RoundedRect(16), KachelFarbe, true, true);
        Image rand = NewImage("Rand", bg.transform, UiSprites.RoundedOutline(16, 2f), Rand, true);
        Stretch(rand.rectTransform);

        Image icon = NewImage("Icon", bg.transform, b.icon != null ? b.icon : UiSprites.Icon(b.kategorie), Akzent);
        icon.preserveAspect = true;
        Anchor(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(52f, 52f));

        TextMeshProUGUI label = NewText("Name", bg.transform, b.name, 16, TextHell, FontStyles.Normal, TextAlignmentOptions.Center);
        label.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(1f, 0f);
        lrt.pivot = new Vector2(0.5f, 0f);
        lrt.offsetMin = new Vector2(10f, 8f);
        lrt.offsetMax = new Vector2(-10f, 52f);

        Image haken = NewImage("Haken", bg.transform, UiSprites.Circle(), Akzent);
        Anchor(haken.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(24f, 24f));
        Image hakenSymbol = NewImage("Symbol", haken.transform, UiSprites.Check(), TextDunkel);
        Stretch(hakenSymbol.rectTransform, 4f, 4f, 4f, 4f);

        Klickbar(bg, () => konfig.Umschalten(b));

        HoverRelay hr = bg.gameObject.AddComponent<HoverRelay>();
        hr.OnHover = ein =>
        {
            hover = ein ? b : null;
            AktualisiereKachelZustand();
            AktualisiereDetails();
        };

        kacheln.Add(new KachelAnsicht { teil = b, hintergrund = bg, rand = rand, haken = haken.gameObject });
    }

    void AktualisiereKachelZustand()
    {
        foreach (KachelAnsicht k in kacheln)
        {
            bool aktiv = konfig.IstGewaehlt(k.teil);
            bool h = hover == k.teil;
            k.hintergrund.color = aktiv ? KachelAktiv : (h ? KachelHover : KachelFarbe);
            k.rand.color = aktiv ? Akzent : (h ? AkzentDunkel : Rand);
            k.haken.SetActive(aktiv);
        }
    }

    // ===================================================================
    //  Aktionen
    // ===================================================================

    void OnSuche(string text)
    {
        suche = text;
        BaueKacheln();
    }

    void FilterGeaendert()
    {
        BaueKacheln();
        AktualisiereChips();
        AktualisiereDetails();
    }

    /// <summary>Klick auf ein Teil an der Drohne: dazugehörige Kategorie in der Liste zeigen.</summary>
    void FokusAuf(BauteilKategorie kategorie)
    {
        if (gefuehrt)
        {
            schritt = Array.IndexOf(Schritte, kategorie);
            AnsichtNeu();
        }
        else
        {
            hatFilter = true;
            filter = kategorie;
            FilterGeaendert();
        }
    }

    void SetGefuehrt(bool wert)
    {
        gefuehrt = wert;
        if (wert) schritt = NaechsterOffenerSchritt();
        AnsichtNeu();
    }

    int NaechsterOffenerSchritt()
    {
        for (int i = 0; i < Schritte.Length; i++)
        {
            if (!konfig.HatKategorie(Schritte[i])) return i;
        }
        return 0;
    }

    void Zurueck()
    {
        if (gefuehrt)
        {
            if (schritt > 0)
            {
                schritt--;
                AnsichtNeu();
            }
            else ZurueckZurSzene();
            return;
        }

        ZurueckZurSzene();
    }

    void ZurueckZurSzene()
    {
        if (!string.IsNullOrEmpty(zurueckSzene) && Application.CanStreamedLevelBeLoaded(zurueckSzene))
            SceneManager.LoadScene(zurueckSzene);
        else
            Toast("Szene '" + zurueckSzene + "' ist nicht in den Build Settings.", Warnung);
    }

    void Weiter()
    {
        if (schritt < Schritte.Length - 1)
        {
            schritt++;
            AnsichtNeu();
        }
        else
        {
            SetGefuehrt(false);
            Toast("Fertig! Vergiss nicht, die Konfiguration zu speichern.", Erfolg);
        }
    }

    void Speichern()
    {
        konfig.Speichern();
        List<string> fehlt = konfig.FehlendePflichtteile();
        if (fehlt.Count == 0) Toast("Konfiguration gespeichert", Erfolg);
        else Toast("Gespeichert - es fehlen noch: " + string.Join(", ", fehlt), Warnung);
    }

    void Toast(string text, Color farbe)
    {
        toastText.text = text;
        toastText.color = farbe;
        toastBis = Time.unscaledTime + 3.5f;
        toastAlpha = -1f;
    }

    void OnKonfigGeaendert()
    {
        AktualisiereKachelZustand();
        AktualisiereCheckliste();
        AktualisiereWeiter();
        AktualisiereDrohne();
        AktualisiereStatistik();
        AktualisiereDetails();
    }

    // ===================================================================
    //  Anzeige aktualisieren
    // ===================================================================

    /// <summary>Alles neu aufbauen, was vom Modus oder vom aktuellen Schritt abhängt.</summary>
    void AnsichtNeu()
    {
        AktualisiereKopf();
        BaueKacheln();
        AktualisiereChips();
        AktualisiereCheckliste();
        AktualisiereWeiter();
        AktualisiereDetails();
    }

    void AktualisiereKopf()
    {
        if (gefuehrt)
        {
            titelText.text = "Geführter Modus";
            untertitelText.text = "Baue deine Drohne Schritt für Schritt auf";
            panelTitel.text = Schritte[schritt].Anzeigename();
            panelUntertitel.text = "Schritt " + (schritt + 1) + " von " + Schritte.Length;
            modusText.text = "Freier Modus";
        }
        else
        {
            titelText.text = "Drohnenwerkstatt";
            untertitelText.text = "Baue deine Drohne aus einzelnen Bauteilen";
            panelTitel.text = "Bauteile";
            panelUntertitel.text = "Wähle Bauteile für deine Drohne";
            modusText.text = "Geführter Modus";
        }

        suchWurzel.SetActive(!gefuehrt);
        chipsRoot.gameObject.SetActive(!gefuehrt);
        checklistRoot.gameObject.SetActive(gefuehrt);
        weiterGo.SetActive(gefuehrt);
    }

    void AktualisiereChips()
    {
        foreach (ChipAnsicht c in chips)
        {
            bool aktiv = c.alle ? !hatFilter : (hatFilter && filter == c.kategorie);
            c.hintergrund.color = aktiv ? KachelAktiv : KachelFarbe;
            c.rand.color = aktiv ? Akzent : Rand;
            c.text.color = aktiv ? Akzent : TextGedaempft;
        }
    }

    void AktualisiereCheckliste()
    {
        fortschrittText.text = konfig.AnzahlGewaehlt + "/" + Schritte.Length;
        foreach (ZeileAnsicht z in zeilen)
        {
            bool fertig = konfig.HatKategorie(z.kategorie);
            bool aktuell = Schritte[schritt] == z.kategorie;
            z.rand.color = aktuell ? Akzent : Rand;
            z.box.color = fertig ? Akzent : Hex("15181C");
            z.haken.SetActive(fertig);
            z.text.color = (aktuell || fertig) ? TextHell : TextGedaempft;
            Bauteil b = konfig.Get(z.kategorie);
            z.wert.text = b != null ? b.name : "";
        }
    }

    void AktualisiereWeiter()
    {
        bool letzter = schritt == Schritte.Length - 1;
        TextMeshProUGUI t = weiterButton.GetComponentInChildren<TextMeshProUGUI>();
        t.text = letzter ? "Fertig" : "Weiter";
        BauteilKategorie k = Schritte[schritt];
        weiterButton.interactable = konfig.HatKategorie(k) || !k.IstPflicht();
    }

    void AktualisiereDetails()
    {
        Bauteil b = hover;
        if (b == null && gefuehrt) b = konfig.Get(Schritte[schritt]);

        if (b == null)
        {
            detailKat.text = gefuehrt ? Schritte[schritt].Anzeigename().ToUpper() : "DETAILS";
            detailName.text = gefuehrt ? "Noch nichts gewählt" : "Bauteil auswählen";
            detailBeschr.text = "Fahre mit der Maus über ein Bauteil für Details. Mit einem Klick baust du es ein, mit einem zweiten Klick wieder aus.";
            detailWerte.text = "";
            return;
        }

        detailKat.text = b.kategorie.Anzeigename().ToUpper();
        detailName.text = b.name;
        detailBeschr.text = b.description;
        detailWerte.text = WerteText(b);
    }

    static string WerteText(Bauteil b)
    {
        var sb = new StringBuilder();
        sb.Append(Mathf.RoundToInt(b.gewichtGramm)).Append(" g");
        switch (b.kategorie)
        {
            case BauteilKategorie.Motoren:
                sb.Append(" je Motor  |  Schub ").Append(Mathf.RoundToInt(b.schubGramm)).Append(" g");
                break;
            case BauteilKategorie.Propeller:
                sb.Append(" je Propeller  |  Schubausbeute ").Append(Mathf.RoundToInt(b.schubFaktor * 100f)).Append(" %");
                break;
            case BauteilKategorie.Akku:
                sb.Append("  |  ").Append(Mathf.RoundToInt(b.kapazitaetMah)).Append(" mAh  |  ")
                  .Append(b.spannungV.ToString("0.0")).Append(" V");
                break;
        }
        return sb.ToString();
    }

    void AktualisiereDrohne()
    {
        bool rahmen = konfig.HatKategorie(BauteilKategorie.Rahmen);
        bool motor = konfig.HatKategorie(BauteilKategorie.Motoren);
        bool prop = konfig.HatKategorie(BauteilKategorie.Propeller);

        // Die Drohne ist als helle Linienzeichnung gehalten. Nur eingebaute Motoren tragen den Akzent.
        rumpf.color = rahmen ? KachelHover : RumpfLeer;
        rumpfRand.color = rahmen ? MitAlpha(Linie, 0.9f) : MitAlpha(Linie, 0.25f);
        foreach (Image arm in armBilder) arm.color = MitAlpha(Linie, rahmen ? 0.8f : 0.15f);
        foreach (Image ring in ringBilder) ring.color = MitAlpha(Linie, prop ? 0.9f : 0.25f);
        foreach (Image m in motorBilder) m.color = motor ? Akzent : MitAlpha(Linie, 0.1f);
        foreach (Image p in propBilder) p.color = MitAlpha(Linie, prop ? 0.95f : 0.15f);
        foreach (var kv in slotBilder) kv.Value.color = MitAlpha(Linie, konfig.HatKategorie(kv.Key) ? 0.95f : 0.25f);
    }

    void AktualisiereStatistik()
    {
        bool leer = konfig.AnzahlGewaehlt == 0;
        statGewicht.text = leer ? "-" : Mathf.RoundToInt(konfig.GesamtgewichtGramm) + " g";

        float schub = konfig.GesamtschubGramm;
        statSchub.text = schub > 0f ? (schub / 1000f).ToString("0.0") + " kg" : "-";

        float verhaeltnis = konfig.SchubGewichtVerhaeltnis;
        statVerhaeltnis.text = verhaeltnis > 0f ? verhaeltnis.ToString("0.0") + " : 1" : "-";
        statVerhaeltnis.color = (verhaeltnis > 0f && verhaeltnis < 1f) ? Fehler : TextHell;

        float minuten = konfig.GeschaetzteFlugzeitMinuten;
        statFlugzeit.text = minuten > 0f ? "ca. " + Mathf.RoundToInt(minuten) + " min" : "-";
    }

    // ===================================================================
    //  UI-Hilfsfunktionen
    // ===================================================================

    internal static Color Hex(string hex)
    {
        Color c;
        ColorUtility.TryParseHtmlString("#" + hex, out c);
        return c;
    }

    internal static Color MitAlpha(Color c, float alpha)
    {
        return new Color(c.r, c.g, c.b, alpha);
    }

    internal static void Stretch(RectTransform rt, float links = 0f, float unten = 0f, float rechts = 0f, float oben = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(links, unten);
        rt.offsetMax = new Vector2(-rechts, -oben);
    }

    internal static void Anchor(RectTransform rt, Vector2 anker, Vector2 pivot, Vector2 position, Vector2 groesse)
    {
        rt.anchorMin = anker;
        rt.anchorMax = anker;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = groesse;
    }

    static LayoutElement Elem(GameObject go, float breite, float hoehe, float flexibleHoehe)
    {
        LayoutElement le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        if (breite >= 0f) le.preferredWidth = breite;
        if (hoehe >= 0f) le.preferredHeight = hoehe;
        if (flexibleHoehe >= 0f) le.flexibleHeight = flexibleHoehe;
        return le;
    }

    internal static RectTransform NewRect(string objName, Transform parent)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.layer = 5;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    internal static Image NewImage(string objName, Transform parent, Sprite sprite, Color farbe, bool sliced = false, bool raycast = false)
    {
        RectTransform rt = NewRect(objName, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = farbe;
        img.raycastTarget = raycast;
        if (sprite != null && sliced) img.type = Image.Type.Sliced;
        return img;
    }

    internal static TextMeshProUGUI NewText(string objName, Transform parent, string text, float groesse, Color farbe,
        FontStyles stil, TextAlignmentOptions ausrichtung)
    {
        RectTransform rt = NewRect(objName, parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = groesse;
        t.color = farbe;
        t.fontStyle = stil;
        t.alignment = ausrichtung;
        t.raycastTarget = false;
        if (groesse >= 30f) t.characterSpacing = -1f; // große Überschriften etwas enger setzen
        TMP_FontAsset schrift = Schrift();
        if (schrift != null) t.font = schrift;
        return t;
    }

    static TMP_FontAsset schriftAsset;
    static bool schriftGeladen;

    /// <summary>
    /// Eigene Schrift: Lege ein TMP-Font-Asset unter Assets/Resources/Fonts/UI ab,
    /// dann benutzen Werkstatt und Startscreen automatisch diese Schrift.
    /// </summary>
    static TMP_FontAsset Schrift()
    {
        if (!schriftGeladen)
        {
            schriftAsset = Resources.Load<TMP_FontAsset>("Fonts/UI");
            schriftGeladen = true;
        }
        return schriftAsset;
    }

    internal static Button Klickbar(Graphic g, UnityEngine.Events.UnityAction aktion)
    {
        Button btn = g.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = g;
        Navigation nav = new Navigation();
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        btn.onClick.AddListener(aktion);
        return btn;
    }

    static Button NewButton(string objName, Transform parent, string beschriftung, bool gefuellt, Sprite icon)
    {
        Image bg = NewImage(objName, parent, UiSprites.RoundedRect(14), Color.white, true, true);

        Button btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        Navigation nav = new Navigation();
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        Color normal = gefuellt ? Akzent : KachelFarbe;
        ColorBlock cb = ColorBlock.defaultColorBlock;
        cb.normalColor = normal;
        cb.highlightedColor = gefuellt ? Hex("D4BA8A") : KachelHover;
        cb.pressedColor = gefuellt ? AkzentDunkel : Hex("1A1D22");
        cb.selectedColor = normal;
        cb.disabledColor = MitAlpha(normal, 0.4f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        if (!gefuellt)
        {
            Image rand = NewImage("Rand", bg.transform, UiSprites.RoundedOutline(14, 2f), Rand, true);
            Stretch(rand.rectTransform);
        }

        float links = 8f;
        if (icon != null)
        {
            Image ico = NewImage("Icon", bg.transform, icon, TextHell);
            Anchor(ico.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(22f, 22f));
            links = 36f;
        }

        TextMeshProUGUI txt = NewText("Beschriftung", bg.transform, beschriftung, 20,
            gefuellt ? TextDunkel : TextHell, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(txt.rectTransform, links, 0f, 8f, 0f);
        return btn;
    }
}
