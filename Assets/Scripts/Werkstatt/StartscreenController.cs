using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using W = WerkstattController;

/// <summary>
/// Der Startscreen: Hier wählst du, wie du deine Drohne konfigurieren willst
/// (Geführter Modus oder Freier Modus). Danach wird die Szene "Werkstatt" geladen.
///
/// Wie bei der Werkstatt baut sich die Oberfläche beim Start selbst auf. Das Script wird
/// automatisch erzeugt, sobald die Szene "Startscreen" läuft.
/// </summary>
public class StartscreenController : MonoBehaviour
{
    [Tooltip("Szene, die nach der Moduswahl geladen wird (muss in den Build Settings stehen)")]
    public string werkstattSzene = "Werkstatt";

    static readonly Color Hintergrund = W.Hex("0A0F1E");
    static readonly Color KachelFarbe = W.Hex("141E38");
    static readonly Color KachelHover = W.Hex("19264A");
    static readonly Color KachelAktiv = W.Hex("0F3045");
    static readonly Color Rand = W.Hex("27365A");
    static readonly Color Akzent = W.Hex("22D3EE");
    static readonly Color AkzentDunkel = W.Hex("0E7490");
    static readonly Color TextHell = W.Hex("E8EEFB");
    static readonly Color TextGedaempft = W.Hex("8E9BBA");
    static readonly Color Warnung = W.Hex("FBBF24");

    static readonly Vector2 Mitte = new Vector2(0.5f, 0.5f);

