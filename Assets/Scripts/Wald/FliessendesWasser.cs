using UnityEngine;

/// <summary>Lässt Wasser fließen, indem die Textur über die Oberfläche geschoben wird.</summary>
public class FliessendesWasser : MonoBehaviour
{
    [Tooltip("Texturkacheln pro Sekunde")]
    public float tempo = 0.25f;

    Renderer bild;
    MaterialPropertyBlock block;

    void Start()
    {
        bild = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
    }

    void Update()
    {
        if (!bild.isVisible) return;
        block.SetVector("_BaseMap_ST", new Vector4(1f, 1f, 0f, -Mathf.Repeat(Time.time * tempo, 1f)));
        bild.SetPropertyBlock(block);
    }
}
