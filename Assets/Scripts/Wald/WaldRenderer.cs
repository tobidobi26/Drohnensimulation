using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Zeichnet die Terrain-Bäume gebündelt per GPU-Instancing. Unitys eigene Baumdarstellung verwaltet
/// jeden der ca. 50.000 Bäume einzeln und kostete dadurch 70–90 % der gesamten Renderzeit.
///
///  - Der Wald ist in Zellen unterteilt; nur Zellen im Blickfeld werden gezeichnet.
///  - Nahe Zellen nutzen das genaue Modell (erste LOD-Stufe), ferne das einfache (letzte LOD-Stufe).
///  - Was der Nebel ohnehin verschluckt, wird gar nicht erst gezeichnet.
///
/// Positionen und Collider kommen weiterhin vom Terrain (Baum-Pinsel und Kollisionen funktionieren normal).
/// Damit die Bäume nicht doppelt erscheinen, steht "Tree Distance" des Terrains auf 0.
/// </summary>
[ExecuteAlways]
public class WaldRenderer : MonoBehaviour
{
    public Terrain terrain;
    [Tooltip("Bis zu dieser Entfernung das genaue Baummodell (m)")]
    public float genauBis = 110f;
    [Tooltip("Bis zu dieser Entfernung werfen Bäume Schatten (m)")]
    public float schattenBis = 60f;
    [Tooltip("Maximale Entfernung, in der Bäume gezeichnet werden (m)")]
    public float maxEntfernung = 2200f;
    [Tooltip("Sträucher (niedriger als 4 m) nur bis zu dieser Entfernung (m)")]
    public float buschEntfernung = 450f;

    const float ZellenGroesse = 64f;
    const int MaxProAufruf = 1023;

    struct Teil { public Mesh mesh; public int sub; public Material mat; public Matrix4x4 lokal; public bool verschoben; }

    class Art
    {
        public Teil[] nah, fern;
        public Matrix4x4[] alle;                       // nach Zellen sortiert
        public int[] start;                            // Zelle -> erster Index (Länge Zellen + 1)
        public Matrix4x4[][] puffer = new Matrix4x4[3][]; // nah mit Schatten, nah, fern
        public int[] anzahl = new int[3];
        public bool busch;
    }

    Art[] arten;
    Bounds[] zellen;
    Bounds gesamt;
    readonly Plane[] ebenen = new Plane[6];
    readonly Matrix4x4[] temp = new Matrix4x4[MaxProAufruf];
    Dictionary<Material, Material> ersatz;

    public int GezeichneteBaeume { get; private set; }

    void OnEnable()
    {
        Aufbauen();
        RenderPipelineManager.beginCameraRendering += Zeichnen;
    }

    void OnDisable() => RenderPipelineManager.beginCameraRendering -= Zeichnen;

    /// <summary>Tauscht Materialien aus (z. B. verschneite Nadeln). Ersatz null = Teil weglassen (kahle Laubbäume).</summary>
    public void SetzeErsatz(Dictionary<Material, Material> neu) => ersatz = neu;

    /// <summary>Liest die Bäume neu aus dem Terrain (nach Änderungen mit dem Baum-Pinsel aufrufen).</summary>
    [ContextMenu("Bäume neu einlesen")]
    public void Aufbauen()
    {
        arten = null;
        if (terrain == null || terrain.terrainData == null) return;
        TerrainData td = terrain.terrainData;
        TreePrototype[] protos = td.treePrototypes;
        TreeInstance[] baeume = td.treeInstances;
        Vector3 groesse = td.size, ursprung = terrain.transform.position;
        int nx = Mathf.Max(1, Mathf.CeilToInt(groesse.x / ZellenGroesse)), nz = Mathf.Max(1, Mathf.CeilToInt(groesse.z / ZellenGroesse));
        int nZellen = nx * nz;

        zellen = new Bounds[nZellen];
        var belegt = new bool[nZellen];
        var zelleVon = new int[baeume.Length];
        arten = new Art[protos.Length];
        for (int a = 0; a < protos.Length; a++)
        {
            arten[a] = new Art { start = new int[nZellen + 1] };
            LeseModell(protos[a].prefab, arten[a]);
        }
        for (int i = 0; i < baeume.Length; i++)
        {
            Vector3 p = baeume[i].position;
            int z = Mathf.Min(nz - 1, (int)(p.z * nz)) * nx + Mathf.Min(nx - 1, (int)(p.x * nx));
            zelleVon[i] = z;
            arten[baeume[i].prototypeIndex].start[z + 1]++;
            Vector3 w = ursprung + Vector3.Scale(p, groesse);
            var b = new Bounds(w + Vector3.up * 14f, new Vector3(12f, 34f, 12f));
            if (belegt[z]) zellen[z].Encapsulate(b); else { zellen[z] = b; belegt[z] = true; }
        }
        var naechster = new int[arten.Length][];
        for (int a = 0; a < arten.Length; a++)
        {
            int[] s = arten[a].start;
            for (int z = 0; z < nZellen; z++) s[z + 1] += s[z];
            naechster[a] = (int[])s.Clone();
            int n = s[nZellen];
            arten[a].alle = new Matrix4x4[n];
            for (int k = 0; k < 3; k++) arten[a].puffer[k] = new Matrix4x4[n];
        }
        for (int i = 0; i < baeume.Length; i++)
        {
            TreeInstance t = baeume[i];
            arten[t.prototypeIndex].alle[naechster[t.prototypeIndex][zelleVon[i]]++] = Matrix4x4.TRS(
                ursprung + Vector3.Scale(t.position, groesse), Quaternion.Euler(0f, t.rotation * Mathf.Rad2Deg, 0f),
                new Vector3(t.widthScale, t.heightScale, t.widthScale));
        }
        gesamt = new Bounds(ursprung + groesse / 2f, groesse * 1.2f);
    }

