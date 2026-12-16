/// <summary>
/// Die Bauteil-Arten, aus denen eine Drohne in der Werkstatt zusammengebaut wird.
/// Die Reihenfolge ist gleichzeitig die Reihenfolge der Schritte im Geführten Modus.
/// </summary>
public enum BauteilKategorie
{
    Rahmen,
    Motoren,
    Propeller,
    Akku,
    Flugcontroller,
    Kamera
}

public static class BauteilKategorieExtensions
{
    public static string Anzeigename(this BauteilKategorie kategorie)
    {
        switch (kategorie)
        {
            case BauteilKategorie.Rahmen: return "Rahmen";
            case BauteilKategorie.Motoren: return "Motoren";
            case BauteilKategorie.Propeller: return "Propeller";
            case BauteilKategorie.Akku: return "Akku";
            case BauteilKategorie.Flugcontroller: return "Flugcontroller";
            case BauteilKategorie.Kamera: return "Kamera";
            default: return kategorie.ToString();
        }
    }

    /// <summary>Die Kamera ist optional, alles andere braucht die Drohne zum Fliegen.</summary>
    public static bool IstPflicht(this BauteilKategorie kategorie)
    {
        return kategorie != BauteilKategorie.Kamera;
    }
}
