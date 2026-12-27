using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public sealed partial class MoonRushConstruction
{
    [SerializeField] ColonyBalance colonyBalance=new ColonyBalance();
    readonly ColonyPersonnel personnel=new ColonyPersonnel();
    static readonly BuildingKind[] StaffingOrder={BuildingKind.CommandPost,BuildingKind.OxygenStation,BuildingKind.WaterStation,
        BuildingKind.Greenhouse,BuildingKind.ScienceLab,BuildingKind.MaterialsStation,
        BuildingKind.Refinery,BuildingKind.FuelWorks};
    int staffingNeed, staffingTotal, staffingUsed;
    readonly List<ColonyPersonnel.Member> supplyRecipients=new List<ColonyPersonnel.Member>();
    readonly double[] reserves=new double[3], dailyOutput=new double[3], dailyDemand=new double[3];
    double colonyDay, expeditionStarted;
    int roverSlots;
    RectTransform colonyPanel, countryPanel;
    TextMeshProUGUI globalDayReadout;
    int shownGameDay;
    static readonly Color StatsBackground=new Color32(16,25,37,255);
    static readonly Color StatsTile=new Color32(25,43,62,255);
    static readonly Color StatsMint=new Color32(101,223,206,255);
    static readonly Color StatsRed=new Color32(244,119,128,255);
    static readonly Color StatsBlue=new Color32(123,154,178,255);
    static readonly Color StatsTrack=new Color32(43,59,76,255);
    static readonly string[] ReadoutIcons={"HudOxygen","HudFood","HudWater","HudPeople"};
    const float StatsCardWidth=434f, StatsContentWidth=882f;
    readonly StatCard[,] statsCards=new StatCard[3,4];
    readonly RectTransform[] statsPages=new RectTransform[3];
    readonly TextMeshProUGUI[] statsTabs=new TextMeshProUGUI[3];
    readonly TextMeshProUGUI[] statsNotes=new TextMeshProUGUI[3];
    readonly Image[] workforceSegments=new Image[2];
    readonly TextMeshProUGUI[] coverageWarnings=new TextMeshProUGUI[4];
    RectTransform dashboardShield;
    ScrollRect dashboardScroll;
    TextMeshProUGUI statsDay,statsProblems,autonomyValue,autonomyDetail;
    readonly List<(RectTransform root,RawImage portrait,TextMeshProUGUI text,Button locate)> staffRows=new();
    int statsTab;
    bool dashboardCameraWasEnabled;

    sealed class StatCard
    {
        internal RectTransform Root;
        internal TextMeshProUGUI Value,Production,Demand,Balance,Status;
        internal Image Produced;
    }

    sealed class Nation
    {
        internal readonly string Name, State, Spaceport, ArtPrefix, Flag;
        internal Nation(string name,string state,string spaceport,string artPrefix,string flag)
        { Name=name; State=state; Spaceport=spaceport; ArtPrefix=artPrefix; Flag=flag; }
    }
    static readonly Nation UnitedStates=new Nation("США","Флорида","Космический центр Кеннеди","","UsFlag");
    Nation nation=UnitedStates;
    bool countryChosen, flagUnlocked, expeditionComplete;
    readonly int[] reserveAlertLevels=new int[3];
    readonly double[] reserveDays={double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity};
    readonly double[] firstExhaustionDays=new double[3], forecastSupplyLevels=new double[3];
    readonly ColonyPersonnel.Member[] firstAtRisk=new ColonyPersonnel.Member[3];
    static readonly string[] resourceNames={"Продовольствие","Вода","Кислород"};

    RectTransform lunarReadouts;
    readonly TextMeshProUGUI[] lunarValues=new TextMeshProUGUI[4];
    readonly Image[] coverageLines=new Image[4];
    RectTransform shortagePanel;
    TextMeshProUGUI shortageText,shortageTitle,shortageLifetime;
    RawImage shortageIcon;
    int selectedShortage=-1;

    void CreateLunarReadouts(Transform canvas)
    {
        const float width=240f, height=57f;
        lunarReadouts=Rect("Lunar resources",canvas,Vector2.one,Vector2.one,new Vector2(-24f,-18f),new Vector2(width,302));
        var entries=new[]{"Кислород","Продовольствие","Вода","Персонал"};
        for(int i=0;i<entries.Length;i++)
        {
            var tile=Rect(entries[i],lunarReadouts,TopLeft,TopLeft,new Vector2(0,-i*63),new Vector2(width,height));
            int row=i;
            HudButton(tile,()=>OpenShortage(row));
            StatIcon(tile,ReadoutIcons[i],10,10,34);
            StatLabel(tile,entries[i],55,5,157,15,12,Muted);
            lunarValues[i]=StatLabel(tile,"0",55,18,172,25,21,Light,FontStyles.Bold);
            FitHudText(lunarValues[i],12,21);
            var track=Rect("Обеспеченность",tile,TopLeft,TopLeft,new Vector2(55,-46),new Vector2(172,5));
            Fill(track,StatsTrack).raycastTarget=false;
            coverageLines[i]=MeterFill(track,StatsMint);
            coverageWarnings[i]=StatLabel(tile,"!",215,10,16,24,17,StatsRed,FontStyles.Bold);
        }
        var stats=Rect("Colony statistics",lunarReadouts,TopLeft,TopLeft,new Vector2(0,-253),new Vector2(width,42));
        HudButton(stats,()=>SetDashboardOpen(!colonyPanel.gameObject.activeSelf));
        StatIcon(stats,"HudChart",13,9,24);
        StatLabel(stats,"Полная статистика",45,8,183,25,16,Light,FontStyles.Bold);
        shortagePanel=Rect("Дефицит ресурсов",canvas,Vector2.one,Vector2.one,new Vector2(-24,-325),new Vector2(390,286));
        Round(Fill(shortagePanel,HudSurface));
        AddHudBorder(shortagePanel);
        shortageIcon=Thumbnail(Rect("Ресурс",shortagePanel,TopLeft,TopLeft,new Vector2(14,-12),new Vector2(37,37)),null);
        shortageIcon.color=StatsMint;
        shortageTitle=StatLabel(shortagePanel,"",63,10,261,23,17,Light,FontStyles.Bold);
        shortageLifetime=StatLabel(shortagePanel,"",63,37,300,35,23,StatsRed,FontStyles.Bold);
        shortageText=Label(Stretch("Причина дефицита",shortagePanel,16,12,18,80),"",16,Light);
        FitHudText(shortageText,13,16);
        shortageText.alignment=TextAlignmentOptions.TopLeft;
        var close=Rect("Закрыть",shortagePanel,Vector2.one,Vector2.one,new Vector2(-9,-9),new Vector2(34,34));
        HudButton(close,()=>shortagePanel.gameObject.SetActive(false));
        Centered(close,"×",18,Light);
        shortagePanel.gameObject.SetActive(false);
        RefreshLunarReadouts();
    }

    double LunarShortfall(int row) => row==3?Math.Max(0,staffingNeed-staffingTotal):
        Math.Max(0,dailyDemand[row==0?2:row-1]-dailyOutput[row==0?2:row-1]);

    void OpenShortage(int row)
    {
        if(row==3 && LunarShortfall(row)<=.001) return;
        selectedShortage=row;
        CloseInspection();
        shortagePanel.gameObject.SetActive(true);
        RefreshShortage();
    }

    void RefreshShortage()
    {
        if(!shortagePanel.gameObject.activeSelf || selectedShortage<0) return;
        double deficit=LunarShortfall(selectedShortage);
        var icon=Resources.Load<Texture2D>("Dashboard/"+ReadoutIcons[selectedShortage]);
        if(shortageIcon.texture!=icon) ShowThumbnail(shortageIcon,icon);
        if(selectedShortage==3)
        {
            shortageTitle.text="Персонал";
            shortageLifetime.text=$"Не хватает: {deficit:0}";
            shortageLifetime.color=StatsRed;
            shortageText.text=$"Доступно: {staffingTotal}\nТребуется: {staffingNeed}\nНе хватает: {deficit:0}"+
                (deficit>0?"\nДоставьте работников с Земли.":"\nПотребность обеспечена.");
            return;
        }
        int resource=selectedShortage==0?2:selectedShortage-1;
        string unit=resource==1?"л":"кг";
        string advice=deficit<=.001?"Потребность обеспечена.":ResourceAdvice(resource,deficit);
        shortageTitle.text=resourceNames[resource];
        double days=DaysForResource(resource);
        shortageLifetime.text=dailyDemand[resource]<=0d?"Нет потребления":"До первой гибели · "+SurvivalDuration(days);
        shortageLifetime.color=SurvivalColor(days,dailyDemand[resource]>0d);
        FitHudText(shortageLifetime,13,23);
        shortageText.text=$"Запас: {TotalReserve(resource):0.##} {unit}\n"+
            $"Производство: {dailyOutput[resource]:0.##} {unit}/сут.\nПотребление: {dailyDemand[resource]:0.##} {unit}/сут.\n"+
            $"Дефицит: {deficit:0.##} {unit}/сут.\n"+
            $"До первого исчерпания запасов: {(dailyDemand[resource]<=0d?"нет потребления":SupplyDuration(firstExhaustionDays[resource]))}\n"+
            (firstAtRisk[resource] is ColonyPersonnel.Member first?$"Первый в зоне риска: {first.Name}\n":"")+advice;
    }

    string ResourceAdvice(int resource,double deficit)
    {
        var kind=resource==0?BuildingKind.Greenhouse:resource==1?BuildingKind.WaterStation:BuildingKind.OxygenStation;
        string advice=null;
        foreach(var site in placed)
            if(site!=null && site.Kind==kind && site.EffectiveWork<=0f)
            {
                string reason=StructureBlock(site);
                if(reason==null) continue;
                advice=$"Причина: {reason}. {SiteRemedy(site)}";
                break;
            }
        return advice??$"Причина: выработка ниже потребления. Дополнительных работающих станций: {StationsForShortfall(resource,deficit)}.";
    }

    static float Coverage(double supplied,double needed) =>
        needed>0d?(float)Math.Max(0d,Math.Min(1d,supplied/needed)):0f;

    void RefreshLunarReadouts()
    {
        if(lunarReadouts==null || !lunarReadouts.gameObject.activeSelf) return;
        for(int i=0;i<4;i++)
        {
            int resource=i==0?2:i-1;
            double stock=i==3?staffingTotal:TotalReserve(resource);
            double need=i==3?staffingNeed:dailyDemand[resource];
            double supplied=i==3?staffingTotal:dailyOutput[resource];
            bool staff=i==3;
            double remaining=staff?double.PositiveInfinity:DaysForResource(resource);
            bool shortage=staff?LunarShortfall(i)>.001:need>0d && remaining<=7d;
            string text=staff?$"{staffingTotal}/{staffingNeed}":
                $"{stock:0.#} {(resource==1?"л":"кг")}{(need>0d?" · "+SurvivalDuration(remaining):"")}";
            if(lunarValues[i].text!=text) lunarValues[i].text=text;
            Color status=staff?(shortage?StatsRed:StatsMint):SurvivalColor(remaining,need>0d);
            lunarValues[i].color=staff?Light:status;
            SetMeter(coverageLines[i],staff?Coverage(supplied,need):
                need<=0d?0f:double.IsPositiveInfinity(remaining)?1f:Mathf.Clamp01((float)(remaining/7d)));
            coverageLines[i].color=status;
            coverageWarnings[i].color=status;
            coverageWarnings[i].gameObject.SetActive(staff && shortage);
        }
        RefreshShortage();
    }

    void CreateColonyDashboard(Transform canvas)
    {
        dashboardShield=Stretch("Base statistics modal",canvas,0,0,0,0);
        Fill(dashboardShield,new Color32(4,10,17,155));
        colonyPanel=Rect("Colony dashboard",dashboardShield,Middle,Middle,Vector2.zero,new Vector2(930,720));
        Round(Fill(colonyPanel,StatsBackground));
        StatIcon(colonyPanel,"HudChart",24,18,38);
        StatLabel(colonyPanel,"Состояние базы",75,15,475,42,30,Light,FontStyles.Bold);
        statsDay=StatLabel(colonyPanel,"",25,66,260,27,17,Muted);
        statsProblems=StatLabel(colonyPanel,"",297,66,535,27,17,StatsMint);
        var close=Rect("Close statistics",colonyPanel,Vector2.one,Vector2.one,new Vector2(-19,-18),new Vector2(42,40));
        HudButton(close,()=>SetDashboardOpen(false));
        Centered(close,"×",24,Light);
        var tabs=new[]{"Ресурсы","Персонал","Инфраструктура"};
        var resources=new[]{"Кислород","Продовольствие","Вода","Электричество"};
        var personnelLabels=new[]{"Людей на Луне","Работают","Свободные работники","Не хватает работников"};
        var infrastructure=new[]{"Всего зданий","Работающие здания","Неработающие здания","Луноходы"};
        for(int tab=0;tab<3;tab++)
        {
            int index=tab;
            var button=Rect(tabs[tab],colonyPanel,TopLeft,TopLeft,new Vector2(24+tab*298,-101),new Vector2(285,38));
            HudButton(button,()=>SelectStatsTab(index));
            statsTabs[tab]=Centered(button,tabs[tab],16,Light);
        }
        var content=TravelScroll(colonyPanel,24,20,24,153,out dashboardScroll);
        for(int tab=0;tab<3;tab++)
        {
            var page=tab==0?content:Rect(tabs[tab],dashboardScroll.viewport,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
            if(tab!=0) page.anchorMax=Vector2.one;
            statsPages[tab]=page;
            if(tab==0)
            {
                var autonomy=Rect("Автономность лунной базы",page,TopLeft,TopLeft,Vector2.zero,new Vector2(882,118));
                Round(Fill(autonomy,StatsTile));
                StatIcon(autonomy,"HudChart",18,17,42);
                StatLabel(autonomy,"Автономность лунной базы",75,10,650,26,20,Light,FontStyles.Bold);
                autonomyValue=StatLabel(autonomy,"",75,38,650,39,30,StatsMint,FontStyles.Bold);
                autonomyDetail=StatLabel(autonomy,"",75,81,787,29,15,Muted);
                FitHudText(autonomyDetail,12,15);
            }
            for(int i=0;i<4;i++)
            {
                string icon=tab==0?(i==3?"Power":ReadoutIcons[i]):tab==1?"HudPeople":i==3?"Rover":"HudChart";
                string title=tab==0?resources[i]:tab==1?personnelLabels[i]:infrastructure[i];
                statsCards[tab,i]=CreateStatCard(page,i,title,icon,tab==0);
            }
            if(tab==1)
            {
                StatLabel(page,"Распределение персонала",0,250,StatsContentWidth,31,20,Light,FontStyles.Bold);
                var track=Rect("Распределение",page,TopLeft,TopLeft,new Vector2(0,-292),new Vector2(StatsContentWidth,16));
                Fill(track,StatsTrack);
                workforceSegments[0]=MeterFill(track,StatsMint);
                workforceSegments[1]=MeterFill(track,StatsBlue);

            }
            float notesY=tab==0?620:tab==1?321:250;
            statsNotes[tab]=StatLabel(page,"",0,notesY,StatsContentWidth-12,44,16,Light);
            WrapText(statsNotes[tab]);
        }
        SelectStatsTab(0);
        colonyPanel.gameObject.SetActive(false);
        dashboardShield.gameObject.SetActive(false);
    }

    void SelectStatsTab(int selected)
    {
        statsTab=selected;
        for(int i=0;i<statsPages.Length;i++)
        {
            statsPages[i].gameObject.SetActive(i==selected);
            statsTabs[i].transform.parent.GetComponent<Image>().color=i==selected?StatsMint:StatsTile;
            statsTabs[i].color=i==selected?StatsBackground:Light;
        }
        dashboardScroll.content=statsPages[selected];
        dashboardScroll.StopMovement();
        dashboardScroll.content.anchoredPosition=Vector2.zero;
        dashboardScroll.verticalNormalizedPosition=1f;
        RefreshColonyDashboard();
    }

    void SetDashboardOpen(bool open)
    {
        if(colonyPanel.gameObject.activeSelf==open) return;
        if(travelControls!=null)
        {
            if(open) dashboardCameraWasEnabled=travelControls.enabled;
            travelControls.enabled=!open && dashboardCameraWasEnabled;
        }
        dashboardShield.gameObject.SetActive(open);
        colonyPanel.gameObject.SetActive(open);
        if(open)
        {
            CloseSubjectProfile();
            shortagePanel.gameObject.SetActive(false);
            dashboardShield.SetAsLastSibling();
            UpdateStatisticsScale();
            SelectStatsTab(statsTab);
        }
    }

    void UpdateStatisticsScale()
    {
        if(colonyPanel==null || !colonyPanel.gameObject.activeSelf || hudCanvas==null) return;
        float canvasScale=Mathf.Max(.01f,hudCanvas.scaleFactor);
        float scale=StatisticsScale(Screen.width,Screen.height,canvasScale);
        if(!Mathf.Approximately(colonyPanel.localScale.x,scale))
            colonyPanel.localScale=Vector3.one*scale;
    }

    static float StatisticsScale(float width,float height,float canvasScale) =>
        Mathf.Min(1.4f,Mathf.Min(width*.94f/(930f*canvasScale),height*.94f/(720f*canvasScale)));

    StatCard CreateStatCard(RectTransform page,int index,string title,string icon,bool detailed)
    {
        const float height=112f;
        Vector2 offset=detailed?new Vector2(0,-130f-index*121f):new Vector2(index%2*448,-(index/2)*(height+14));
        var card=Rect(title,page,TopLeft,TopLeft,offset,new Vector2(detailed?StatsContentWidth:StatsCardWidth,height));
        Round(Fill(card,StatsTile));
        StatIcon(card,icon,17,14,39);
        StatLabel(card,title,69,11,343,29,18,Light,FontStyles.Bold);
        var result=new StatCard{Root=card,Value=StatLabel(card,"0",69,39,343,37,29,Light,FontStyles.Bold)};
        if(!detailed) return result;
        result.Production=StatLabel(card,"",70,83,225,19,14,StatsMint);
        result.Demand=StatLabel(card,"",303,83,225,19,14,StatsBlue);
        result.Balance=StatLabel(card,"",533,83,330,21,15,Light,FontStyles.Bold);
        var track=Rect("Запас времени",card,TopLeft,TopLeft,new Vector2(70,-77),new Vector2(792,4));
        Fill(track,StatsTrack).raycastTarget=false;
        result.Produced=MeterFill(track,StatsMint);
        result.Status=StatLabel(card,"",518,18,344,49,26,Muted,FontStyles.Bold);
        result.Status.alignment=TextAlignmentOptions.MidlineRight;
        FitHudText(result.Status,15,26);
        return result;
    }

    TextMeshProUGUI StatLabel(RectTransform parent,string title,float x,float y,float width,float height,
        int size,Color color,FontStyles style=FontStyles.Normal) =>
        Label(Rect(title,parent,TopLeft,TopLeft,new Vector2(x,-y),new Vector2(width,height)),title,size,color,style);

    void StatIcon(RectTransform parent,string icon,float x,float y,float size)
    {
        var image=Picture(Rect(icon,parent,TopLeft,TopLeft,new Vector2(x,-y),new Vector2(size,size)),
            Resources.Load<Texture2D>("Dashboard/"+icon));
        image.color=StatsMint;
        image.raycastTarget=false;
    }

    Image MeterFill(RectTransform track,Color color)
    {
        var rect=Rect("Заполнение",track,Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero);
        rect.anchorMax=new Vector2(0f,1f);
        var fill=Fill(rect,color);
        fill.raycastTarget=false;
        return fill;
    }

    static void SetMeter(Image fill,float fraction,float start=0f)
    {
        var rect=fill.rectTransform;
        var min=new Vector2(start,0f);
        var max=new Vector2(start+fraction,1f);
        if(rect.anchorMin!=min) rect.anchorMin=min;
        if(rect.anchorMax!=max) rect.anchorMax=max;
        if(fill.gameObject.activeSelf!=(fraction>0f)) fill.gameObject.SetActive(fraction>0f);
    }

    void CreateCountrySelection(Transform canvas)
    {
        countryPanel=Stretch("Choose expedition country",canvas,0,0,0,0);
        Fill(countryPanel,new Color(.025f,.047f,.073f,.94f));
        var panel=Rect("United States",countryPanel,Middle,Middle,Vector2.zero,new Vector2(510,260));
        Fill(panel,HudSurface);
        Label(Stretch("Country heading",panel,24,141,24,18),$"Выбор страны\n{nation.Spaceport}\n{nation.State} · {nation.Name}",24,Light);
        var start=Rect("Start USA colony",panel,Bottom,Bottom,new Vector2(0,20),new Vector2(300,44));
        HudButton(start,StartNewWorld);
        Centered(start,$"Новая игра · {nation.Name}",17,Light);
        var load=Rect("Load lunar world",panel,Bottom,Bottom,new Vector2(0,68),new Vector2(300,42));
        HudButton(load,LoadLatestWorld);
        CollectWorldChoices();
        worldLoadLabel=Centered(load,"Загрузить сохранение",17,Light);
        worldSaveDate=Centered(Rect("Save timestamp",panel,Bottom,Bottom,new Vector2(0,115),
            new Vector2(400,22)),"",14,Muted);
        UpdateWorldChoiceLabel();
        if(worldChoices.Count>1)
        {
            var next=Rect("Other saved world",panel,Bottom,Bottom,new Vector2(178,68),new Vector2(45,42));
            HudButton(next,CycleWorldChoice);
            Centered(next,"›",22,Light);
        }
        load.gameObject.SetActive(worldChoices.Count>0);
        PortObject(panel,nation.Flag,"National flag",new Vector2(464,95),new Vector2(46,24));
    }

    static int CrewRequirement(BuildingKind kind) => kind switch
    {
        BuildingKind.CommandPost or BuildingKind.WaterStation or BuildingKind.Greenhouse or BuildingKind.OxygenStation => 1,
        BuildingKind.MaterialsStation or BuildingKind.Refinery or BuildingKind.FuelWorks => 4,
        BuildingKind.ScienceLab or BuildingKind.ResearchModule => 6,
        _ => 0
    };

    internal static double ForecastReserve(double reserve,double dailyNet,double days) => Math.Max(0,reserve+days*dailyNet);

    void TickColony(float seconds)
    {
        double days=seconds/Math.Max(1,colonyBalance.secondsPerDay);
        staffingNeed=staffingTotal=staffingUsed=0;
        Array.Clear(dailyOutput,0,3);
        foreach(var member in personnel.Members)
        {
            member.Assignment=null;
            member.Workplace=null;
            member.Worksite=null;
            if(member.Arrival>=0 && !member.Lost) staffingTotal++;
        }
        int population=staffingTotal;
        if(population>0 && !flagUnlocked)
        {
            flagUnlocked=true;
            expeditionStarted=colonyDay;
            RefreshButtons();
        }
        roverSlots=0;
        int rovers=0, managed=0, activeManaged=0, coordinators=0;
        bool command=false;
        bool workingLab=false;
        foreach(var site in placed)
        {
            if(site==null) continue;
            var rule=CrewRequirement(site.Kind);
            site.AssignedWorkers=0;
            site.RequiredWorkers=rule;
            site.DispatcherMissing=false;
            site.MissingLaboratory=BuildingInstance.NeedsLaboratory(site.Kind);
            site.CommandUnavailable=false;
            site.StaffEfficiency=rule==0?1f:0f;
            staffingNeed+=rule;
            if(rule>0) managed++;
            if(site.Kind==BuildingKind.CargoHangar && site.HasPower) rovers+=LunarColonyOperations.HangarCapacity;
        }

        // A worker can take any station or coordination shift.
        foreach(var kind in StaffingOrder)
        foreach(var site in placed)
        {
            if(site==null || site.Kind!=kind || !site.HasPower) continue;
            int required=CrewRequirement(kind);
            if(site.MissingLaboratory && !workingLab) continue;
            int coordination=kind==BuildingKind.CommandPost?0:Math.Max(0,(activeManaged+3)/3-coordinators);
            if(kind!=BuildingKind.CommandPost && (!command || staffingTotal-staffingUsed<required+coordination))
            {
                site.DispatcherMissing=!command || coordination>0 && staffingTotal-staffingUsed>=required;
                continue;
            }
            if(staffingTotal-staffingUsed<required) continue;
            coordinators+=Assign(coordination,"Координация базы",BuildingKind.CommandPost);
            site.AssignedWorkers=Assign(required,site.Definition.title,kind,site);
            site.MissingLaboratory=false;
            site.StaffEfficiency=1f;
            if(kind==BuildingKind.ScienceLab || kind==BuildingKind.ResearchModule) workingLab=true;
            activeManaged++;
            if(kind==BuildingKind.CommandPost) command=true;
        }
        rovers=Math.Min(rovers,delivery.ConstructionRobots);
        foreach(var site in placed)
        {
            if(site==null) continue;
            if(BuildingInstance.NeedsLaboratory(site.Kind)) site.MissingLaboratory=!workingLab;
            site.CommandUnavailable=!command && ColonyPowerNetwork.NeedsCommand(site.Kind) &&
                site.Kind is not (BuildingKind.CommandPost or BuildingKind.SolarStation);
        }
        int perDispatcher=Math.Max(1,colonyBalance.roversPerDispatcher);
        staffingNeed+=(managed+2)/3+(rovers+perDispatcher-1)/perDispatcher;
        if(command)
        {
            Assign(Math.Max(0,(activeManaged+2)/3-coordinators),"Координация базы",BuildingKind.CommandPost);
            roverSlots=Math.Min(rovers,Assign((rovers+perDispatcher-1)/perDispatcher,
                "Управление луноходами",BuildingKind.CommandPost)*perDispatcher);
        }
        if(operations!=null) operations.RoverLimit=roverSlots;

        foreach(var site in placed)
        {
            if(site==null) continue;
            float effective=site.EffectiveWork;
            switch(site.Kind)
            {
                case BuildingKind.Greenhouse: dailyOutput[0]+=effective*colonyBalance.greenhouseCapacity*colonyBalance.foodPerPerson; break;
                case BuildingKind.WaterStation: dailyOutput[1]+=effective*colonyBalance.waterCapacity*colonyBalance.waterPerPerson; break;
                case BuildingKind.OxygenStation: dailyOutput[2]+=effective*colonyBalance.oxygenCapacity*colonyBalance.oxygenPerPerson; break;
            }
        }
        SyncServiceRecovery();
        dailyDemand[0]=population*colonyBalance.foodPerPerson;
        dailyDemand[1]=population*colonyBalance.waterPerPerson;
        dailyDemand[2]=population*colonyBalance.oxygenPerPerson;
        double requestedDays=days;
        if(days>0)
            for(int i=0;i<3;i++)
            {
                double rate=population>0?(dailyDemand[i]-dailyOutput[i])/population:0d;
                double cap=DailyRation(i)+Math.Max(0d,rate)*requestedDays;
                AllocateSupplies(i,cap);
                if(rate<=1e-8) continue;
                foreach(var member in supplyRecipients)
                {
                    double available=member.Supplies[i]/rate;
                    double elapsedWithoutSupply=available>0d?0d:member.DaysWithoutSupply[i];
                    days=Math.Min(days,available+Math.Max(0d,SurvivalDays(i)-elapsedWithoutSupply));
                }
            }
        colonyDay+=days;
        delivery.ColonyDay=colonyDay;
        int day=(int)Math.Floor(colonyDay)+1;
        if(globalDayReadout!=null && shownGameDay!=day)
        {
            shownGameDay=day;
            globalDayReadout.text=$"Сутки {day}";
        }
        if(!expeditionComplete && flagUnlocked && colonyDay-expeditionStarted>=colonyBalance.expeditionDays)
        {
            expeditionComplete=true;
            ArchiveNotice(NoticeKind.Positive,"Центр управления полётами\nЗавершён двухлетний этап американской лунной экспедиции.");
        }
        Dictionary<ColonyPersonnel.Member,string> casualties=null;
        if(requestedDays>0)
            for(int i=2;i>=0;i--)
            {
                double deficit=dailyDemand[i]-dailyOutput[i];
                double rate=population>0?deficit/population:0d;
                if(deficit<0d) reserves[i]-=deficit*days;
                foreach(var member in supplyRecipients)
                {
                    double previous=member.Supplies[i];
                    if(rate<=1e-8 || previous>0d) member.DaysWithoutSupply[i]=0d;
                    if(rate<=1e-8) continue;
                    double available=previous/rate;
                    member.Supplies[i]=Math.Max(0d,previous-rate*days);
                    if(member.Lost || casualties?.ContainsKey(member)==true || available>days+1e-8 ||
                        i==2 && previous>0d && available+1e-8>=days) continue;
                    member.DaysWithoutSupply[i]+=Math.Max(0d,days-available);
                    if(member.DaysWithoutSupply[i]+1e-8<SurvivalDays(i)) continue;
                    casualties??=new Dictionary<ColonyPersonnel.Member,string>();
                    casualties.Add(member,SupplyDeathCause(i));
                }
            }
        if(casualties!=null)
        {
            foreach(var casualty in casualties) ReportSurvivalDeath(casualty.Key,casualty.Value);
            TickColony((float)((requestedDays-days)*Math.Max(1,colonyBalance.secondsPerDay)));
            return;
        }
        if(requestedDays>0)
            for(int i=0;i<3;i++) AllocateSupplies(i,DailyRation(i));
        int escalation=0;
        var replenished=new List<string>();
        for(int i=0;i<3;i++)
        {
            reserveDays[i]=ForecastSupplyDays(i,population);
            int next=ReserveAlertLevel(reserveDays[i]);
            if(next>reserveAlertLevels[i]) escalation=Math.Max(escalation,next);
            if(population>0 && next==0 && reserveAlertLevels[i]>0) replenished.Add(resourceNames[i]);
            reserveAlertLevels[i]=next;
        }
        if(replenished.Count>0)
            Notify(NoticeKind.Positive,"Служба снабжения\nЗапасы пополнены: "+string.Join(", ",replenished));
        if(escalation>0)
        {
            var alert=new System.Text.StringBuilder();
            for(int i=0;i<reserveAlertLevels.Length;i++)
                if(reserveAlertLevels[i]>0)
                    alert.Append($"\n• {resourceNames[i]} — до первой гибели {SurvivalDuration(reserveDays[i])}");
            alert.Append("\n\nНеобходимо восстановить производство или организовать доставку ресурсов с Земли.");
            if(escalation==2)
            {
                ArchiveNotice(NoticeKind.Emergency,"Служба снабжения\n"+alert.ToString().TrimStart(),title:"Критически низкие запасы");
                Notify(NoticeKind.Emergency,"Служба снабжения\nКритически низкие запасы."+alert);
            }
            else Notify(NoticeKind.Warning,"Служба снабжения\nЗапасы подходят к концу."+alert);
        }
        RefreshLunarReadouts();
        RefreshColonyDashboard();

        int Assign(int need,string workplace,BuildingKind kind,BuildingInstance site=null)
        {
            int count=0;
            foreach(var member in personnel.Members)
            {
                if(count>=need) break;
                if(member.Arrival<0 || member.Lost || member.Assignment!=null) continue;
                member.Assignment=workplace;
                member.Workplace=kind;
                member.Worksite=site;
                count++;
            }
            staffingUsed+=count;
            return count;
        }
    }

    string BuildingWorkDetail(BuildingInstance site)
    {
        var rule=CrewRequirement(site.Kind);
        var output=site.Kind switch
        {
            BuildingKind.Greenhouse=>(colonyBalance.greenhouseCapacity*colonyBalance.foodPerPerson,"кг еды/сут."),
            BuildingKind.WaterStation=>(colonyBalance.waterCapacity*colonyBalance.waterPerPerson,"л воды/сут."),
            BuildingKind.OxygenStation=>(colonyBalance.oxygenCapacity*colonyBalance.oxygenPerPerson,"кг кислорода/сут."),
            BuildingKind.MaterialsStation=>(site.Definition.productionPerMinute*colonyBalance.secondsPerDay/60f,"ед. лунита/сут."),
            BuildingKind.Refinery=>(colonyBalance.refineryPerMinute*colonyBalance.secondsPerDay/60f,"ед. концентрата/сут."),
            BuildingKind.FuelWorks=>(colonyBalance.fuelPerMinute*colonyBalance.secondsPerDay/60f,"ед. топлива/сут."),
            BuildingKind.ScienceLab=>(colonyBalance.secondsPerDay/Mathf.Max(1f,colonyBalance.lunariteDiscoverySeconds),"исследований/сут."),
            BuildingKind.ResearchModule=>(colonyBalance.secondsPerDay/Mathf.Max(1f,colonyBalance.lunariteDiscoverySeconds)*1f,"исследований/сут."),
            _=>(0f,"")
        };
        string detail=rule==0?"\nПерсонал не требуется":$"\nРаботники: {site.AssignedWorkers} из {rule}";
        if(site.MissingLaboratory) detail+="\nНеобходима работающая научная лаборатория.";
        if(!site.HasPower) detail+="\nНет электропитания.";
        else if(site.DispatcherMissing) detail+="\nНет координации с командным пунктом.";
        else if(site.AssignedWorkers<rule) detail+=$"\nНе хватает работников: {rule-site.AssignedWorkers}.";
        if(site.Kind==BuildingKind.MaterialsStation) detail+=$"\nЭффективность добычи: {site.ProductionMultiplier:P0}";
        if(output.Item1<=0f) return detail;
        double actual=output.Item1*site.EffectiveWork*site.ProductionMultiplier;
        if(site.Kind is BuildingKind.FuelWorks or BuildingKind.Refinery)
            actual=industry.FactoryRate(site)*colonyBalance.secondsPerDay;
        if((site.Kind is BuildingKind.ScienceLab or BuildingKind.ResearchModule) &&
            (industry.EarthResearch || industry.ResearchRemaining<=0)) actual=0;
        return detail+$"\nВыпуск {actual:F1} из {output.Item1:F1} {output.Item2}";
    }

    readonly System.Text.StringBuilder dashboardProblems=new(), dashboardStopped=new();

    void RefreshColonyDashboard()
    {
        if(colonyPanel==null || !colonyPanel.gameObject.activeSelf) return;
        bool started=placed.Count>0 || staffingTotal>0;
        var problems=dashboardProblems.Clear();
        var stopped=dashboardStopped.Clear();
        bool hasCommand=CommandPost()!=null;
        int problemCount=0, working=0, offline=0;
        double powerBalance=colonyPowerGeneration-colonyPowerDemand;
        if(powerBalance<-.001)
            Problem($"Электричество · Дефицит мощности {Math.Abs(powerBalance):0.##} кВт. Восстановите питание или добавьте генерацию.");
        int missing=Math.Max(0,staffingNeed-staffingTotal);
        if(missing>0) Problem($"Персонал · Не хватает {missing}. Доставьте работников с Земли.");

        for(int i=0;i<3;i++)
        {
            double deficit=dailyDemand[i]-dailyOutput[i];
            if(dailyDemand[i]>0d && DaysForResource(i)<3d)
                Problem($"{resourceNames[i]} · До первой гибели {SurvivalDuration(DaysForResource(i))}. {ResourceAdvice(i,deficit)}");
        }

        foreach(var site in placed)
        {
            if(site==null || !site.isActiveAndEnabled || site.Kind==BuildingKind.UnitedStatesFlag) continue;
            string reason=StructureBlock(site,hasCommand);
            if(site.EffectiveWork>0f && string.IsNullOrEmpty(reason)) { working++; continue; }
            offline++;
            if(string.IsNullOrEmpty(reason))
                reason=!site.HasPower?PowerIssue(site):"Работа приостановлена";
            stopped.AppendLine(site.Definition.title+" — "+reason);
            Problem(site.Definition.title+" · "+reason+". "+SiteRemedy(site));
        }

        statsDay.text=$"Сутки {(int)Math.Floor(colonyDay)+1}";
        statsProblems.text=problemCount>0?$"Проблемы · {problemCount}":
            started?"Проблемы не обнаружены":"База ещё не построена";
        statsProblems.color=problemCount>0?StatsRed:started?StatsMint:Muted;

        float notesTop;
        if(statsTab==0)
        {
            UpdateAutonomy();
            var power=statsCards[0,3];
            power.Value.text=$"{colonyPowerGeneration:0.##} кВт";
            power.Production.text=$"Выработка   {colonyPowerGeneration:0.##} кВт";
            power.Demand.text=$"Потребность   {colonyPowerDemand:0.##} кВт";
            power.Balance.text=$"Баланс мощности   {Signed(powerBalance)} кВт";
            power.Balance.color=powerBalance<-.001?StatsRed:powerBalance>.001?StatsMint:Light;
            power.Status.text=powerBalance<-.001?$"Дефицит {Math.Abs(powerBalance):0.##} кВт":
                powerBalance>.001?$"Резерв {powerBalance:0.##} кВт":"";
            power.Status.color=powerBalance<-.001?StatsRed:Muted;
            power.Produced.transform.parent.gameObject.SetActive(false);
            SetNotes(0,problemCount>0?"Актуальные проблемы"+(char)10+problems.ToString().TrimEnd():"");
            notesTop=620f;
        }
        else if(statsTab==1)
        {
            int work=Math.Min(staffingTotal,Math.Max(0,staffingUsed));
            int free=staffingTotal-work;
            statsCards[1,0].Value.text=staffingTotal.ToString();
            statsCards[1,1].Value.text=work.ToString();
            statsCards[1,2].Value.text=free.ToString();
            statsCards[1,3].Value.text=missing.ToString();
            statsCards[1,3].Value.color=missing>0?StatsRed:Light;
            float workPart=Coverage(work,staffingTotal);
            SetMeter(workforceSegments[0],workPart);
            SetMeter(workforceSegments[1],Coverage(free,staffingTotal),workPart);
            SetNotes(1,$"<color=#65DFCE>Работают {work}</color>     <color=#7B9AB2>Свободны {free}</color>");
            int staffCount=RefreshStaffRows();
            notesTop=staffCount>0?373f+staffCount*76f-44f:321f;
        }
        else
        {
            statsCards[2,0].Value.text=(working+offline).ToString();
            statsCards[2,1].Value.text=working.ToString();
            statsCards[2,2].Value.text=offline.ToString();
            statsCards[2,2].Value.color=offline>0?StatsRed:Light;
            statsCards[2,3].Value.text=delivery.ConstructionRobots.ToString();
            SetNotes(2,offline>0?"Неработающие здания\n"+stopped.ToString().TrimEnd():"");
            notesTop=250f;
        }

        var notes=statsNotes[statsTab];
        statsPages[statsTab].sizeDelta=new Vector2(0,notesTop+(notes.gameObject.activeSelf?notes.rectTransform.sizeDelta.y+12f:0f));

        void Problem(string text)
        {
            problemCount++;
            problems.Append("• ").AppendLine(text);
        }
    }

    void SetNotes(int tab,string text)
    {
        var notes=statsNotes[tab];
        bool show=text.Length>0;
        if(notes.gameObject.activeSelf!=show) notes.gameObject.SetActive(show);
        if(!show || notes.text==text) return;
        notes.text=text;
        float width=notes.rectTransform.sizeDelta.x;
        float height=MeasureLabel(notes,text,width).y;
        notes.rectTransform.sizeDelta=new Vector2(width,Mathf.Max(28f,Mathf.Ceil(height)+8f));
    }

    readonly int[] sortedResources={0,1,2};
    double DaysForResource(int resource) => reserveDays[resource];

    readonly List<double> forecastBalances=new List<double>();

    double ForecastSupplyDays(int resource,int population)
    {
        double rate=population>0?(dailyDemand[resource]-dailyOutput[resource])/population:0d;
        firstAtRisk[resource]=null;
        if(rate<=1e-8)
        {
            firstExhaustionDays[resource]=double.PositiveInfinity;
            forecastSupplyLevels[resource]=0d;
            return double.PositiveInfinity;
        }
        forecastBalances.Clear();
        foreach(var member in personnel.Members)
            if(member.Arrival>=0 && !member.Lost) forecastBalances.Add(member.Supplies[resource]);
        double level=ForecastSharedSupplyLevel(forecastBalances,reserves[resource]);
        forecastSupplyLevels[resource]=level;
        firstExhaustionDays[resource]=level/rate;
        double earliestDeath=double.PositiveInfinity;
        foreach(var member in personnel.Members)
        {
            if(member.Arrival<0 || member.Lost) continue;
            double remaining=TimeToSupplyDeath(member.Supplies[resource],
                member.DaysWithoutSupply[resource],level,rate,SurvivalDays(resource));
            if(remaining>=earliestDeath) continue;
            earliestDeath=remaining;
            firstAtRisk[resource]=member;
        }
        return earliestDeath;
    }

    // Shared stock raises the lowest personal balances first, like AllocateSupplies.
    internal static double ForecastSharedSupplyLevel(List<double> balances,double stock)
    {
        if(balances.Count==0) return 0d;
        balances.Sort();
        double level=balances[0];
        for(int count=1;count<balances.Count;count++)
        {
            double cost=(balances[count]-level)*count;
            if(stock<=cost) return level+stock/count;
            stock-=cost;
            level=balances[count];
        }
        return level+stock/balances.Count;
    }

    internal static double TimeToSupplyDeath(double personal,double elapsedWithoutSupply,
        double sharedLevel,double dailyRate,double grace)
    {
        if(dailyRate<=1e-8) return double.PositiveInfinity;
        double available=Math.Max(personal,sharedLevel);
        return available/dailyRate+Math.Max(0d,grace-(available>0d?0d:elapsedWithoutSupply));
    }

    static string SurvivalDuration(double days) => days<=0d?"0 ч":SupplyDuration(days);

    static Color SurvivalColor(double days,bool hasDemand) =>
        !hasDemand?Light:ReserveAlertLevel(days)==2?StatsRed:ReserveAlertLevel(days)==1?NoticeYellow:StatsMint;

    static string SupplyDuration(double days) => double.IsPositiveInfinity(days)?"Самообеспечение":
        days<=0d?"запас исчерпан":days<1d/24d?"меньше часа":
        days<1d?$"{Math.Floor(days*24):0} ч":$"{Math.Floor(days*10)/10:0.#} сут.";

    void UpdateAutonomy()
    {
        Array.Sort(sortedResources,(a,b)=>
        {
            int order=DaysForResource(a).CompareTo(DaysForResource(b));
            return order!=0?order:a.CompareTo(b);
        });
        int first=sortedResources[0];
        double minimum=DaysForResource(first);
        bool hasDemand=dailyDemand[0]>0d || dailyDemand[1]>0d || dailyDemand[2]>0d;
        autonomyValue.text=!hasDemand?"Нет потребления":double.IsPositiveInfinity(minimum)?"∞ · Самообеспечение":SupplyDuration(minimum);
        autonomyValue.color=SurvivalColor(minimum,hasDemand);
        autonomyDetail.text=(double.IsPositiveInfinity(minimum)?"":$"До первой гибели · {resourceNames[first].ToLowerInvariant()}. ")+
            "При текущем производстве и потреблении.";
        double maximum=0d;
        for(int i=0;i<3;i++)
        {
            double days=DaysForResource(i);
            if(!double.IsPositiveInfinity(days)) maximum=Math.Max(maximum,days);
        }
        for(int row=0;row<3;row++)
        {
            int resource=sortedResources[row];
            var card=statsCards[0,resource==2?0:resource+1];
            card.Root.anchoredPosition=new Vector2(0,-130f-row*121f);
            double days=DaysForResource(resource), balance=dailyOutput[resource]-dailyDemand[resource];
            bool limiting=row==0 && !double.IsPositiveInfinity(days);
            string unit=resource==1?"л":"кг";
            card.Value.text=$"{TotalReserve(resource):0.##} {unit}";
            card.Production.text=$"Производство {dailyOutput[resource]:0.##} {unit}/сут.";
            card.Demand.text=$"Потребление {dailyDemand[resource]:0.##} {unit}/сут.";
            card.Balance.text=$"Суточный баланс {Signed(balance)} {unit}";
            card.Balance.color=Light;
            card.Status.text=dailyDemand[resource]<=0d?"Нет потребления":double.IsPositiveInfinity(days)?
                "Самообеспечение":SurvivalDuration(days)+(limiting?"\nДо первой гибели":"");
            card.Status.color=SurvivalColor(days,dailyDemand[resource]>0d);
            card.Produced.color=card.Status.color;
            SetMeter(card.Produced,dailyDemand[resource]<=0d?0f:double.IsPositiveInfinity(days)?1f:Coverage(days,maximum));
        }
    }

    int RefreshStaffRows()
    {
        int count=0;
        for(int pass=0;pass<2;pass++)
        foreach(var member in personnel.Members)
        {
            if(member.Arrival<0 || member.Lost!=(pass==1)) continue;
            if(count==staffRows.Count)
            {
                int index=count;
                var row=Rect("Сотрудник",statsPages[1],TopLeft,TopLeft,new Vector2(0,-373f-index*76f),new Vector2(StatsContentWidth,70));
                HudButton(row,()=>OpenRosterSubject(index));
                var portrait=Thumbnail(Rect("Портрет",row,TopLeft,TopLeft,new Vector2(9,-7),new Vector2(55,56)),null);
                var text=StatLabel(row,"",76,6,705,56,16,Light);
                FitHudText(text,13,16);
                var locate=Rect("Найти на карте",row,TopLeft,TopLeft,new Vector2(810,-12),new Vector2(58,46));
                var locateButton=HudButton(locate,()=>OpenRosterSubject(index));
                StatIcon(locate,"HudLocate",16,10,26);
                staffRows.Add((row,portrait,text,locateButton));
            }
            var item=staffRows[count++];
            item.root.gameObject.SetActive(true);
            item.root.GetComponent<Image>().color=member.Lost?new Color32(53,53,56,255):StatsTile;
            var photo=CrewPortrait(member);
            if(item.portrait.texture!=photo) ShowThumbnail(item.portrait,photo);
            item.portrait.material=member.Lost?MemorialMaterial():null;
            item.locate.gameObject.SetActive(!member.Lost);
            item.text.color=member.Lost?Color.gray:Light;
            string job=member.Assignment??"Свободный работник";
            string activity=member.Lost?member.DeathCause:operations?.WorkerActivity(member)??"Ожидает назначения";
            item.text.text=$"{member.Name} · {(member.Lost?"Погиб":job)}\n{activity}";
        }
        for(int i=count;i<staffRows.Count;i++) staffRows[i].root.gameObject.SetActive(false);
        return count;
    }

    void OpenRosterSubject(int index)
    {
        foreach(bool lost in new[]{false,true})
        foreach(var member in personnel.Members)
        {
            if(member.Arrival<0 || member.Lost!=lost || index--!=0) continue;
            SetDashboardOpen(false);
            OpenSubjectProfile(member,default,!lost);
            return;
        }
    }

    static string PowerIssue(BuildingInstance site) => site.PowerStatus switch
    {
        BuildingPowerStatus.Disconnected=>"Нет подключения к сети",
        BuildingPowerStatus.SwitchedOff=>"Подача электричества отключена",
        _=>"Недостаточно электроэнергии"
    };

    string SiteRemedy(BuildingInstance site)
    {
        if(BuildingMissingCommand(site)) return "Постройте командный пункт.";
        if(site.CommandUnavailable) return "Восстановите работу командного пункта.";
        if(site.MissingLaboratory) return "Запустите научную лабораторию.";
        if(!site.HasPower) return site.PowerStatus==BuildingPowerStatus.Disconnected?"Подключите здание к сети.":
            site.PowerStatus==BuildingPowerStatus.SwitchedOff?"Включите питание.":"Восстановите электроснабжение.";
        if(site.AssignedWorkers<site.RequiredWorkers || site.DispatcherMissing) return "Обеспечьте здание работниками.";
        return "Проверьте условия работы здания.";
    }

    int StationsForShortfall(int resource,double shortfall)
    {
        var (kind,capacity)=resource switch
        {
            0=>(BuildingKind.Greenhouse,colonyBalance.greenhouseCapacity*colonyBalance.foodPerPerson),
            1=>(BuildingKind.WaterStation,colonyBalance.waterCapacity*colonyBalance.waterPerPerson),
            _=>(BuildingKind.OxygenStation,colonyBalance.oxygenCapacity*colonyBalance.oxygenPerPerson)
        };
        int working=0;
        foreach(var site in placed)
            if(site!=null && site.Kind==kind && site.EffectiveWork>0f) working++;
        double output=working>0?dailyOutput[resource]/working:capacity;
        return (int)Math.Ceiling(shortfall/Math.Max(.001,output));
    }

    readonly HashSet<string> sentGuidance=new HashSet<string>();
    readonly HashSet<string> currentProblems=new HashSet<string>();
    readonly HashSet<string> previousProblems=new HashSet<string>();

    string StructureBlock(BuildingInstance site) => StructureBlock(site,CommandPost()!=null);

    string StructureBlock(BuildingInstance site,bool hasCommand)
    {
        if(!ColonyPowerNetwork.NeedsCommand(site.Kind)) return null;
        if(!hasCommand) return "Необходим командный пункт";
        if(site.CommandUnavailable) return "Командный пункт не работает";
        if(site.MissingLaboratory) return "Необходима работающая научная лаборатория";
        if(!site.HasPower) return site.PowerStatus==BuildingPowerStatus.Disconnected?
            "Сооружение не подключено к сети":"Недостаточно электроэнергии";
        if(site.DispatcherMissing) return "Нет работников для координации";
        if(site.AssignedWorkers<site.RequiredWorkers) return "Недостаточно сотрудников";
        return industry.ProductionBlock(site);
    }

    readonly HashSet<BuildingInstance> stoppedServices=new();
    int previouslyReadyRovers;
    readonly List<string> restoredServices=new();

    void SyncServiceRecovery()
    {
        stoppedServices.RemoveWhere(site=>site==null || !placed.Contains(site));
        restoredServices.Clear();
        foreach(var site in placed)
        {
            if(site==null || site.Kind is not (BuildingKind.OxygenStation or BuildingKind.CargoHangar or
                BuildingKind.ScienceLab or BuildingKind.ResearchModule)) continue;
            bool working=site.Kind==BuildingKind.CargoHangar?site.HasPower:site.EffectiveWork>0f;
            if(!working) stoppedServices.Add(site);
            else if(stoppedServices.Remove(site)) restoredServices.Add(site.Kind switch
            {
                BuildingKind.OxygenStation=>"Кислородная станция возобновила работу",
                BuildingKind.CargoHangar=>"Ангар подключён к сети",
                _=>"Исследовательский центр готов к работе"
            });
        }
        int ready=operations?.ReadyRovers??0;
        if(ready>previouslyReadyRovers)
            restoredServices.Add(ready==1?"Луноход готов к выполнению заданий":$"Луноходы готовы к работе: {ready}");
        previouslyReadyRovers=ready;
        if(restoredServices.Count>0) Notify(NoticeKind.Positive,FormatSites(restoredServices));
    }

    void UpdateColonyGuidance()
    {
        if(delivery.Number==0)
            Advise("first","Для основания лунной базы рекомендуем построить следующие сооружения:\n\n"+
                "• Командный пункт — для управления работой лунной базы.\n\n"+
                "• Шлюз — для безопасного перехода экипажа с поверхности Луны внутрь базы.\n\n"+
                "• Жилой модуль — для проживания и отдыха сотрудников.\n\n"+
                "• Солнечная электростанция — для обеспечения сооружений электроэнергией.\n\n"+
                "Не забудьте доставить запасы продовольствия, воды и кислорода для экипажа. "+
                $"За первую высадку предусмотрено {Cash(LunarEconomy.Grants[0].amount)}.");

        var command=CommandPost();
        bool hasAirlock=false, connectedAirlock=false;
        bool habitat=false, hangar=false, poweredColony=false;
        currentProblems.Clear();
        foreach(var site in placed)
        {
            if(site==null || !site.isActiveAndEnabled) continue;
            if(site.Kind==BuildingKind.AirlockCapsule)
            {
                hasAirlock=true;
                if(!connectedAirlock)
                    foreach(var corridor in corridors)
                        if(corridor!=null && (corridor.First==site || corridor.Second==site) &&
                            corridor.First!=corridor.Second && PressureNetwork.IsConnected(corridor))
                        {
                            connectedAirlock=true;
                            break;
                        }
            }
            if(site.Kind==BuildingKind.Habitat) habitat=true;
            if(site.Kind==BuildingKind.CargoHangar && site.HasPower) hangar=true;
            if(site!=command && site.Kind!=BuildingKind.SolarStation && ColonyPowerNetwork.NeedsCommand(site.Kind) &&
                site.HasPower && site.Definition.powerDemandKw>0f) poweredColony=true;
            if(command==null || !site.HasPower) continue;
            string block=StructureBlock(site,true);
            if(!string.IsNullOrEmpty(block)) currentProblems.Add(site.Definition.title+" не работает. "+block+".");
        }
        foreach(string problem in currentProblems)
            if(!previousProblems.Contains(problem)) Notify(NoticeKind.Warning,problem);
        previousProblems.Clear();
        previousProblems.UnionWith(currentProblems);
        if(command!=null && colonyPowerGeneration>0f && poweredColony && sentGuidance.Add("first-power"))
            Notify(NoticeKind.Positive,"Поздравляем! Первые сооружения базы успешно подключены к электросети.");

        int population=staffingTotal;
        if(population==0 && placed.Count==0 && delivery.ConstructionRobots==0) return;
        if(command==null && !commandNoticeSent)
        {
            commandNoticeSent=true;
            Advise("command","Постройте командный пункт, чтобы начать работу базы.");
        }
        if(population>0)
        {
            if(!hasAirlock) Advise("airlock","Установите шлюз, чтобы экипаж мог безопасно попасть с поверхности внутрь базы.");
            else if(!connectedAirlock)
                Advise("airlock-link","Соедините шлюз с сооружениями, чтобы экипаж мог перемещаться внутри базы без скафандров.");
            if(!habitat) Advise("habitat","Рекомендуем построить жилой модуль для проживания и отдыха экипажа.");
        }
        if(command!=null && colonyPowerGeneration<=0)
            Advise("power","Рекомендуем подключить солнечную электростанцию, чтобы запитать оборудование базы.");
        if(command!=null && staffingNeed>staffingTotal)
            Advise("staff","Для работы сооружений необходимо больше работников.",JournalCategory.General);
        if(!hangar || delivery.ConstructionRobots==0)
            Advise("rover","Рекомендуем построить ангар и доставить луноход. Без ангара луноход не сможет работать, а без лунохода ангар не будет выполнять свою основную функцию.");
    }

    double DailyRation(int resource) => resource switch
    {
        0=>colonyBalance.foodPerPerson,
        1=>colonyBalance.waterPerPerson,
        _=>colonyBalance.oxygenPerPerson
    };

    static double SurvivalDays(int resource) => resource==0?6d:resource==1?2d:0d;

    // Raise the lowest balances together, up to the ration cap. Fractional supplies
    // use the same ordering as whole supplies without rounding away any cargo.
    void AllocateSupplies(int resource,double cap)
    {
        supplyRecipients.Clear();
        foreach(var member in personnel.Members)
            if(member.Arrival>=0 && !member.Lost) supplyRecipients.Add(member);
        if(supplyRecipients.Count==0 || reserves[resource]<=0d) return;

        supplyRecipients.Sort((a,b)=>a.Supplies[resource].CompareTo(b.Supplies[resource]));
        double level=supplyRecipients[0].Supplies[resource];
        for(int i=0;i<supplyRecipients.Count && level<cap;i++)
        {
            double next=i+1<supplyRecipients.Count?Math.Min(cap,supplyRecipients[i+1].Supplies[resource]):cap;
            double increase=Math.Min(next-level,reserves[resource]/(i+1));
            level+=increase;
            reserves[resource]=Math.Max(0d,reserves[resource]-increase*(i+1));
            if(level<next || reserves[resource]<=0d) break;
        }
        foreach(var member in supplyRecipients)
            if(member.Supplies[resource]<level)
            {
                member.Supplies[resource]=level;
                member.DaysWithoutSupply[resource]=0d;
            }
    }

    double TotalReserve(int resource)
    {
        double total=reserves[resource];
        foreach(var member in personnel.Members)
            if(member.Arrival>=0 && !member.Lost) total+=member.Supplies[resource];
        return total;
    }

    static string SupplyDeathCause(int resource)=>resource switch
    {
        2=>"Нехватка кислорода",
        1=>"Обезвоживание",
        _=>"Истощение из-за нехватки продовольствия"
    };

    bool ReportSurvivalDeath(ColonyPersonnel.Member member,string cause,string flight=null)
    {
        if(!member.RecordDeath(cause,flight)) return false;
        if(member.Arrival>=0) member.BodyUntil=colonyDay+1d;
        member.DeathDate=$"Сутки {(int)Math.Floor(colonyDay)+1}";
        for(int i=0;i<member.Supplies.Length;i++)
        {
            reserves[i]+=member.Supplies[i];
            member.Supplies[i]=0d;
        }
        SaveCrewMemorials();
        ReportImportantEvent(NoticeKind.Emergency,$"Служба снабжения\nПогиб сотрудник: {member.Name} — {member.Role}.\nПричина: {cause}. {member.DeathDate}.");
        return true;
    }

    internal static int ReserveAlertLevel(double days) => days<3d?2:days<=7d?1:0;

    void Advise(string key,string message,JournalCategory category=JournalCategory.Guidance)
    {
        if(sentGuidance.Add(key))
            ArchiveNotice(NoticeKind.Information,"Центр управления полётами\n"+message,category:category);
    }

    static string Signed(double value)=>value.ToString("+0.0;−0.0;0.0");
    float colonyPowerGeneration,colonyPowerDemand;
}
