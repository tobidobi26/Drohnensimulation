using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Hält die Wald-Szene flüssig, ohne die Projekteinstellungen zu verändern: schaltet die Umgebungsverdeckung
/// (SSAO) ab, die hier fast die Hälfte der Bildzeit kostet, und senkt bei Bedarf schrittweise die
/// Renderauflösung. Beim Verlassen der Szene wird alles zurückgesetzt.
/// </summary>
public class WaldLeistung : MonoBehaviour
{
    public bool ssaoAus = true;
    [Tooltip("Auflösung automatisch senken, wenn die Bildrate zu niedrig ist")]
    public bool automatischAnpassen = true;
    public float mindestBildrate = 32f;
    [Range(0.5f, 1f)] public float kleinsteAufloesung = 0.7f;

    readonly List<ScriptableRendererFeature> abgeschaltet = new();
    UniversalRenderPipelineAsset pipeline;
    float alteAufloesung, zeit;
    int bilder;

    void OnEnable()
    {
        pipeline = UniversalRenderPipeline.asset;
        if (pipeline != null) alteAufloesung = pipeline.renderScale;
        if (!ssaoAus) return;
        foreach (var f in Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>())
            if (f.isActive && f.GetType().Name == "ScreenSpaceAmbientOcclusion") { f.SetActive(false); abgeschaltet.Add(f); }
    }

    void OnDisable()
    {
        foreach (var f in abgeschaltet) if (f != null) f.SetActive(true);
        abgeschaltet.Clear();
        if (pipeline != null) pipeline.renderScale = alteAufloesung;
    }

    void Update()
    {
        // Ladephase und Pausen (Auftragsauswahl) nicht mitmessen
        if (!automatischAnpassen || pipeline == null || Time.timeScale == 0f || Time.timeSinceLevelLoad < 4f) { zeit = 0f; bilder = 0; return; }
        zeit += Time.unscaledDeltaTime;
        bilder++;
        if (zeit < 3f) return;
        if (bilder / zeit < mindestBildrate && pipeline.renderScale > kleinsteAufloesung)
            pipeline.renderScale = Mathf.Max(kleinsteAufloesung, pipeline.renderScale - 0.1f);
        zeit = 0f;
        bilder = 0;
    }
}
