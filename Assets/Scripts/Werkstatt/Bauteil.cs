using UnityEngine;

[System.Serializable]
public class Bauteil
{
    public string name;
    public string description;
    public Sprite icon;
    public GameObject prefab3D;

    [Header("Konfigurator")]
    public BauteilKategorie kategorie;
    [Tooltip("Gewicht in Gramm (bei Motoren und Propellern pro Stück)")]
    public float gewichtGramm;
    [Tooltip("Nur Motoren: maximaler Schub pro Motor in Gramm")]
    public float schubGramm;
    [Tooltip("Nur Propeller: 1 = volle Schubausbeute")]
    public float schubFaktor = 1f;
    [Tooltip("Nur Akku: Kapazität in mAh")]
    public float kapazitaetMah;
    [Tooltip("Nur Akku: Spannung in Volt")]
    public float spannungV;
}
