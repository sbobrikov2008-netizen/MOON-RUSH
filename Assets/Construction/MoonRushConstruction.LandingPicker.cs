using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    bool landingPicking;
    int landingPickerFrame;
    RectTransform landingPickerPanel;
    TextMeshProUGUI landingPickerStatus, landingPickerCaption;
    GameObject landingGhost;
    Material landingGhostTint, landingRingTint;
    LineRenderer landingPickerRing;
    Vector3 landingRingCenter;

    void CreateLandingPicker(Transform canvas)
    {
        landingPickerPanel=Rect("Field landing picker",canvas,new Vector2(.5f,1f),new Vector2(.5f,1f),
            new Vector2(0,-22),new Vector2(650,94));
        Round(Fill(landingPickerPanel,HudSurface));
        TravelLabel(landingPickerPanel,"Посадка экспедиционной ракеты",18,86,375,35,20,Light);
        landingPickerStatus=TravelLabel(landingPickerPanel,"",18,45,610,38,16,Muted);
        TravelButton(landingPickerPanel,"Автовыбор",394,86,114,35,()=>EndLandingPicker(null,true));
        TravelButton(landingPickerPanel,"Отмена",516,86,117,35,()=>EndLandingPicker(null));
        landingPickerPanel.gameObject.SetActive(false);
        landingPickerCaption=landingPickerButton.GetComponentInChildren<TextMeshProUGUI>();
    }

    void CenteredLandingButton()
    {
        if(landingPickerCaption!=null)
            landingPickerCaption.text=delivery.RequestedLanding.HasValue?"Изменить место посадки":"Выбрать место посадки";
    }

    void BeginLandingPicker()
    {
        if(operations==null || !delivery.Small || delivery.State!=LunarDelivery.Stage.Planning) return;
        ShowTravel(0);
        landingPicking=true;
        landingPickerFrame=Time.frameCount;
        landingPickerPanel.gameObject.SetActive(true);
        landingPickerPanel.SetAsLastSibling();
        landingPickerStatus.text="Выберите ровный свободный участок лунной поверхности.";
        if(landingGhost!=null) return;
        var model=new LunarVehicleModels(OperationsMaterial).Rocket(transform,true);
        landingGhost=model.root.gameObject;
        landingGhost.name="Превью полевой посадки";
        model.exhaust.gameObject.SetActive(false);
        foreach(var collider in landingGhost.GetComponentsInChildren<Collider>()) collider.enabled=false;
        landingGhostTint=new Material(previewMaterial);
        landingRingTint=new Material(previewMaterial);
        foreach(var renderer in landingGhost.GetComponentsInChildren<Renderer>())
        {
            var palette=renderer.sharedMaterials;
            for(int i=0;i<palette.Length;i++) palette[i]=landingGhostTint;
            renderer.sharedMaterials=palette;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        landingPickerRing=CreateOutline("Полевая зона посадки",landingGhost.transform.parent,landingRingTint);
        landingGhost.SetActive(false);
        landingPickerRing.gameObject.SetActive(false);
    }

    void TickLandingPicker()
    {
        if(Time.frameCount==landingPickerFrame) return;
        if(Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
        {
            EndLandingPicker(null);
            return;
        }
        Vector3 pointer=Input.mousePosition;
        RaycastHit hit=default;
        bool overTerrain=mapCamera.pixelRect.Contains(pointer) && !IsOverInterface(pointer) &&
            surface.Raycast(mapCamera.ScreenPointToRay(pointer),out hit,mapCamera.farClipPlane);
        // The conditional raycast can be skipped over UI or outside the camera.
        landingGhost.SetActive(overTerrain);
        bool ringWasVisible=landingPickerRing.gameObject.activeSelf;
        landingPickerRing.gameObject.SetActive(overTerrain);
        if(!overTerrain)
        {
            landingPickerStatus.text="Выберите участок на лунной поверхности.";
            return;
        }
        bool safe=operations.TryFieldSite(hit.point,out Vector3 ground);
        landingGhost.transform.position=ground;
        if(!ringWasVisible || (landingRingCenter-ground).sqrMagnitude>.16f)
        {
            landingRingCenter=ground;
            PlaceRing(landingPickerRing,ground,LunarColonyOperations.FieldFootprint,64,.22f);
        }
        Color color=safe?Valid:Invalid;
        color.a=.32f;
        landingGhostTint.SetColor("_Tint",color);
        color.a=.9f;
        landingRingTint.SetColor("_Tint",color);
        landingPickerStatus.text=safe?"Левый клик — подтвердить место посадки":
            "Участок занят, слишком неровный или находится у края карты.";
        if(safe && Input.GetMouseButtonDown(0)) EndLandingPicker(ground);
    }

    void EndLandingPicker(Vector3? ground,bool reset=false)
    {
        if(reset || ground.HasValue) delivery.RequestedLanding=ground;
        landingPicking=false;
        landingPickerPanel.gameObject.SetActive(false);
        landingGhost.SetActive(false);
        landingPickerRing.gameObject.SetActive(false);
        ShowTravel(2);
        loadPanel.gameObject.SetActive(true);
        RefreshTravel();
    }

    void ReleaseLandingPicker()
    {
        if(landingGhostTint!=null) Destroy(landingGhostTint);
        if(landingRingTint!=null) Destroy(landingRingTint);
    }
}
