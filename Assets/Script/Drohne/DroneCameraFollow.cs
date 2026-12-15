using UnityEngine;

/// <summary>
/// Lässt die Kamera der Drohne von schräg hinten-oben folgen (Third-Person-
/// Chase-Kamera). Nutzt für die Positionierung nur die Yaw-Rotation der
/// Drohne, damit die Kamera nicht mit kippt, wenn sich die Drohne neigt.
///
/// Rechte Maustaste gedrückt halten + Maus bewegen = um die Drohne herum umsehen.
/// Beim Loslassen schwenkt die Kamera wieder hinter die Drohne.
/// Die Kamera weicht Hindernissen (Bäume, Hänge) aus, statt in sie hineinzufahren.
///
/// Dieses Script gehört auf die "Main Camera".
/// </summary>
public class DroneCameraFollow : MonoBehaviour
{
    [Header("Ziel")]
    [Tooltip("Das Drohnen-Objekt, dem die Kamera folgen soll")]
    public Transform target;

    [Header("Position relativ zur Drohne")]
    [Tooltip("Abstand hinter der Drohne")]
    public float distance = 7f;
    [Tooltip("Höhe über der Drohne")]
    public float height = 4f;

    [Header("Glättung")]
    [Tooltip("Wie schnell die Kamera der Zielposition folgt (höher = strafferes Folgen)")]
    public float positionSmoothing = 5f;
    [Tooltip("Wie schnell die Kamera sich zur Blickrichtung dreht")]
    public float rotationSmoothing = 5f;

    [Header("Umsehen (rechte Maustaste)")]
    [Tooltip("Mausempfindlichkeit beim Umsehen")]
    public float mouseSensitivity = 3f;
    [Tooltip("Wie weit man nach oben / unten schauen kann (Grad)")]
    public float minPitch = -35f;
    public float maxPitch = 70f;
    [Tooltip("Wie schnell die Kamera nach dem Loslassen wieder hinter die Drohne schwenkt")]
    public float returnSpeed = 3f;

    [Header("Kollision")]
    [Tooltip("Kamera nicht in Bäume / Gelände hineinfahren lassen")]
    public bool avoidObstacles = true;
    public float cameraRadius = 0.3f;

    private Vector3 currentVelocity;
    private float lookYaw;
    private float lookPitch;
    private bool looking;

    void LateUpdate()
    {
        if (target == null) return;

        UpdateLookAround();

        // Nur den Yaw-Winkel der Drohne verwenden (Pitch/Roll ignorieren),
        // damit die Kamera bei Neigungen der Drohne stabil bleibt
        float yaw = target.eulerAngles.y + lookYaw;
        Quaternion orbit = Quaternion.Euler(lookPitch, yaw, 0f);

        // Zielposition: schräg hinter und über der Drohne (beim Umsehen um sie herum gedreht)
        Vector3 lookTarget = target.position + Vector3.up * 0.5f;
        Vector3 desiredPosition = lookTarget + orbit * new Vector3(0f, height, -distance);
        if (avoidObstacles) desiredPosition = ClampToObstacles(lookTarget, desiredPosition);

        // Beim Umsehen straffer folgen, damit sich die Maus direkt anfühlt
        float smoothing = looking ? positionSmoothing * 4f : positionSmoothing;
        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, 1f / smoothing);

        // Kamera sanft auf die Drohne ausrichten (leicht über dem Zentrum anvisieren)
        Quaternion desiredRotation = Quaternion.LookRotation(lookTarget - transform.position);
        float rotSmoothing = looking ? rotationSmoothing * 4f : rotationSmoothing;
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, Time.deltaTime * rotSmoothing);
    }

    private void UpdateLookAround()
    {
        looking = Input.GetMouseButton(1);
        if (looking)
        {
            lookYaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            lookPitch = Mathf.Clamp(lookPitch - Input.GetAxis("Mouse Y") * mouseSensitivity, minPitch, maxPitch);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            // langsam wieder hinter die Drohne schwenken
            lookYaw = Mathf.LerpAngle(lookYaw, 0f, Time.deltaTime * returnSpeed);
            lookPitch = Mathf.Lerp(lookPitch, 0f, Time.deltaTime * returnSpeed);
        }
    }

    /// <summary>Verkürzt den Kameraabstand, wenn zwischen Drohne und Kamera ein Hindernis liegt.</summary>
    private Vector3 ClampToObstacles(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        float dist = dir.magnitude;
        if (dist < 0.01f) return to;
        dir /= dist;

        float nearest = dist;
        foreach (RaycastHit hit in Physics.SphereCastAll(from, cameraRadius, dir, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(target) || hit.distance <= 0f) continue; // die Drohne selbst ignorieren
            if (hit.distance < nearest) nearest = hit.distance;
        }
        return from + dir * Mathf.Max(nearest - 0.1f, 1f);
    }
}
