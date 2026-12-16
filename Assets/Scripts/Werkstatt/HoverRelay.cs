using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Meldet, wenn die Maus über ein UI-Element fährt oder es wieder verlässt.</summary>
public class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Action<bool> OnHover;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (OnHover != null) OnHover(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (OnHover != null) OnHover(false);
    }
}
