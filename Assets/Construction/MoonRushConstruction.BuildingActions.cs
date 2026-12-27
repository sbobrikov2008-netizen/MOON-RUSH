using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    RectTransform actionsPanel;
    TextMeshProUGUI actionsHint, deleteActionText, mapActionText, primaryActionText;
    Button primaryAction,mapAction,deleteAction;
    RectTransform actionRow;
    string actionFeedback;
    float actionFeedbackUntil;

    void CreateBuildingActions(Transform canvas)
    {
        actionsPanel=Rect("Selected building actions",canvas,Bottom,Bottom,new Vector2(0f,26f),new Vector2(620f,124f));
        actionsHint=Label(Rect("Action status",actionsPanel,TopLeft,TopLeft,new Vector2(10f,-2f),new Vector2(600f,31f)),
            "",15,Light);
        actionsHint.alignment=TextAlignmentOptions.Center;
        WrapText(actionsHint);
        actionRow=Stretch("Action tiles",actionsPanel,4f,0f,4f,34f);
        var layout=actionRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing=16f;
        layout.childAlignment=TextAnchor.MiddleCenter;
        layout.childControlWidth=false;
        layout.childControlHeight=false;
        layout.childForceExpandWidth=false;
        layout.childForceExpandHeight=false;
        primaryAction=Action("Действие",0,RunBuildingAction,out primaryActionText);
        mapAction=Action("Показать месторождения",1,()=>
        {
            if(inspectedBuilding!=null && inspectedBuilding.Kind is BuildingKind.CargoHangar or BuildingKind.SolarStation)
                RequestCableRemoval(inspectedBuilding);
            else ToggleDeposits();
        },out mapActionText);
        deleteAction=Action("Удалить",2,()=>
        {
            RemoveInspectedBuilding();
            RefreshBuildingActions();
        },out deleteActionText);
        actionsPanel.gameObject.SetActive(false);

        Button Action(string caption,int slot,UnityEngine.Events.UnityAction callback,out TextMeshProUGUI label)
        {
            var tile=Rect("Building action",actionRow,TopLeft,TopLeft,Vector2.zero,new Vector2(182f,86f));
            var button=HudButton(tile,callback);
            button.targetGraphic.color=slot==2?new Color32(101,43,51,227):new Color32(30,55,75,224);
            var captionRow=Stretch("Action caption",tile,8f,5f,8f,45f);
            label=Centered(captionRow,caption,15,Light);
            var icon=Rect("Action icon",tile,new Vector2(.5f,1f),Middle,new Vector2(0f,-24f),new Vector2(30f,30f));
            Color ink=slot==2?new Color32(255,168,162,255):Accent;
            if(slot==2)
            {
                Stroke(-10f,8f,10f,8f); Stroke(-6f,8f,-5f,-11f); Stroke(6f,8f,5f,-11f);
                Stroke(-5f,-11f,5f,-11f); Stroke(-3f,12f,3f,12f);
            }
            else if(slot==1)
            {
                Stroke(-12f,8f,-4f,12f); Stroke(-4f,12f,4f,8f); Stroke(4f,8f,12f,12f);
                Stroke(-12f,8f,-12f,-10f); Stroke(-4f,12f,-4f,-6f); Stroke(4f,8f,4f,-10f);
                Stroke(12f,12f,12f,-6f); Stroke(-12f,-10f,-4f,-6f);
                Stroke(-4f,-6f,4f,-10f); Stroke(4f,-10f,12f,-6f);
            }
            else
            {
                Stroke(-11f,-9f,5f,-9f); Stroke(-11f,-9f,-11f,9f); Stroke(-11f,9f,5f,9f);
                Stroke(3f,-5f,11f,0f); Stroke(11f,0f,3f,5f); Stroke(-5f,0f,11f,0f);
            }
            return button;

            void Stroke(float x1,float y1,float x2,float y2)
            {
                var start=new Vector2(x1,y1);
                var end=new Vector2(x2,y2);
                var line=Rect("Icon stroke",icon,Middle,Middle,(start+end)*.5f,new Vector2(Vector2.Distance(start,end),2f));
                line.localRotation=Quaternion.Euler(0f,0f,Mathf.Atan2(y2-y1,x2-x1)*Mathf.Rad2Deg);
                Fill(line,ink).raycastTarget=false;
            }
        }
    }

    bool HasResearchLab()
    {
        foreach(var building in placed)
            if(building!=null && (building.Kind is BuildingKind.ScienceLab or BuildingKind.ResearchModule)) return true;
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
        if(site==null)
        {
            if(expeditionSelection.Kind==ExpeditionObject.Rocket) OpenReturnControls();
            return;
        }
        if(BuildingMissingCommand(site) && site.Kind!=BuildingKind.WaterStation)
        {
            ShowMissingCommandAction();
            Notify(NoticeKind.Warning,"Командный пункт не построен");
            return;
        }
        switch(site.Kind)
        {
            case BuildingKind.ResearchModule:
            case BuildingKind.ScienceLab: Research(); break;
            case BuildingKind.LandingPad: Research(); break;
            case BuildingKind.WaterStation: BeginPipe(false,true,site); break;
            case BuildingKind.SolarStation: ToggleSolarPower(); break;
            case BuildingKind.AirlockCapsule: ToggleSurfaceDoor(); break;
            case BuildingKind.CargoHangar:
                if(site.EffectiveWork<=0)
                {
                    string reason=StructureBlock(site)??"Ангар не готов к работе";
                    Notify(NoticeKind.Warning,reason);
                    actionFeedback="<color=#FF7070>"+reason+"</color>";
                    actionFeedbackUntil=Time.unscaledTime+4f;
                    break;
                }
                double amount=industry.StoreMaterials(site,placed);
                actionFeedback=amount>0d?$"Перемещено на склад: {amount:F1} ед.":"Нет свободного места или доступных материалов";
                actionFeedbackUntil=Time.unscaledTime+4f;
                RefreshInspectionPower();
                break;
        }
        RefreshBuildingActions();
    }

    void ShowMissingCommandAction()
    {
        actionFeedback=MissingCommandWarning;
        actionFeedbackUntil=Time.unscaledTime+4f;
        NotifyMissingCommand();
        RefreshBuildingActions();
    }

    void RefreshBuildingActions()
    {
        var site=inspectedBuilding;
        if(actionsPanel==null || !actionsPanel.gameObject.activeSelf || site==null) return;
        float canvasWidth=((RectTransform)actionsPanel.parent).rect.width;
        float available=Mathf.Max(1f,canvasWidth-844f);
        actionsPanel.localScale=Vector3.one*Mathf.Min(1f,available/620f);
        bool lab=site.Kind is BuildingKind.ScienceLab or BuildingKind.ResearchModule;
        bool busy=industry.ResearchRemaining>0f;
        string action=site.Kind switch
        {
            BuildingKind.ScienceLab or BuildingKind.ResearchModule=>"Исследовать",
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
        bool missingCommand=BuildingMissingCommand(site);
        primaryAction.interactable=true;
        primaryActionText.color=primaryAction.interactable?Light:Muted;
        bool cableAction=site.Kind is BuildingKind.CargoHangar or BuildingKind.SolarStation;
        mapAction.gameObject.SetActive(lab || cableAction);
        mapAction.interactable=cableAction || lab && deposits.Count>0;
        bool mapVisible=depositMap!=null && depositMap.activeSelf;
        mapAction.targetGraphic.color=mapVisible?(Color)new Color32(32,96,105,255):HudTile;
        mapActionText.text=cableAction?"Снять кабель":mapVisible?"Скрыть месторождения":"Показать месторождения";
        deleteActionText.text=removalPending?"Подтвердить удаление":"Удалить";
        if(actionFeedback==MissingCommandWarning && CommandPost()!=null) actionFeedback=null;
        actionsHint.text=missingCommand?MissingCommandWarning :
            actionFeedback!=null && Time.unscaledTime<actionFeedbackUntil?actionFeedback :
            lab && industry.TestingLunarite && site.EffectiveWork>0f?
                $"Эксперимент с лунитом · завершено {industry.LunariteExperiments}" :
            lab && !site.HasPower?"Новые исследования требуют питания. Открытые месторождения доступны." :
            action!=null && busy?"Анализ образцов уже выполняется." :
            (lab || site.Kind==BuildingKind.LandingPad) && industry.Samples==0?"Ожидается доставка образца астронавтом или луноходом." :
            site.Kind==BuildingKind.CargoHangar?"На склад поступают материалы со станций без подключённого конвейера.":
            lab?$"Экспериментов с лунитом: {industry.LunariteExperiments}" : site.Definition.title;
    }
}
