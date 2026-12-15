using UnityEngine;

/// <summary>
/// Beschreibt den Lieferauftrag der Szene (wird vom Wald-Generator ausgefüllt):
/// Start auf der Waldlichtung im Tal, Ziel ist der Landeplatz an der Berghütte.
/// Kann später von UI / Missionslogik ausgelesen werden.
/// </summary>
public class Lieferauftrag : MonoBehaviour
{
    [TextArea] public string auftrag = "Lebensmittel von der Waldlichtung im Tal zur Berghütte fliegen.";
    public Transform start;
    public Transform ziel;
    [Tooltip("Meereshöhe, die der Terrain-Höhe 0 entspricht (m ü. NN)")]
    public float meereshoeheNull = 950f;

    public float StartHoeheNN => start ? meereshoeheNull + start.position.y : 0f;
    public float ZielHoeheNN => ziel ? meereshoeheNull + ziel.position.y : 0f;
    public float Hoehenunterschied => ZielHoeheNN - StartHoeheNN;
    public float Luftlinie => start && ziel ? Vector3.Distance(start.position, ziel.position) : 0f;

    void Start()
    {
        Debug.Log($"Auftrag: {auftrag}\nStart {StartHoeheNN:0} m ü. NN → Ziel {ZielHoeheNN:0} m ü. NN " +
                  $"(+{Hoehenunterschied:0} m, Luftlinie {Luftlinie:0} m)");
    }
}
