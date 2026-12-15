using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Ein wählbarer Übungsflug: Bedingungen und Besonderheiten.</summary>
[Serializable]
public class Trainingsauftrag
{
    public string name;
    [TextArea] public string beschreibung;
    public Wetterlage wetter;
    public Tageszeit tageszeit;
    public Jahreszeit jahreszeit;
    [Tooltip("Unterwegs wird eine Notlandung verlangt")]
    public bool notfall;
}

/// <summary>
/// Auftragsauswahl, Flugregeln und Auswertung. Beobachtet die Drohne nur – die Steuerung
/// (<see cref="DroneController"/>) wird nicht verändert.
///
/// Regeln: Kollisionen vermeiden, Flugverbotszonen meiden, Abstand zu Personen halten,
/// Funkverbindung nicht verlieren, im Notfall rechtzeitig auf einem Notlandeplatz aufsetzen.
/// Taste M öffnet die Auswahl jederzeit.
/// </summary>
public class Trainingsleiter : MonoBehaviour
{
    [Header("Aufträge")]
    public Trainingsauftrag[] auftraege;
    public int vorauswahl = 1;
    [Tooltip("Aus = direkt mit der Vorauswahl starten")]
    public bool menueBeimStart = true;

    [Header("Szene")]
    public WetterNebel wetter;
    public Jahreszeiten jahreszeiten;
    public Terrain terrain;
    public Transform start, ziel;
    public Transform sendemast;
    public Transform[] notlandeplaetze;
    public float meereshoeheNull = 950f;

    [Header("Regeln")]
    public float mindestabstandPersonen = 30f;
    public float notfallFrist = 120f;

    public enum Phase { Auswahl, Flug, Ergebnis }
    public Phase AktuellePhase { get; private set; } = Phase.Auswahl;
    public int Kollisionen { get; private set; }
    public int Zonenverstoesse { get; private set; }
    public int Abstandsverstoesse { get; private set; }
    public float ZeitOhneSignal { get; private set; }
    public float Flugzeit { get; private set; }
    public float Flugstrecke { get; private set; }
    public float Landeabweichung { get; private set; }
    public bool Signal { get; private set; } = true;
    public int Punkte { get; private set; }

    static Trainingsauftrag naechster; // überlebt das Neuladen der Szene

    Trainingsauftrag auftrag;
    Rigidbody drohne;
    Collider[] drohnenCollider;
    Flugverbotszone[] zonen;
    Wanderer[] wanderer;
    Vector3 letztePosition;
    bool unterwegs, inZone, zuNah, notfallAktiv, notfallVorbei, notfallGeschafft;
    float notfallRest, notfallAbstand, stillSeit, letzteKollision = -10f, naechstePruefung;
    string hinweis = "";
    GUIStyle titel, text, knopf, warnung, kasten;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Zuruecksetzen() => naechster = null;

    void Start()
    {
        var dc = FindFirstObjectByType<DroneController>();
        if (dc != null)
        {
            drohne = dc.GetComponent<Rigidbody>();
            drohnenCollider = dc.GetComponentsInChildren<Collider>();
            dc.gameObject.AddComponent<KollisionsMelder>().leiter = this;
        }
        zonen = FindObjectsByType<Flugverbotszone>(FindObjectsSortMode.None);
        wanderer = FindObjectsByType<Wanderer>(FindObjectsSortMode.None);

        if (naechster != null) { var a = naechster; naechster = null; Starte(a); }
        else if (auftraege.Length > 0 && !menueBeimStart) Starte(auftraege[Mathf.Clamp(vorauswahl, 0, auftraege.Length - 1)]);
        else Time.timeScale = 0f;
    }

    void OnDestroy() => Time.timeScale = 1f;

