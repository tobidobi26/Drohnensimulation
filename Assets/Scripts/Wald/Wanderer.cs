using UnityEngine;

/// <summary>
/// Person auf dem Wanderweg, die langsam hin- und hergeht. Zu unbeteiligten Personen muss
/// Abstand gehalten werden – der <see cref="Trainingsleiter"/> wertet das aus.
/// </summary>
public class Wanderer : MonoBehaviour
{
    public Vector3[] weg;
    public float tempo = 1.1f;
    public float strecke;

    float[] laengen;
    int richtung = 1;

    void Start()
    {
        laengen = new float[weg.Length];
        for (int i = 1; i < weg.Length; i++) laengen[i] = laengen[i - 1] + Vector3.Distance(weg[i - 1], weg[i]);
    }

    void Update()
    {
        if (weg.Length < 2) return;
        strecke += richtung * tempo * Time.deltaTime;
        float ende = laengen[laengen.Length - 1];
        if (strecke > ende || strecke < 0f) { richtung = -richtung; strecke = Mathf.Clamp(strecke, 0f, ende); }

        int i = System.Array.BinarySearch(laengen, strecke);
        if (i < 0) i = ~i;
        i = Mathf.Clamp(i, 1, weg.Length - 1);
        float t = Mathf.InverseLerp(laengen[i - 1], laengen[i], strecke);
        transform.position = Vector3.Lerp(weg[i - 1], weg[i], t) + Vector3.up * (Mathf.Abs(Mathf.Sin(strecke * 4f)) * 0.04f);
        Vector3 d = (weg[i] - weg[i - 1]) * richtung;
        d.y = 0f;
        if (d.sqrMagnitude > 1e-4f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 4f);
    }
}
