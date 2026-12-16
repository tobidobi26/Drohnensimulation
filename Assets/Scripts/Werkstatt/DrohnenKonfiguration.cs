using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Die aktuell zusammengebaute Drohne: pro Kategorie ein gewähltes Bauteil.
/// Berechnet Gewicht, Schub und eine grobe Flugzeit und kann sich speichern und laden.
/// </summary>
public class DrohnenKonfiguration
{
    public const string PlayerPrefsKey = "DrohnenKonfiguration";
    public const int RotorAnzahl = 4;

    [Serializable]
    public class Speicherstand
    {
        public List<string> bauteile = new List<string>();
    }

    readonly Dictionary<BauteilKategorie, Bauteil> gewaehlt = new Dictionary<BauteilKategorie, Bauteil>();

    public event Action Geaendert;

    public Bauteil Get(BauteilKategorie kategorie)
    {
        Bauteil b;
        gewaehlt.TryGetValue(kategorie, out b);
        return b;
    }

    public bool HatKategorie(BauteilKategorie kategorie)
    {
        return Get(kategorie) != null;
    }

    public bool IstGewaehlt(Bauteil bauteil)
    {
        return bauteil != null && Get(bauteil.kategorie) == bauteil;
    }

    public int AnzahlGewaehlt
    {
        get { return gewaehlt.Count; }
    }

    public void Waehle(Bauteil bauteil)
    {
        if (bauteil == null) return;
        gewaehlt[bauteil.kategorie] = bauteil;
        if (Geaendert != null) Geaendert();
    }

    public void Entferne(BauteilKategorie kategorie)
    {
        if (gewaehlt.Remove(kategorie) && Geaendert != null) Geaendert();
    }

    /// <summary>Anklicken: einbauen, nochmal anklicken: wieder ausbauen.</summary>
    public void Umschalten(Bauteil bauteil)
    {
        if (bauteil == null) return;
        if (IstGewaehlt(bauteil)) Entferne(bauteil.kategorie);
        else Waehle(bauteil);
    }

    public List<string> FehlendePflichtteile()
    {
        var fehlt = new List<string>();
        foreach (BauteilKategorie k in Enum.GetValues(typeof(BauteilKategorie)))
        {
            if (k.IstPflicht() && !HatKategorie(k)) fehlt.Add(k.Anzeigename());
        }
        return fehlt;
    }

    // ---------- Berechnete Werte ----------

    public float GesamtgewichtGramm
    {
        get
        {
            float summe = 0f;
            foreach (var kv in gewaehlt)
            {
                bool proRotor = kv.Key == BauteilKategorie.Motoren || kv.Key == BauteilKategorie.Propeller;
                summe += kv.Value.gewichtGramm * (proRotor ? RotorAnzahl : 1);
            }
            return summe;
        }
    }

    /// <summary>Maximaler Gesamtschub in Gramm. 0, solange Motoren oder Propeller fehlen.</summary>
    public float GesamtschubGramm
    {
        get
        {
            Bauteil motor = Get(BauteilKategorie.Motoren);
            Bauteil prop = Get(BauteilKategorie.Propeller);
            if (motor == null || prop == null) return 0f;
            return motor.schubGramm * RotorAnzahl * prop.schubFaktor;
        }
    }

    /// <summary>Schub geteilt durch Gewicht. Unter 1 hebt die Drohne nicht ab.</summary>
    public float SchubGewichtVerhaeltnis
    {
        get
        {
            float g = GesamtgewichtGramm;
            float s = GesamtschubGramm;
            if (g <= 0f || s <= 0f) return 0f;
            return s / g;
        }
    }

    /// <summary>Grobe Schätzung der Schwebeflugzeit in Minuten. 0, solange kein Akku gewählt ist.</summary>
    public float GeschaetzteFlugzeitMinuten
    {
        get
        {
            Bauteil akku = Get(BauteilKategorie.Akku);
            float gewicht = GesamtgewichtGramm;
            if (akku == null || gewicht <= 0f || akku.kapazitaetMah <= 0f) return 0f;
            float energieWh = akku.kapazitaetMah / 1000f * akku.spannungV;
            float leistungW = gewicht / 1000f * 170f; // ca. 170 W pro kg im Schwebeflug
            return energieWh / leistungW * 60f * 0.8f;
        }
    }

    // ---------- Speichern und Laden ----------

    public void Speichern()
    {
        var stand = new Speicherstand();
        foreach (var kv in gewaehlt) stand.bauteile.Add(kv.Value.name);
        PlayerPrefs.SetString(PlayerPrefsKey, JsonUtility.ToJson(stand));
        PlayerPrefs.Save();
    }

    public void Laden(IEnumerable<Bauteil> katalog)
    {
        var namen = GespeicherteBauteilNamen();
        if (namen.Count == 0) return;

        gewaehlt.Clear();
        foreach (string n in namen)
        {
            foreach (Bauteil b in katalog)
            {
                if (b.name == n)
                {
                    gewaehlt[b.kategorie] = b;
                    break;
                }
            }
        }
        if (Geaendert != null) Geaendert();
    }

    /// <summary>
    /// Für andere Szenen (z.B. die Flugszene): liest die Namen der gespeicherten Bauteile.
    /// </summary>
    public static List<string> GespeicherteBauteilNamen()
    {
        string json = PlayerPrefs.GetString(PlayerPrefsKey, "");
        if (string.IsNullOrEmpty(json)) return new List<string>();
        var stand = JsonUtility.FromJson<Speicherstand>(json);
        if (stand == null || stand.bauteile == null) return new List<string>();
        return stand.bauteile;
    }
}
