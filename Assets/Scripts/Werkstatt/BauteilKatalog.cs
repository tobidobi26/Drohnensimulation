using System.Collections.Generic;

/// <summary>
/// Der Standard-Katalog der Werkstatt. Hier kannst du jederzeit Bauteile ergänzen oder die Werte ändern.
/// Die Werte sind grobe, realistische Näherungen für FPV-Drohnen.
/// </summary>
public static class BauteilKatalog
{
    public static List<Bauteil> Erstelle()
    {
        var l = new List<Bauteil>();

        // Rahmen
        l.Add(Neu(BauteilKategorie.Rahmen, "Carbon X-Rahmen 5 Zoll", "Stabiler Freestyle-Rahmen aus 4 mm Carbon.", 118f));
        l.Add(Neu(BauteilKategorie.Rahmen, "Racing-Rahmen 5 Zoll", "Schmaler Rahmen für maximale Wendigkeit.", 92f));
        l.Add(Neu(BauteilKategorie.Rahmen, "Leichtbau-Rahmen 3 Zoll", "Kompakter Rahmen für Indoor-Flüge.", 54f));

        // Motoren (Gewicht und Schub gelten pro Motor, die Drohne hat 4)
        l.Add(Neu(BauteilKategorie.Motoren, "2207 Motor 1900 KV", "Kräftiger Allrounder für 5-Zoll-Drohnen.", 31f, schub: 1400f));
        l.Add(Neu(BauteilKategorie.Motoren, "2306 Racing-Motor 2400 KV", "Hohe Drehzahl für schnelle Rennen.", 34f, schub: 1700f));
        l.Add(Neu(BauteilKategorie.Motoren, "1404 Motor 3800 KV", "Leichter Motor für kleine Drohnen.", 14f, schub: 450f));

        // Propeller (Gewicht gilt pro Propeller)
        l.Add(Neu(BauteilKategorie.Propeller, "5 Zoll Dreiblatt", "Viel Grip und direktes Ansprechverhalten.", 4.5f, faktor: 1f));
        l.Add(Neu(BauteilKategorie.Propeller, "5 Zoll Zweiblatt", "Effizient und leise, gut für lange Flüge.", 3.5f, faktor: 0.9f));
        l.Add(Neu(BauteilKategorie.Propeller, "3 Zoll Dreiblatt", "Kleine Propeller für 3-Zoll-Rahmen.", 1.8f, faktor: 0.55f));

        // Akkus
        l.Add(Neu(BauteilKategorie.Akku, "LiPo 3S 850 mAh", "Leichter Akku für kurze Indoor-Flüge.", 78f, mah: 850f, volt: 11.1f));
        l.Add(Neu(BauteilKategorie.Akku, "LiPo 4S 1300 mAh", "Guter Kompromiss aus Gewicht und Flugzeit.", 160f, mah: 1300f, volt: 14.8f));
        l.Add(Neu(BauteilKategorie.Akku, "LiPo 4S 1800 mAh", "Mehr Kapazität für längere Flüge.", 215f, mah: 1800f, volt: 14.8f));
        l.Add(Neu(BauteilKategorie.Akku, "LiPo 6S 1100 mAh", "Hohe Spannung für maximale Leistung.", 190f, mah: 1100f, volt: 22.2f));

        // Flugcontroller
        l.Add(Neu(BauteilKategorie.Flugcontroller, "F7 Flugcontroller", "Schneller Prozessor mit vielen Anschlüssen.", 9f));
        l.Add(Neu(BauteilKategorie.Flugcontroller, "F4 Flugcontroller", "Einfacher und günstiger Standard-Controller.", 7f));
        l.Add(Neu(BauteilKategorie.Flugcontroller, "AIO F405 mit ESC", "Alles in einem: Controller und Motorregler.", 12f));

        // Kameras
        l.Add(Neu(BauteilKategorie.Kamera, "Analog-FPV-Kamera", "Leicht und ohne Verzögerung.", 8f));
        l.Add(Neu(BauteilKategorie.Kamera, "HD-FPV-Kamera", "Scharfes digitales Bild in der Brille.", 32f));
        l.Add(Neu(BauteilKategorie.Kamera, "Action-Cam 4K", "Nimmt Videos in 4K auf, aber schwer.", 62f));

        return l;
    }

    static Bauteil Neu(BauteilKategorie kategorie, string name, string beschreibung, float gewicht,
        float schub = 0f, float faktor = 1f, float mah = 0f, float volt = 0f)
    {
        return new Bauteil
        {
            kategorie = kategorie,
            name = name,
            description = beschreibung,
            gewichtGramm = gewicht,
            schubGramm = schub,
            schubFaktor = faktor,
            kapazitaetMah = mah,
            spannungV = volt
        };
    }
}
