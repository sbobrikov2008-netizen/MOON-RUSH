using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
internal sealed class TravelGlobeHit : MonoBehaviour, ICanvasRaycastFilter, IPointerEnterHandler, IPointerExitHandler
{
    internal Material Surface;

    public bool IsRaycastLocationValid(Vector2 position,Camera camera)
    {
        var rect=(RectTransform)transform;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,position,camera,out Vector2 sample))
            return false;
        return ((sample-rect.rect.center)/(rect.rect.width*.455f)).sqrMagnitude<=1f;
    }

    public void OnPointerEnter(PointerEventData eventData) { if(Surface!=null) Surface.SetFloat("_Hover",1f); }
    public void OnPointerExit(PointerEventData eventData) { if(Surface!=null) Surface.SetFloat("_Hover",0f); }
    void OnDisable() { if(Surface!=null) Surface.SetFloat("_Hover",0f); }
}
