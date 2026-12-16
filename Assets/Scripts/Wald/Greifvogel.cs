using UnityEngine;

/// <summary>Greifvogel, der in der Thermik kreist – ein bewegliches Hindernis mit Collider.</summary>
public class Greifvogel : MonoBehaviour
{
    public Vector3 mitte;
    public float radius = 45f;
    public float tempo = 11f;
    public float phase;

    void Update()
    {
        float w = phase + Time.time * tempo / radius;
        var radial = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
        transform.position = mitte + radial * radius + Vector3.up * (Mathf.Sin(w * 0.37f) * 10f);
        // Flugrichtung = Tangente, dabei in die Kurve gelegt
        transform.rotation = Quaternion.LookRotation(new Vector3(-radial.z, 0f, radial.x)) * Quaternion.Euler(0f, 0f, 22f);
    }
}
