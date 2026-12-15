using System.Collections.Generic;
using UnityEngine;

public enum Jahreszeit { Sommer, Winter }

/// <summary>
/// Schaltet die Landschaft beim Spielstart auf Winter um: verschneiter Boden, verschneite Fichten und
/// Dächer, kahle Laubbäume und Lärchen, zugefrorenes Wasser, kein Gras und kein Vieh auf der Weide.
/// Die Terrain-Daten werden beim Beenden zurückgesetzt, damit die Assets unverändert bleiben.
/// </summary>
public class Jahreszeiten : MonoBehaviour
{
    public Terrain hauptTerrain;
    public WaldRenderer wald;
    [Tooltip("Boden-Texturen und ihr Winter-Ersatz (gleiche Reihenfolge)")]
    public TerrainLayer[] bodenSommer, bodenWinter;
    [Tooltip("Materialien und ihr Winter-Ersatz (gleiche Reihenfolge, leer = weglassen, z. B. Laub)")]
    public Material[] materialSommer, materialWinter;
    [Tooltip("Im Winter ausgeblendet (Kühe, Wasserfall-Gischt ...)")]
    public GameObject[] nurSommer;

    readonly List<(TerrainData daten, TerrainLayer[] layer)> original = new();

    public void Einstellen(Jahreszeit zeit)
    {
        if (zeit != Jahreszeit.Winter || original.Count > 0) return;

        var boden = new Dictionary<TerrainLayer, TerrainLayer>();
        for (int i = 0; i < bodenSommer.Length; i++) boden[bodenSommer[i]] = bodenWinter[i];
        foreach (Terrain t in FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            TerrainLayer[] alt = t.terrainData.terrainLayers;
            original.Add((t.terrainData, alt));
            var neu = (TerrainLayer[])alt.Clone();
            for (int i = 0; i < neu.Length; i++) if (neu[i] != null && boden.TryGetValue(neu[i], out var w)) neu[i] = w;
            t.terrainData.terrainLayers = neu;
        }
        if (hauptTerrain != null) hauptTerrain.detailObjectDistance = 0f; // Gras liegt unter dem Schnee

        var mats = new Dictionary<Material, Material>();
        for (int i = 0; i < materialSommer.Length; i++) mats[materialSommer[i]] = materialWinter[i];
        if (wald != null) wald.SetzeErsatz(mats);
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            Material[] m = r.sharedMaterials;
            bool anders = false;
            for (int i = 0; i < m.Length; i++)
                if (m[i] != null && mats.TryGetValue(m[i], out var w) && w != null) { m[i] = w; anders = true; }
            if (anders) r.sharedMaterials = m;
        }
        foreach (GameObject g in nurSommer) if (g != null) g.SetActive(false);
    }

    void OnDisable()
    {
        foreach (var (daten, layer) in original) if (daten != null) daten.terrainLayers = layer;
        original.Clear();
    }
}
