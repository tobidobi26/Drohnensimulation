using UnityEngine;

public enum Wetterlage { Klar, Nebelschicht, Regen, Schneefall }
public enum Tageszeit { Morgen, Mittag, Daemmerung }

/// <summary>
/// Wetter mit Nebel-/Wolkenschicht (Inversionswetterlage, typisch für Alpentäler im Herbst):
///  - unterhalb der Schicht: trüb und dunstig, begrenzte Sichtweite, gedämpftes Licht
///  - in der Schicht: dichter Nebel, nur wenige Meter Sicht – Flug nach Instrumenten/Gedächtnis
///  - oberhalb der Schicht: klare Sicht und Sonne, unten ein "Nebelmeer"
///
/// Die Sichtweite wird jedes Frame aus der Höhe der Kamera berechnet und als Unity-Fog gesetzt.
/// Die sichtbaren Wolkenebenen (Kinder dieses Objekts) werden langsam mit dem Wind verschoben.
/// </summary>
public class WetterNebel : MonoBehaviour
{
    [Header("Auswahl")]
    public Wetterlage wetterlage = Wetterlage.Nebelschicht;
    public Tageszeit tageszeit = Tageszeit.Mittag;

    [Header("Höhen (m ü. NN)")]
    [Tooltip("Meereshöhe, die y = 0 entspricht")]
    public float meereshoeheNull = 950f;
    public float nebelUntergrenze = 1400f;
    public float nebelObergrenze = 1600f;
    [Tooltip("Übergangsbereich am Rand der Schicht (m)")]
    public float uebergang = 40f;

    [Header("Sichtweite (m)")]
    public float sichtweiteUnten = 900f;
    public float sichtweiteImNebel = 45f;
    public float sichtweiteOben = 6000f;

    [Header("Farben")]
    public Color nebelFarbeUnten = new Color(0.56f, 0.60f, 0.63f);
    public Color nebelFarbeInnen = new Color(0.78f, 0.80f, 0.82f);
    public Color nebelFarbeOben = new Color(0.68f, 0.77f, 0.88f);

    [Header("Licht")]
    public Light sonne;
    public float sonneUnten = 0.45f;
    public float sonneOben = 1.3f;

    [Header("Wind (verschiebt die Wolkentextur)")]
    public Vector2 wind = new Vector2(0.004f, 0.0015f);
    public Renderer[] wolkenEbenen;

    [Tooltip("Optional: Kamera, nach deren Höhe sich das Wetter richtet (sonst Camera.main)")]
    public Camera kamera;

    [Header("Niederschlag (folgt der Kamera)")]
    public ParticleSystem regen;
    public ParticleSystem schnee;
    [Tooltip("Lichter, die in der Dämmerung eingeschaltet werden")]
    public Light[] nachtlichter;

    /// <summary>0 = klar, 1 = mitten im Nebel – kann z. B. für ein HUD ausgelesen werden.</summary>
    public float NebelAnteil { get; private set; }
    public float AktuelleSichtweite { get; private set; }

    bool schichtAktiv = true;
    float helligkeit = 1f;                       // Tageszeit: 1 = Mittag
    Color tagesfarbe = Color.white;              // färbt Dunst und Wolken
    Material himmel;

