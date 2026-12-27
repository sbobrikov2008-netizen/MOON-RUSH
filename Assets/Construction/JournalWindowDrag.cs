using UnityEngine;
using UnityEngine.EventSystems;

public sealed class JournalWindowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    RectTransform window, bounds;
    int? pointerId;
    Vector2 startPointer, startWindow;

    internal bool IsDragging => pointerId.HasValue;

    internal void Initialize(RectTransform target, RectTransform canvasBounds)
    {
        window=target;
        bounds=canvasBounds;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if(pointerId.HasValue || eventData.button!=PointerEventData.InputButton.Left ||
           !RectTransformUtility.ScreenPointToLocalPointInRectangle(bounds,eventData.pressPosition,eventData.pressEventCamera,out startPointer)) return;
        pointerId=eventData.pointerId;
        startWindow=window.anchoredPosition;
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if(pointerId!=eventData.pointerId ||
           !RectTransformUtility.ScreenPointToLocalPointInRectangle(bounds,eventData.position,eventData.pressEventCamera,out var current)) return;
        window.anchoredPosition=ClampPosition(startWindow+current-startPointer,bounds.rect.size,window.rect.size);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if(pointerId==eventData.pointerId) pointerId=null;
    }

    void OnDisable() => pointerId=null;

    void LateUpdate()
    {
        if(window==null || bounds==null) return;
        var position=ClampPosition(window.anchoredPosition,bounds.rect.size,window.rect.size);
        if(position!=window.anchoredPosition) window.anchoredPosition=position;
    }

    internal static Vector2 ClampPosition(Vector2 position,Vector2 container,Vector2 windowSize) =>
        new Vector2(Mathf.Clamp(position.x,0f,Mathf.Max(0f,container.x-windowSize.x)),
            Mathf.Clamp(position.y,Mathf.Min(0f,windowSize.y-container.y),0f));
}