    RectTransform root;
    TextMeshProUGUI hinweis;
    readonly List<RectTransform> propellerListe = new List<RectTransform>();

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
        if (szene.name != "Startscreen") return;
        if (FindFirstObjectByType<StartscreenController>() != null) return;
        new GameObject("StartscreenController").AddComponent<StartscreenController>();
    }

    // ---------- Unity ----------

    void Start()
    {
        BaueOberflaeche();
    }

    void Update()
    {
        // Die kleinen Propeller drehen sich langsam
        for (int i = 0; i < propellerListe.Count; i++)
        {
            float richtung = (i % 2 == 0) ? -1f : 1f;
            propellerListe[i].localRotation = Quaternion.Euler(0f, 0f, richtung * ((Time.unscaledTime * 90f) % 360f));
        }
    }

    // ---------- Oberfläche ----------

    void BaueOberflaeche()
    {
        var cgo = new GameObject("StartscreenCanvas", typeof(RectTransform), typeof(Canvas),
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

        Image bg = W.NewImage("Hintergrund", root, null, Hintergrund);
        W.Stretch(bg.rectTransform);

        Image glow = W.NewImage("Glow", root, UiSprites.Glow(), W.MitAlpha(Akzent, 0.14f));
        W.Anchor(glow.rectTransform, Mitte, Mitte, new Vector2(0f, 80f), new Vector2(1700f, 1200f));

        Image raster = W.NewImage("Raster", root, UiSprites.Raster(), W.MitAlpha(Akzent, 0.05f));
        raster.type = Image.Type.Tiled;
        W.Stretch(raster.rectTransform);

        BaueDrohne();

        TextMeshProUGUI titel = W.NewText("Titel", root, "Drohnenwerkstatt", 68, TextHell,
            FontStyles.Bold, TextAlignmentOptions.Center);
        W.Anchor(titel.rectTransform, Mitte, Mitte, new Vector2(0f, 82f), new Vector2(1200f, 90f));

        TextMeshProUGUI untertitel = W.NewText("Untertitel", root, "Wie möchtest du deine Drohne konfigurieren?", 24,
            TextGedaempft, FontStyles.Normal, TextAlignmentOptions.Center);
        W.Anchor(untertitel.rectTransform, Mitte, Mitte, new Vector2(0f, 22f), new Vector2(1200f, 36f));

        ErzeugeKarte(-300f, "Geführter Modus",
            "Schritt für Schritt zur eigenen Drohne: Die Bauteile erscheinen nacheinander und du wählst bei jedem das passende aus.",
            UiSprites.Kompass(), true);
        ErzeugeKarte(300f, "Freier Modus",
            "Alle Bauteile frei wählen und die Drohne nach deinen Vorstellungen zusammenbauen.",
            UiSprites.Regler(), false);

        hinweis = W.NewText("Hinweis", root, "", 20, Warnung, FontStyles.Bold, TextAlignmentOptions.Center);
        W.Anchor(hinweis.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1400f, 34f));
    }

    void BaueDrohne()
    {
        RectTransform rig = W.NewRect("Drohne", root);
        W.Anchor(rig, Mitte, Mitte, new Vector2(0f, 290f), new Vector2(280f, 280f));

        float d = 58f;
        Vector2[] pos =
        {
            new Vector2(-d, d), new Vector2(d, d), new Vector2(-d, -d), new Vector2(d, -d)
        };

        // Arme
        for (int i = 0; i < pos.Length; i++)
        {
            Image arm = W.NewImage("Arm" + i, rig, UiSprites.RoundedRect(2), AkzentDunkel, true);
            RectTransform art = arm.rectTransform;
            W.Anchor(art, Mitte, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(pos[i].magnitude - 44f, 5f));
            art.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(pos[i].y, pos[i].x) * Mathf.Rad2Deg);
        }

        // Rumpf mit Punkt in der Mitte
        Image rumpf = W.NewImage("Rumpf", rig, UiSprites.RoundedRect(14), KachelAktiv, true);
        W.Anchor(rumpf.rectTransform, Mitte, Mitte, Vector2.zero, new Vector2(56f, 56f));
        rumpf.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image rumpfRand = W.NewImage("Rand", rumpf.transform, UiSprites.RoundedOutline(14, 2.5f), Akzent, true);
        W.Stretch(rumpfRand.rectTransform);
        Image punkt = W.NewImage("Punkt", rig, UiSprites.Circle(), Akzent);
        W.Anchor(punkt.rectTransform, Mitte, Mitte, Vector2.zero, new Vector2(14f, 14f));

        // Rotoren
        Sprite propSprite = UiSprites.Icon(BauteilKategorie.Propeller);
        for (int i = 0; i < pos.Length; i++)
        {
            RectTransform rotor = W.NewRect("Rotor" + i, rig);
            W.Anchor(rotor, Mitte, Mitte, pos[i], new Vector2(100f, 100f));

            Image ring = W.NewImage("Ring", rotor, UiSprites.Ring(3f), Akzent);
            W.Stretch(ring.rectTransform);

            Image prop = W.NewImage("Propeller", rotor, propSprite, Akzent);
            W.Anchor(prop.rectTransform, Mitte, Mitte, Vector2.zero, new Vector2(78f, 78f));
            prop.preserveAspect = true;
            propellerListe.Add(prop.rectTransform);
        }
    }

    void ErzeugeKarte(float x, string titel, string beschreibung, Sprite icon, bool gefuehrt)
    {
        Image karte = W.NewImage("Karte_" + titel, root, UiSprites.RoundedRect(22), KachelFarbe, true, true);
        W.Anchor(karte.rectTransform, Mitte, Mitte, new Vector2(x, -150f), new Vector2(560f, 250f));

        Image rand = W.NewImage("Rand", karte.transform, UiSprites.RoundedOutline(22, 2f), Rand, true);
        W.Stretch(rand.rectTransform);

        Image iconBox = W.NewImage("IconBox", karte.transform, UiSprites.RoundedRect(16), W.MitAlpha(Akzent, 0.15f), true);
        W.Anchor(iconBox.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(64f, 64f));
        Image ico = W.NewImage("Icon", iconBox.transform, icon, Akzent);
        W.Anchor(ico.rectTransform, Mitte, Mitte, Vector2.zero, new Vector2(38f, 38f));

        TextMeshProUGUI t = W.NewText("Titel", karte.transform, titel, 30, TextHell, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        W.Anchor(t.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -116f), new Vector2(500f, 40f));

        TextMeshProUGUI b = W.NewText("Beschreibung", karte.transform, beschreibung, 19, TextGedaempft, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        W.Anchor(b.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -164f), new Vector2(500f, 72f));

        W.Klickbar(karte, () => Starte(gefuehrt));

        HoverRelay hr = karte.gameObject.AddComponent<HoverRelay>();
        hr.OnHover = ein =>
        {
            karte.color = ein ? KachelHover : KachelFarbe;
            rand.color = ein ? Akzent : Rand;
        };
    }

    void Starte(bool gefuehrt)
    {
        if (!Application.CanStreamedLevelBeLoaded(werkstattSzene))
        {
            hinweis.text = "Die Szene '" + werkstattSzene + "' ist nicht in den Build Settings.";
            return;
        }
        WerkstattModus.GefuehrtStarten = gefuehrt;
        SceneManager.LoadScene(werkstattSzene);
    }
}