    static void LeseModell(GameObject prefab, Art art)
    {
        art.nah = art.fern = Array.Empty<Teil>();
        if (prefab == null) return;
        var gruppe = prefab.GetComponent<LODGroup>();
        if (gruppe != null && gruppe.lodCount > 0)
        {
            LOD[] lods = gruppe.GetLODs();
            art.nah = Teile(prefab, lods[0].renderers);
            art.fern = Teile(prefab, lods[lods.Length - 1].renderers);
        }
        else art.nah = art.fern = Teile(prefab, prefab.GetComponentsInChildren<MeshRenderer>());

        float hoehe = 0f;
        foreach (Teil t in art.nah) hoehe = Mathf.Max(hoehe, t.mesh.bounds.max.y * t.lokal.lossyScale.y);
        art.busch = hoehe < 4f;
    }

    static Teil[] Teile(GameObject prefab, Renderer[] renderer)
    {
        var liste = new List<Teil>();
        foreach (Renderer r in renderer)
        {
            var mf = r != null ? r.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) continue;
            Matrix4x4 lokal = prefab.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            Material[] mats = r.sharedMaterials;
            for (int s = 0; s < Mathf.Min(mats.Length, mf.sharedMesh.subMeshCount); s++)
                if (mats[s] != null)
                    liste.Add(new Teil { mesh = mf.sharedMesh, sub = s, mat = mats[s], lokal = lokal, verschoben = !lokal.isIdentity });
        }
        return liste.ToArray();
    }

    void Zeichnen(ScriptableRenderContext kontext, Camera cam)
    {
        if (arten == null || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;

        float sicht = maxEntfernung;
        if (RenderSettings.fog && RenderSettings.fogMode == FogMode.Exponential && RenderSettings.fogDensity > 0f)
            sicht = Mathf.Min(sicht, 1.1f * 3.912f / RenderSettings.fogDensity); // dahinter nur noch Nebelfarbe
        Vector3 auge = cam.transform.position;
        GeometryUtility.CalculateFrustumPlanes(cam, ebenen);

        foreach (Art a in arten) a.anzahl[0] = a.anzahl[1] = a.anzahl[2] = 0;
        for (int z = 0; z < zellen.Length; z++)
        {
            if (zellen[z].extents.x == 0f) continue;
            float d = Mathf.Sqrt(zellen[z].SqrDistance(auge));
            if (d > sicht) continue;
            // Zellen direkt um die Kamera immer zeichnen: ihre Schatten können ins Bild fallen
            if (d > 20f && !GeometryUtility.TestPlanesAABB(ebenen, zellen[z])) continue;
            int stufe = d < schattenBis ? 0 : d < genauBis ? 1 : 2;
            foreach (Art a in arten)
            {
                int von = a.start[z], n = a.start[z + 1] - von;
                if (n == 0 || (a.busch && d > buschEntfernung)) continue;
                Array.Copy(a.alle, von, a.puffer[stufe], a.anzahl[stufe], n);
                a.anzahl[stufe] += n;
            }
        }

        int summe = 0;
        foreach (Art a in arten)
        for (int s = 0; s < 3; s++)
        {
            if (a.anzahl[s] == 0) continue;
            summe += a.anzahl[s];
            foreach (Teil t in s == 2 ? a.fern : a.nah)
            {
                Material mat = t.mat;
                if (ersatz != null && ersatz.TryGetValue(mat, out Material neu)) mat = neu;
                if (mat == null || !mat.enableInstancing) continue;
                var rp = new RenderParams(mat)
                {
                    camera = cam, worldBounds = gesamt, layer = gameObject.layer, receiveShadows = s < 2,
                    shadowCastingMode = s == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off
                };
                for (int i = 0; i < a.anzahl[s]; i += MaxProAufruf)
                {
                    int n = Mathf.Min(MaxProAufruf, a.anzahl[s] - i);
                    if (t.verschoben)
                    {
                        for (int k = 0; k < n; k++) temp[k] = a.puffer[s][i + k] * t.lokal;
                        Graphics.RenderMeshInstanced(rp, t.mesh, t.sub, temp, n);
                    }
                    else Graphics.RenderMeshInstanced(rp, t.mesh, t.sub, a.puffer[s], n, i);
                }
            }
        }
        GezeichneteBaeume = summe;
    }
}
