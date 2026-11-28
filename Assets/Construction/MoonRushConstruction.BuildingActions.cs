using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    RectTransform actionsPanel;
    TextMeshProUGUI actionsHint, deleteActionText, mapActionText, primaryActionText;
    Button primaryAction,mapAction,deleteAction;
    string actionFeedback;
    float actionFeedbackUntil;

    void CreateBuildingActions(Transform canvas)
    {
        actionsPanel=Rect("Selected building actions",canvas,Bottom,Bottom,new Vector2(0f,26f),new Vector2(646f,86f));
        Round(Fill(actionsPanel,HudSurface));
        actionsHint=Label(Rect("Action status",actionsPanel,TopLeft,TopLeft,new Vector2(12f,-6f),new Vector2(621f,25f)),
            "",15,Muted);
        FitHudText(actionsHint,12f,15f);
        primaryAction=Action("Действие",0,RunBuildingAction,out primaryActionText);
        mapAction=Action("Показать месторождения",1,ToggleDeposits,out mapActionText);
        deleteAction=Action("Удалить",2,()=>
        {
            RemoveInspectedBuilding();
            RefreshBuildingActions();
        },out deleteActionText);
        actionsPanel.gameObject.SetActive(false);

        Button Action(string caption,int slot,UnityEngine.Events.UnityAction callback,out TextMeshProUGUI label)
        {
            var tile=Rect("Building action",actionsPanel,TopLeft,TopLeft,new Vector2(9f+slot*211f,-34f),new Vector2(205f,43f));
            var button=HudButton(tile,callback);
            label=Centered(tile,caption,15,Light);
            return button;
        }
    }

    bool HasResearchLab()
    {
        foreach(var building in placed)
            if(building!=null && building.Kind==BuildingKind.ScienceLab) return true;
        return false;
    }

    void SetBuildingActions(BuildingInstance selection)
    {
        actionFeedback=null;
        if(actionsPanel!=null) actionsPanel.gameObject.SetActive(selection!=null);
    }

    void RunBuildingAction()
    {
        var site=inspectedBuilding;
        if(site==null) return;
        switch(site.Kind)
        {
            case BuildingKind.ScienceLab: Research(true); break;
            case BuildingKind.LandingPad: Research(false); break;
            case BuildingKind.WaterStation: BeginPipe(false,true,site); break;
            case BuildingKind.SolarStation: ToggleSolarPower(); break;
            case BuildingKind.AirlockCapsule: ToggleSurfaceDoor(); break;
            case BuildingKind.CargoHangar:
                double amount=industry.StoreMaterials(site,placed);
                actionFeedback=amount>0d?$"Перемещено на склад: {amount:F1} ед.":"Нет свободного места или доступных материалов";
                actionFeedbackUntil=Time.unscaledTime+4f;
                RefreshInspectionPower();
                break;
        }
        RefreshBuildingActions();
    }

    void RefreshBuildingActions()
    {
        var site=inspectedBuilding;
        if(actionsPanel==null || !actionsPanel.gameObject.activeSelf || site==null) return;
        bool lab=site.Kind==BuildingKind.ScienceLab;
        bool busy=industry.ResearchRemaining>0f;
        string action=site.Kind switch
        {
            BuildingKind.ScienceLab=>"Найти месторождения",
            BuildingKind.LandingPad when !HasResearchLab()=>"Отправить образцы на Землю",
            BuildingKind.WaterStation=>"Подключить воду",
            BuildingKind.SolarStation=>disabledSolar.Contains(site)?"Включить подачу":"Отключить подачу",
            BuildingKind.CargoHangar=>"Принять материалы на склад",
            BuildingKind.AirlockCapsule=>site.TryGetComponent(out LunarBaseModule capsule) && capsule.SurfaceDoorOpen?
                "Закрыть наружную дверь":"Открыть наружную дверь",
            _=>null
        };
        primaryAction.gameObject.SetActive(action!=null);
        primaryActionText.text=action ?? "";
        primaryAction.interactable=site.Kind switch
        {
            BuildingKind.ScienceLab=>site.HasPower && ((busy && !industry.EarthResearch) || (!busy && industry.Samples>0)),
            BuildingKind.LandingPad=>!busy && industry.Samples>0,
            _=>true
        };
        mapAction.gameObject.SetActive(lab);
        mapAction.interactable=lab;
        bool mapVisible=depositMap!=null && depositMap.activeSelf;
        mapAction.targetGraphic.color=mapVisible?(Color)new Color32(32,96,105,255):HudTile;
        mapActionText.text=mapVisible?"Скрыть месторождения":"Показать месторождения";
        deleteActionText.text=removalPending?"Подтвердить удаление":"Удалить";
        actionsHint.text=actionFeedback!=null && Time.unscaledTime<actionFeedbackUntil?actionFeedback :
            lab && !site.HasPower?"Новые исследования требуют питания. Открытые месторождения доступны." :
            lab && showNewDeposit && busy?"Обнаруженное месторождение будет показано после завершения анализа." :
            site.Kind==BuildingKind.CargoHangar?"На склад поступают материалы со станций без подключённого конвейера.":
            site.Definition.title;
    }
}
