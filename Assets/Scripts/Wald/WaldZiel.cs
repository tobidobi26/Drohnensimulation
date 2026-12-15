using UnityEngine;

/// <summary>
/// Trigger-Zone über dem Zielplatz im Wald. Sobald die Drohne (ein Rigidbody
/// mit <see cref="DroneController"/>) hineinfliegt, gilt die Fracht als
/// abgeliefert: Es wird eine Meldung ausgegeben und die Markierung färbt sich um.
/// </summary>
[RequireComponent(typeof(Collider))]
public class WaldZiel : MonoBehaviour
{
    [Tooltip("Renderer, der beim Erreichen des Ziels umgefärbt wird (z. B. die Landeplattform)")]
    public Renderer markierung;
    [Tooltip("Farbe der Markierung, sobald das Ziel erreicht wurde")]
    public Color erreichtFarbe = new Color(0.2f, 0.85f, 0.3f);

    public bool Erreicht { get; private set; }

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (Erreicht) return;
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null || rb.GetComponent<DroneController>() == null) return;

        Erreicht = true;
        Debug.Log("Ziel erreicht – die Fracht wurde abgeliefert!");
        if (markierung != null) markierung.material.color = erreichtFarbe;
    }
}
