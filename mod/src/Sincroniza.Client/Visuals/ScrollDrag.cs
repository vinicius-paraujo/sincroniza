using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Lets the mouse press or drag anywhere on the scroll track; it reports the pointer's height on the track,
/// from 0 at the top to 1 at the bottom, and the view turns that into a scroll.
/// </summary>
internal sealed class ScrollDrag : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    public Action<float> Moved;

    public void OnPointerDown(PointerEventData eventData) => Report(eventData);

    public void OnDrag(PointerEventData eventData) => Report(eventData);

    private void Report(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        var track = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track, eventData.position, eventData.pressEventCamera, out Vector2 local)) return;
        float height = track.rect.height;
        Moved?.Invoke(Mathf.Clamp01((height / 2 - local.y) / height));
    }
}