    void OnEnable()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
    }

    void OnDestroy()
    {
        if (himmel != null) Destroy(himmel);
    }

    /// <summary>Stellt Wetterlage und Tageszeit um (nur im Spiel; die Szene selbst bleibt unverändert).</summary>
    public void Einstellen(Wetterlage lage, Tageszeit zeit)
    {
        wetterlage = lage;
        tageszeit = zeit;
        schichtAktiv = lage != Wetterlage.Klar;
        switch (lage)
        {
            case Wetterlage.Klar: sichtweiteUnten = sichtweiteOben = 6000f; break;
            case Wetterlage.Regen:
                nebelUntergrenze = 2080f; nebelObergrenze = 2280f; sichtweiteUnten = 1300f; sonneUnten = 0.6f; break;
            case Wetterlage.Schneefall:
                nebelUntergrenze = 2080f; nebelObergrenze = 2280f; sichtweiteUnten = 420f; sonneUnten = 0.5f;
                nebelFarbeUnten = new Color(0.72f, 0.75f, 0.79f); break;
        }

        if (sonne != null)
        {
            (Vector3 winkel, Color farbe, float hell, Color dunst) = zeit switch
            {
                Tageszeit.Morgen => (new Vector3(16f, 70f, 0f), new Color(1f, 0.84f, 0.66f), 0.8f, new Color(1f, 0.93f, 0.86f)),
                Tageszeit.Daemmerung => (new Vector3(5f, -75f, 0f), new Color(1f, 0.58f, 0.36f), 0.5f, new Color(0.82f, 0.80f, 1f)),
                _ => (sonne.transform.eulerAngles, sonne.color, 1f, Color.white)
            };
            sonne.transform.rotation = Quaternion.Euler(winkel);
            sonne.color = farbe;
            helligkeit = hell;
            tagesfarbe = dunst * hell;
            tagesfarbe.a = 1f;
            RenderSettings.sun = sonne;
        }

        if (RenderSettings.skybox != null)
        {
            if (himmel == null) himmel = new Material(RenderSettings.skybox);
            if (himmel.HasProperty("_Exposure")) himmel.SetFloat("_Exposure", 1.2f * Mathf.Lerp(0.45f, 1f, helligkeit));
            if (himmel.HasProperty("_GroundColor")) himmel.SetColor("_GroundColor", nebelFarbeOben * tagesfarbe);
            RenderSettings.skybox = himmel;
        }

        float hoehe = Mathf.Max(1, (wolkenEbenen?.Length ?? 1) - 1);
        for (int i = 0; wolkenEbenen != null && i < wolkenEbenen.Length; i++)
        {
            if (wolkenEbenen[i] == null) continue;
            wolkenEbenen[i].enabled = schichtAktiv;
            Vector3 p = wolkenEbenen[i].transform.position;
            p.y = Mathf.Lerp(nebelUntergrenze, nebelObergrenze, i / hoehe) - meereshoeheNull;
            wolkenEbenen[i].transform.position = p;
            Color c = wolkenEbenen[i].material.color * tagesfarbe;
            c.a = wolkenEbenen[i].material.color.a;
            wolkenEbenen[i].material.color = c;
        }
        Schalte(regen, lage == Wetterlage.Regen);
        Schalte(schnee, lage == Wetterlage.Schneefall);
        if (nachtlichter != null)
            foreach (Light l in nachtlichter) if (l != null) l.enabled = zeit == Tageszeit.Daemmerung;

        Camera cam = kamera != null ? kamera : Camera.main;
        if (cam != null) Anwenden(cam);
        DynamicGI.UpdateEnvironment();
    }

    static void Schalte(ParticleSystem ps, bool an)
    {
        if (ps == null) return;
        ps.gameObject.SetActive(an);
        if (an) ps.Play();
    }

    void Update()
    {
        Camera cam = kamera != null ? kamera : Camera.main;
        if (cam == null) return;
        Anwenden(cam);
        if (regen != null && regen.gameObject.activeSelf) regen.transform.position = cam.transform.position + Vector3.up * 14f + cam.transform.forward * 8f;
        if (schnee != null && schnee.gameObject.activeSelf) schnee.transform.position = cam.transform.position + Vector3.up * 9f + cam.transform.forward * 8f;
    }

    /// <summary>Setzt Nebel, Licht und Wolkenbewegung passend zur Höhe der Kamera.</summary>
    public void Anwenden(Camera cam)
    {
        float nn = meereshoeheNull + cam.transform.position.y;

        float rein = Mathf.InverseLerp(nebelUntergrenze - uebergang, nebelUntergrenze + uebergang, nn);
        float raus = Mathf.InverseLerp(nebelObergrenze - uebergang, nebelObergrenze + uebergang, nn);
        NebelAnteil = Mathf.SmoothStep(0f, 1f, rein) * (1f - Mathf.SmoothStep(0f, 1f, raus));
        float obenAnteil = Mathf.SmoothStep(0f, 1f, raus);
        if (!schichtAktiv) { NebelAnteil = 0f; obenAnteil = 1f; }

        // Sichtweite logarithmisch mischen, damit der Übergang in den Nebel natürlich wirkt
        float klar = Mathf.Lerp(Mathf.Log(sichtweiteUnten), Mathf.Log(sichtweiteOben), obenAnteil);
        AktuelleSichtweite = Mathf.Exp(Mathf.Lerp(klar, Mathf.Log(sichtweiteImNebel), NebelAnteil));
        RenderSettings.fogDensity = 3.912f / AktuelleSichtweite; // exp. Nebel: bei dieser Distanz 2 % Restsicht

        Color klarFarbe = Color.Lerp(nebelFarbeUnten, nebelFarbeOben, obenAnteil);
        Color farbe = Color.Lerp(klarFarbe, nebelFarbeInnen, NebelAnteil) * tagesfarbe;
        farbe.a = 1f;
        RenderSettings.fogColor = farbe;
        // unter und in der Wolkendecke ist der Himmel grau verhangen, darüber sieht man ihn
        bool verhangen = schichtAktiv && obenAnteil < 0.5f;
        cam.clearFlags = verhangen ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
        cam.backgroundColor = farbe;

        if (sonne != null)
            sonne.intensity = Mathf.Lerp(sonneUnten, sonneOben, obenAnteil) * (1f - 0.5f * NebelAnteil) * helligkeit;
        RenderSettings.ambientIntensity = 1.2f * Mathf.Lerp(0.6f, 1f, helligkeit);

        if (wolkenEbenen != null)
        {
            if (startVersatz == null || startVersatz.Length != wolkenEbenen.Length)
            {
                startVersatz = new Vector2[wolkenEbenen.Length];
                for (int i = 0; i < wolkenEbenen.Length; i++)
                    if (wolkenEbenen[i] != null) startVersatz[i] = Versatz(wolkenEbenen[i].material);
            }
            for (int i = 0; i < wolkenEbenen.Length; i++)
            {
                if (wolkenEbenen[i] == null) continue;
                Material m = wolkenEbenen[i].material;
                Vector2 o = startVersatz[i] + wind * Time.time * (1f + i * 0.15f);
                if (m.HasProperty("_BaseMap")) m.SetTextureOffset("_BaseMap", o);
                else m.mainTextureOffset = o;
            }
        }
    }

    private Vector2[] startVersatz;

    private static Vector2 Versatz(Material m) =>
        m.HasProperty("_BaseMap") ? m.GetTextureOffset("_BaseMap") : m.mainTextureOffset;
}
