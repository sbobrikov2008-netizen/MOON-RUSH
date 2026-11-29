using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
internal sealed class TravelGlobeHit : MonoBehaviour, ICanvasRaycastFilter, IPointerEnterHandler, IPointerExitHandler
{
    internal Material Surface;
    bool hovered;
    float intensity;

    public bool IsRaycastLocationValid(Vector2 position,Camera camera)
    {
        var rect=(RectTransform)transform;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,position,camera,out Vector2 sample))
            return false;
        return ((sample-rect.rect.center)/(rect.rect.width*.375f)).sqrMagnitude<=1f;
    }

    public void OnPointerEnter(PointerEventData eventData) => hovered=true;
    public void OnPointerExit(PointerEventData eventData) => hovered=false;

    void Update()
    {
        float next=Mathf.MoveTowards(intensity,hovered?1f:0f,Time.unscaledDeltaTime*5.5f);
        if(next==intensity || Surface==null) return;
        intensity=next;
        Surface.SetFloat("_Hover",intensity);
    }

    void OnDisable()
    {
        hovered=false;
        intensity=0f;
        if(Surface!=null) Surface.SetFloat("_Hover",0f);
    }
}