    /// <summary>Beginnt einen Auftrag. Läuft schon einer, wird die Szene dafür neu geladen.</summary>
    public void Starte(Trainingsauftrag a)
    {
        Time.timeScale = 1f;
        if (auftrag != null)
        {
            naechster = a;
            SceneManager.LoadScene(gameObject.scene.name);
            return;
        }
        auftrag = a;
        if (jahreszeiten != null) jahreszeiten.Einstellen(a.jahreszeit);
        if (wetter != null) wetter.Einstellen(a.wetter, a.tageszeit);
        if (drohne != null) letztePosition = drohne.position;
        if (start != null && ziel != null) notfallAbstand = Vector3.Distance(start.position, ziel.position) * UnityEngine.Random.Range(0.45f, 0.65f);
        AktuellePhase = Phase.Flug;
        Debug.Log($"Auftrag gestartet: {a.name} ({a.wetter}, {a.tageszeit}, {a.jahreszeit}{(a.notfall ? ", Notfall" : "")})");
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.M) && auftrag != null && AktuellePhase != Phase.Ergebnis)
        {
            bool oeffnen = AktuellePhase == Phase.Flug;
            AktuellePhase = oeffnen ? Phase.Auswahl : Phase.Flug;
            Time.timeScale = oeffnen ? 0f : 1f;
        }
        if (AktuellePhase != Phase.Flug || drohne == null) return;

        Vector3 p = drohne.position;
        if (!unterwegs && start != null && Vector3.Distance(p, start.position) > 5f) unterwegs = true;
        if (!unterwegs) { letztePosition = p; return; }
        Flugzeit += Time.deltaTime;
        Flugstrecke += Vector3.Distance(p, letztePosition);
        letztePosition = p;

        if (Time.time >= naechstePruefung) { naechstePruefung = Time.time + 0.2f; PruefeRegeln(p); }
        if (!Signal) ZeitOhneSignal += Time.deltaTime;
        PruefeLandung(p);
    }

    void PruefeRegeln(Vector3 p)
    {
        hinweis = "";
        bool drin = false;
        foreach (Flugverbotszone z in zonen)
        {
            if (z.Enthaelt(p)) { drin = true; hinweis = $"FLUGVERBOTSZONE: {z.bezeichnung} – sofort verlassen!"; }
            else if (p.y < z.transform.position.y + z.hoehe && z.AbstandZumRand(p) < 80f)
                hinweis = $"Achtung, Flugverbotszone in {z.AbstandZumRand(p):0} m: {z.bezeichnung}";
        }
        if (drin && !inZone) Zonenverstoesse++;
        inZone = drin;

        bool nah = false;
        foreach (Wanderer w in wanderer)
            if (Vector3.Distance(w.transform.position, p) < mindestabstandPersonen) nah = true;
        if (nah) hinweis = $"Zu nah an Personen – mindestens {mindestabstandPersonen:0} m Abstand halten!";
        if (nah && !zuNah) Abstandsverstoesse++;
        zuNah = nah;

        // Funk: Sichtverbindung zum Piloten am Start oder zur Relaisstation am Sendemast
        Signal = (start != null && FreieSicht(start.position + Vector3.up * 3f, p)) ||
                 (sendemast != null && FreieSicht(sendemast.position + Vector3.up * 20f, p));
    }

    /// <summary>Liegt kein Gelände zwischen den beiden Punkten?</summary>
    public bool FreieSicht(Vector3 a, Vector3 b)
    {
        if (terrain == null) return true;
        int n = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / 15f), 4, 150);
        for (int i = 1; i < n; i++)
        {
            Vector3 q = Vector3.Lerp(a, b, i / (float)n);
            if (terrain.SampleHeight(q) + terrain.transform.position.y > q.y) return false;
        }
        return true;
    }

    void PruefeLandung(Vector3 p)
    {
        if (auftrag.notfall && !notfallAktiv && !notfallVorbei && start != null && Vector3.Distance(p, start.position) > notfallAbstand)
        {
            notfallAktiv = true;
            notfallRest = notfallFrist;
        }
        if (notfallAktiv)
        {
            notfallRest -= Time.deltaTime;
            if (notfallRest <= 0f) { notfallAktiv = false; notfallVorbei = true; }
        }

        stillSeit = drohne.linearVelocity.magnitude < 0.4f ? stillSeit + Time.deltaTime : 0f;
        if (stillSeit < 1.5f) return;
        if (notfallAktiv)
            foreach (Transform t in notlandeplaetze)
                if (Aufgesetzt(t, 5f)) { notfallAktiv = false; notfallVorbei = notfallGeschafft = true; return; }
        if (ziel != null && Aufgesetzt(ziel, 3.5f)) Beende();
    }

    bool Aufgesetzt(Transform platz, float radius)
    {
        Vector3 p = drohne.position;
        if (new Vector2(p.x - platz.position.x, p.z - platz.position.z).magnitude > radius) return false;
        float unten = float.MaxValue;
        foreach (Collider c in drohnenCollider) if (c != null && c.enabled && !c.isTrigger) unten = Mathf.Min(unten, c.bounds.min.y);
        return unten - (platz.position.y + 0.3f) < 0.35f; // Oberkante der Landeplatte
    }

    public void MeldeKollision(Collision c)
    {
        if (AktuellePhase != Phase.Flug || !unterwegs || Time.time - letzteKollision < 1f) return;
        // Aufsetzen auf einer Landefläche ist keine Kollision
        if (c.collider.name.StartsWith("Landeplatz")) return;
        letzteKollision = Time.time;
        Kollisionen++;
    }

    void Beende()
    {
        Vector3 d = drohne.position - ziel.position;
        Landeabweichung = new Vector2(d.x, d.z).magnitude;
        float abzug = Kollisionen * 10f + Zonenverstoesse * 15f + Abstandsverstoesse * 10f +
                      Mathf.Min(10f, ZeitOhneSignal * 0.5f) + Mathf.Max(0f, Landeabweichung - 0.5f) * 5f;
        if (auftrag.notfall && !notfallGeschafft) abzug += 25f;
        Punkte = Mathf.Max(0, Mathf.RoundToInt(100f - abzug));
        AktuellePhase = Phase.Ergebnis;
        Time.timeScale = 0f;
        Debug.Log($"Ergebnis {auftrag.name}: {Punkte} Punkte, Zeit {Flugzeit:0} s, {Kollisionen} Kollisionen, {Zonenverstoesse} Zonenverstöße, " +
                  $"{Abstandsverstoesse} Abstandsverstöße, {ZeitOhneSignal:0} s ohne Signal, Landung {Landeabweichung:0.0} m neben der Mitte");
    }

    // ---------------------------------------------------------------- Anzeige

    void OnGUI()
    {
        if (titel == null)
        {
            titel = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            text = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, normal = { textColor = Color.white } };
            knopf = new GUIStyle(GUI.skin.button) { fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 14, 8, 8), wordWrap = true };
            warnung = new GUIStyle(text) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 0.75f, 0.2f) } };
            var grau = new Texture2D(1, 1);
            grau.SetPixel(0, 0, new Color(0.05f, 0.08f, 0.1f, 0.82f));
            grau.Apply();
            kasten = new GUIStyle(GUI.skin.box) { normal = { background = grau }, padding = new RectOffset(22, 22, 18, 18) };
        }
        // auf jeder Auflösung gleich groß
        float s = Screen.height / 1080f * 1.25f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float b = Screen.width / s, h = Screen.height / s;
        if (AktuellePhase == Phase.Auswahl) ZeigeAuswahl(b, h);
        else if (AktuellePhase == Phase.Ergebnis) ZeigeErgebnis(b, h);
        else ZeigeFlug(b, h);
    }

    void ZeigeAuswahl(float b, float h)
    {
        float hoch = 130f + auftraege.Length * 78f;
        GUILayout.BeginArea(new Rect((b - 620f) / 2f, (h - hoch) / 2f, 620f, hoch), kasten);
        GUILayout.Label("Trainingsauftrag wählen", titel);
        GUILayout.Space(6f);
        foreach (Trainingsauftrag a in auftraege)
            if (GUILayout.Button($"<b>{a.name}</b>\n{a.beschreibung}", new GUIStyle(knopf) { richText = true }, GUILayout.Height(70f))) Starte(a);
        GUILayout.Label("Taste M öffnet diese Auswahl während des Flugs.", text);
        GUILayout.EndArea();
    }

    void ZeigeFlug(float b, float h)
    {
        if (drohne == null || ziel == null) return;
        Vector3 p = drohne.position;
        GUILayout.BeginArea(new Rect(16f, 16f, 290f, 132f), kasten);
        GUILayout.Label($"<b>{auftrag.name}</b>", new GUIStyle(text) { richText = true });
        GUILayout.Label($"Ziel {Vector3.Distance(p, ziel.position):0} m   Höhe {meereshoeheNull + p.y:0} m ü. NN", text);
        GUILayout.Label($"Zeit {(int)Flugzeit / 60}:{(int)Flugzeit % 60:00}   Funk {(Signal ? "gut" : "KEIN SIGNAL")}", text);
        GUILayout.EndArea();

        string meldung = !Signal ? "Funkverbindung verloren – Sichtverbindung wiederherstellen!" : hinweis;
        if (notfallAktiv)
        {
            float d = float.MaxValue;
            Transform n = null;
            foreach (Transform t in notlandeplaetze) if (Vector3.Distance(t.position, p) < d) { d = Vector3.Distance(t.position, p); n = t; }
            string wo = n == null ? "" : $" {d:0} m, {Richtung(n.position - p)}, {n.position.y - p.y:+0;-0} m Höhe";
            meldung = $"NOTFALL: Auf einem Notlandeplatz (orange) aufsetzen! Noch {notfallRest:0} s\nNächster Platz:{wo}" +
                      (meldung == "" ? "" : "\n" + meldung);
        }
        else if (notfallGeschafft && stillSeit > 0f && meldung == "") meldung = "Notlandung geschafft – weiter zur Hütte.";
        if (meldung == "") return;
        GUI.Box(new Rect(b / 2f - 360f, 20f, 720f, notfallAktiv ? 104f : 46f), GUIContent.none, kasten);
        GUI.Label(new Rect(b / 2f - 360f, 20f, 720f, notfallAktiv ? 104f : 46f), meldung, warnung);
    }

    string Richtung(Vector3 d)
    {
        float w = Vector3.SignedAngle(Vector3.ProjectOnPlane(drohne.transform.forward, Vector3.up), new Vector3(d.x, 0f, d.z), Vector3.up);
        return Mathf.Abs(w) < 25f ? "voraus" : Mathf.Abs(w) > 155f ? "hinter dir" : w < 0f ? $"{-w:0}° links" : $"{w:0}° rechts";
    }

    void ZeigeErgebnis(float b, float h)
    {
        GUILayout.BeginArea(new Rect((b - 520f) / 2f, (h - 450f) / 2f, 520f, 450f), kasten);
        GUILayout.Label($"Geliefert: {Punkte} von 100 Punkten", titel);
        GUILayout.Space(8f);
        GUILayout.Label($"Auftrag: {auftrag.name}", text);
        GUILayout.Label($"Flugzeit: {(int)Flugzeit / 60}:{(int)Flugzeit % 60:00} min, Strecke {Flugstrecke:0} m", text);
        GUILayout.Label($"Kollisionen: {Kollisionen}", text);
        GUILayout.Label($"Flugverbotszonen verletzt: {Zonenverstoesse}", text);
        GUILayout.Label($"Zu nah an Personen: {Abstandsverstoesse}", text);
        GUILayout.Label($"Ohne Funkverbindung: {ZeitOhneSignal:0} s", text);
        GUILayout.Label($"Landung: {Landeabweichung:0.0} m neben der Mitte", text);
        if (auftrag.notfall) GUILayout.Label($"Notlandung: {(notfallGeschafft ? "geschafft" : "nicht geschafft")}", text);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Noch einmal fliegen", knopf)) Starte(auftrag);
        if (GUILayout.Button("Anderen Auftrag wählen", knopf)) { Time.timeScale = 1f; SceneManager.LoadScene(gameObject.scene.name); }
        GUILayout.EndArea();
    }
}

/// <summary>Meldet Berührungen der Drohne an den Trainingsleiter (wird zur Laufzeit angehängt).</summary>
public class KollisionsMelder : MonoBehaviour
{
    public Trainingsleiter leiter;
    void OnCollisionEnter(Collision c) => leiter.MeldeKollision(c);
}
