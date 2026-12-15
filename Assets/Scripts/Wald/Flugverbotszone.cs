using UnityEngine;

/// <summary>Zylinderförmige Flugverbotszone (z. B. Wildruhezone, Sendemast).</summary>
public class Flugverbotszone : MonoBehaviour
{
    public string bezeichnung = "Flugverbotszone";
    public float radius = 120f;
    [Tooltip("Obergrenze über dem Mittelpunkt (m)")]
    public float hoehe = 150f;

    public bool Enthaelt(Vector3 p)
    {
        Vector3 d = p - transform.position;
        return d.y < hoehe && d.x * d.x + d.z * d.z < radius * radius;
    }

    /// <summary>Waagrechter Abstand zum Rand (negativ = innerhalb).</summary>
    public float AbstandZumRand(Vector3 p)
    {
        Vector3 d = p - transform.position;
        return new Vector2(d.x, d.z).magnitude - radius;
    }
}
