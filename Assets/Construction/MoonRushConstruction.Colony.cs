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
    int roverSlots, workingSites, stoppedSites;
    RectTransform colonyPanel, countryPanel;
    readonly DashboardCard[] resourceCards=new DashboardCard[3];
    readonly List<DashboardCard> siteCards=new List<DashboardCard>();
    DashboardCard powerCard,populationCard,roverCard,infrastructureCard;
    TextMeshProUGUI globalDayReadout;
    int shownGameDay;
    RectTransform dashboardContent;
    ScrollRect dashboardScroll;
    RectTransform buildingDetailsButton;
    TextMeshProUGUI buildingDetailsLabel;
    bool showBuildingDetails;
    float dashboardHeight;

    sealed class DashboardCard
    {
        internal RectTransform Root;
        internal TextMeshProUGUI Caption, Guidance;
        internal TextMeshProUGUI[] Values;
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
    readonly double[] reserveDays=new double[3];
    static readonly string[] resourceNames={"Продовольствие","Вода","Кислород"};

    RectTransform lunarReadouts;
    readonly TextMeshProUGUI[] lunarValues=new TextMeshProUGUI[4];
    readonly Image[] coverageLines=new Image[4];
    RectTransform shortagePanel;
    TextMeshProUGUI shortageText;
    int selectedShortage=-1;

    void CreateLunarReadouts(Transform canvas)
    {
        lunarReadouts=Rect("Lunar resources",canvas,Vector2.one,Vector2.one,new Vector2(-24f,-18f),new Vector2(220,230));
        var entries=new[]{("Кислород",""),("Продовольствие","HudFood"),("Вода","HudWater"),("Персонал","HudPeople")};
        for(int i=0;i<entries.Length;i++)
        {
            var tile=Rect(entries[i].Item1,lunarReadouts,TopLeft,TopLeft,new Vector2(0,-i*43),new Vector2(220,39));
            int row=i;
            HudButton(tile,()=>OpenShortage(row));
            coverageLines[i]=Fill(Stretch("Обеспеченность",tile,12,2,12,35),UiMint);
            coverageLines[i].raycastTarget=false;
            Label(Rect("Название",tile,TopLeft,TopLeft,new Vector2(12,-4),new Vector2(98,16)),
                entries[i].Item1,11,Muted);
            lunarValues[i]=Label(Rect("Запас",tile,TopLeft,TopLeft,new Vector2(12,-17),new Vector2(162,20)),
                "0",17,Light,FontStyles.Bold);
            FitHudText(lunarValues[i],12,17);
            var iconFrame=Rect("Значок ресурса",tile,Vector2.one,Vector2.one,new Vector2(-9,-5),new Vector2(28,27));
            if(i==0)
            {
                var oxygen=Centered(iconFrame,"O₂",20,UiMint);
                oxygen.raycastTarget=false;
            }
            else
            {
                var icon=Picture(iconFrame,Resources.Load<Texture2D>("Dashboard/"+entries[i].Item2));
                icon.color=UiMint;
                icon.raycastTarget=false;
            }
        }
        var stats=Rect("Colony statistics",lunarReadouts,TopLeft,TopLeft,new Vector2(0,-173),new Vector2(220,39));
        HudButton(stats,()=>SetDashboardOpen(!colonyPanel.gameObject.activeSelf));
        Centered(stats,"Полная статистика",16,Light);
        shortagePanel=Rect("Дефицит ресурсов",canvas,Vector2.one,Vector2.one,new Vector2(-24,-238),new Vector2(390,230));
        Round(Fill(shortagePanel,HudSurface));
        AddHudBorder(shortagePanel);
        shortageText=Label(Stretch("Причина дефицита",shortagePanel,16,12,50,12),"",16,Light);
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
        if(LunarShortfall(row)<=.001) return;
        selectedShortage=row;
        CloseInspection();
        shortagePanel.gameObject.SetActive(true);
        RefreshShortage();
    }

    void RefreshShortage()
    {
        if(!shortagePanel.gameObject.activeSelf || selectedShortage<0) return;
        double deficit=LunarShortfall(selectedShortage);
        if(selectedShortage==3)
        {
            shortageText.text=$"Персонал\nДоступно: {staffingTotal}\nТребуется: {staffingNeed}\nНе хватает: {deficit:0}"+
                (deficit>0?"\nДоставьте работников с Земли.":"\nПотребность обеспечена.");
            return;
        }
        int resource=selectedShortage==0?2:selectedShortage-1;
        string unit=resource==1?"л":"кг";
        var kind=resource==0?BuildingKind.Greenhouse:resource==1?BuildingKind.WaterStation:BuildingKind.OxygenStation;
        string advice=null;
        foreach(var site in placed)
            if(site!=null && site.Kind==kind && site.EffectiveWork<=0f)
            {
                string reason=StructureBlock(site);
                if(reason==null) continue;
                string remedy=BuildingMissingCommand(site)?"Постройте командный пункт.":
                    site.CommandUnavailable?"Восстановите работу командного пункта.":
                    !site.HasPower?(site.PowerStatus==BuildingPowerStatus.Disconnected?
                        "Подключите станцию к сети.":"Восстановите питание станции."):
                    site.AssignedWorkers<site.RequiredWorkers || site.DispatcherMissing?
                        "Обеспечьте станцию работниками.":"Восстановите работу станции.";
                advice=$"Причина: {reason}. {remedy}";
                break;
            }
        if(deficit<=.001) advice="Потребность обеспечена.";
        else advice??=$"Причина: выработка ниже потребления. Дополнительных работающих станций: {StationsForShortfall(resource,deficit)}.";
        shortageText.text=$"{resourceNames[resource]}\nЗапас: {TotalReserve(resource):0.##} {unit}\n"+
            $"Производство: {dailyOutput[resource]:0.##} {unit}/сут.\nПотребление: {dailyDemand[resource]:0.##} {unit}/сут.\n"+
            $"Дефицит: {deficit:0.##} {unit}/сут.\n{advice}";
    }

    void RefreshLunarReadouts()
    {
        if(lunarReadouts==null || !lunarReadouts.gameObject.activeSelf) return;
        for(int i=0;i<4;i++)
        {
            int resource=i==0?2:i-1;
            double stock=i==3?staffingTotal:TotalReserve(resource);
            bool shortage=LunarShortfall(i)>.001;
            string text=i==3?$"{staffingTotal}":$"{stock:0.#} {(resource==1?"л":"кг")}";
            if(lunarValues[i].text!=text) lunarValues[i].text=text;
            coverageLines[i].color=shortage?NoticeRed:UiMint;
        }
        RefreshShortage();
    }

    void CreateColonyDashboard(Transform canvas)
    {
        colonyPanel=Rect("Colony dashboard",canvas,Middle,Middle,Vector2.zero,new Vector2(1010,720));
        Round(Fill(colonyPanel,HudSurface));
        Label(Rect("Statistics title",colonyPanel,TopLeft,TopLeft,new Vector2(26,-13),new Vector2(410,43)),
            "Статистика базы",26,Light,FontStyles.Bold);


        dashboardContent=TravelScroll(colonyPanel,22,20,22,70,out dashboardScroll);
        const float width=966, gap=12;
        const float third=(width-gap*2)/3f;
        float y=10;
        Section("Ресурсы");
        var resources=new[]{("Продовольствие · кг","Food"),("Вода · л","Water"),("Кислород · кг","Oxygen")};
        for(int i=0;i<3;i++)
        {
            var card=resourceCards[i]=DashboardTile(resources[i].Item1,resources[i].Item2,0,y+i*110,width,107,
                "Текущий запас","Производится в сутки","Требуется в сутки","Избыток / дефицит в сутки");
            card.Guidance=Label(Rect("Состояние запаса",card.Root,TopLeft,TopLeft,new Vector2(12,-85),new Vector2(width-24,20)),
                "",13,Light);
        }
        y+=330;
        powerCard=DashboardTile("Электросеть","Power",0,y,width,91,"Выработка · кВт","Потребность · кВт","Баланс · кВт");
        y+=103;
        Section("Персонал");
        populationCard=DashboardTile("Персонал базы","Population",0,y,width,91,"Живых на Луне","Работают","Отдыхают","Не хватает");
        y+=103;
        Section("Инфраструктура");
        roverCard=DashboardTile("Луноходы","Rover",0,y,third,99,"Активны");
        infrastructureCard=DashboardTile("Здания",null,third+gap,y,width-third-gap,99,"Работают","Простаивают");
        buildingDetailsButton=Rect("Building details toggle",dashboardContent,TopLeft,TopLeft,
            new Vector2(0,-(y+111)),new Vector2(242,36));
        HudButton(buildingDetailsButton,()=>
        {
            showBuildingDetails=!showBuildingDetails;
            RefreshColonyDashboard();
        });
        buildingDetailsLabel=Label(Stretch("Building details label",buildingDetailsButton,12,0,12,0),
            "Состояние зданий",15,Light);
        dashboardHeight=y+158;
        dashboardContent.sizeDelta=new Vector2(0,dashboardHeight);

        // The viewport ends below the header. The close button is also the last header sibling.
        var close=Rect("Close statistics",colonyPanel,Vector2.one,Vector2.one,new Vector2(-18,-13),new Vector2(42,42));
        HudButton(close,()=>SetDashboardOpen(false));
        Centered(close,"×",24,Light);
        colonyPanel.gameObject.SetActive(false);

        void Section(string title)
        {
            Label(Rect(title,dashboardContent,TopLeft,TopLeft,new Vector2(2,-y),new Vector2(450,28)),
                title,16,Muted,FontStyles.Bold);
            y+=32;
        }
    }

    void SetDashboardOpen(bool open)
    {
        colonyPanel.gameObject.SetActive(open);
        if(open)
        {
            RefreshColonyDashboard();
            dashboardScroll.StopMovement();
            dashboardContent.anchoredPosition=Vector2.zero;
            dashboardScroll.verticalNormalizedPosition=1f;
        }
    }

    DashboardCard DashboardTile(string title,string icon,float x,float y,float width,float height,params string[] labels)
    {
        var root=Rect(title,dashboardContent,TopLeft,TopLeft,new Vector2(x,-y),new Vector2(width,height));
        var surface=Fill(root,HudTile);
        Round(surface);
        surface.raycastTarget=false;
        if(icon!=null)
            Picture(Rect(icon,root,TopLeft,TopLeft,new Vector2(13,-9),new Vector2(23,23)),
                Resources.Load<Texture2D>("Dashboard/"+icon)).color=Accent;
        var caption=Label(Rect("Caption",root,TopLeft,TopLeft,new Vector2(icon==null?14:44,-8),new Vector2(width-52,28)),
            title,15,Light,FontStyles.Bold);
        var values=new TextMeshProUGUI[labels.Length];
        caption.textWrappingMode=TextWrappingModes.NoWrap;
        float cell=(width-24)/labels.Length;
        for(int i=0;i<labels.Length;i++)
        {
            float at=12+i*cell;
            var label=Label(Rect("Metric",root,TopLeft,TopLeft,new Vector2(at,-37),new Vector2(cell-3,17)),labels[i],11,Muted);
            FitHudText(label,9,11);
            label.textWrappingMode=TextWrappingModes.NoWrap;
            values[i]=Label(Rect("Value",root,TopLeft,TopLeft,new Vector2(at,-54),new Vector2(cell-3,28)),"—",24,Light,FontStyles.Bold);
            FitHudText(values[i],15,24);
        }
        return new DashboardCard{Root=root,Caption=caption,Values=values};
    }

    void CreateCountrySelection(Transform canvas)
    {
        countryPanel=Stretch("Choose expedition country",canvas,0,0,0,0);
        Fill(countryPanel,new Color(.025f,.047f,.073f,.94f));
        var panel=Rect("United States",countryPanel,Middle,Middle,Vector2.zero,new Vector2(510,260));
        Fill(panel,HudSurface);
        Label(Stretch("Country heading",panel,24,118,24,18),$"Выбор страны\n{nation.Spaceport}\n{nation.State} · {nation.Name}",24,Light);
        var start=Rect("Start USA colony",panel,Bottom,Bottom,new Vector2(0,20),new Vector2(300,44));
        HudButton(start,StartNewWorld);
        Centered(start,$"Новая игра · {nation.Name}",17,Light);
        var load=Rect("Load lunar world",panel,Bottom,Bottom,new Vector2(0,68),new Vector2(300,42));
        HudButton(load,LoadLatestWorld);
        worldChoices=PlayerPrefs.GetString(WorldListKey,"").Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries);
        worldLoadLabel=Centered(load,worldChoices.Length>1?"Загрузить мир 1":"Загрузить сохранение",17,Light);
        if(worldChoices.Length>1)
        {
            var next=Rect("Other saved world",panel,Bottom,Bottom,new Vector2(178,68),new Vector2(45,42));
            HudButton(next,CycleWorldChoice);
            Centered(next,"›",22,Light);
        }
        load.gameObject.SetActive(!string.IsNullOrEmpty(PlayerPrefs.GetString(LatestWorldKey,"")));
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
        workingSites=stoppedSites=roverSlots=0;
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
            if(effective>0) workingSites++; else stoppedSites++;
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
                if(operations!=null && population>0)
                {
                    double needed=0d;
                    foreach(var member in personnel.Members)
                        if(member.Arrival>=0 && !member.Lost) needed+=Math.Max(0d,cap-member.Supplies[i]);
                    reserves[i]+=operations.DrawLandedSupply(i,Math.Max(0d,needed-reserves[i]));
                }
                AllocateSupplies(i,cap);
                if(rate<=1e-8) continue;
                foreach(var member in supplyRecipients)
                {
                    if(i==2 && operations!=null && operations.HasSuitOxygen(member)) continue;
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
                        i==2 && (operations!=null && operations.HasSuitOxygen(member) ||
                            previous>0d && available+1e-8>=days)) continue;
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
            double deficit=dailyDemand[i]-dailyOutput[i];
            reserveDays[i]=deficit>.001?TotalReserve(i)/deficit:double.PositiveInfinity;
            int next=ReserveAlertLevel(reserveDays[i],reserveAlertLevels[i]);
            if(next>reserveAlertLevels[i]) escalation=Math.Max(escalation,next);
            if(next==0 && reserveAlertLevels[i]>0) replenished.Add(resourceNames[i]);
            reserveAlertLevels[i]=next;
        }
        if(replenished.Count>0)
            Notify(NoticeKind.Positive,"Служба снабжения\nЗапасы пополнены: "+string.Join(", ",replenished));
        if(escalation>0)
        {
            var alert=new System.Text.StringBuilder("Служба снабжения\n");
            alert.Append(escalation==2?"Критически низкие запасы.":"Запасы подходят к концу.");
            for(int i=0;i<reserveAlertLevels.Length;i++)
                if(reserveAlertLevels[i]>0)
                {
                    double remaining=reserveDays[i];
                    string duration=remaining<=0?"запас исчерпан":
                        remaining<1d/24d?$"{Math.Ceiling(remaining*1440):0} мин":
                        remaining<1?$"{remaining*24:0.#} ч":$"{remaining:0.#} сут.";
                    alert.Append($"\n• {resourceNames[i]} — {duration}");
                }
            if(escalation==2) ReportImportantEvent(NoticeKind.Emergency,alert.ToString());
            else Notify(NoticeKind.Warning,alert.ToString());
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

    void RefreshColonyDashboard()
    {
        if(colonyPanel==null || !colonyPanel.gameObject.activeSelf) return;
        for(int i=0;i<resourceCards.Length;i++)
        {
            double net=dailyOutput[i]-dailyDemand[i];
            var card=resourceCards[i];
            Display(card,0,TotalReserve(i).ToString("F1"));
            Display(card,1,dailyOutput[i].ToString("F1"));
            Display(card,2,dailyDemand[i].ToString("F1"));
            Display(card,3,Signed(net),BalanceTint(net));
            card.Guidance.text=net<-.001?$"Нужно дополнительных работающих станций: {StationsForShortfall(i,-net)}":"Ресурсов достаточно";
            card.Guidance.color=net<-.001?NoticeRed:BalanceTint(1d);
        }
        int siteIndex=0;
        bool hasBuildings=false;
        foreach(var site in placed)
        {
            if(site==null || site.Kind==BuildingKind.UnitedStatesFlag) continue;
            hasBuildings=true;
            bool shortStaff=site.AssignedWorkers<site.RequiredWorkers;
            if(!showBuildingDetails) continue;
            if(siteIndex>=siteCards.Count)
                siteCards.Add(DashboardTile("",null,0,dashboardHeight+siteIndex*94,966,86,"Состояние"));
            var row=siteCards[siteIndex++];
            row.Root.gameObject.SetActive(true);
            row.Caption.text=site.Definition.title;
            Display(row,0,!site.HasPower?"Без электропитания":
                shortStaff?$"Персонал {site.AssignedWorkers}/{site.RequiredWorkers}":
                site.DispatcherMissing?"Нет координации":site.MissingLaboratory?"Нет работающей лаборатории":"Работает",
                !site.HasPower || shortStaff || site.DispatcherMissing || site.MissingLaboratory?NoticeRed:Light);
        }
        for(int i=siteIndex;i<siteCards.Count;i++) siteCards[i].Root.gameObject.SetActive(false);
        buildingDetailsButton.gameObject.SetActive(hasBuildings);
        buildingDetailsLabel.text=showBuildingDetails?"Скрыть состояние зданий":"Состояние зданий";
        dashboardContent.sizeDelta=new Vector2(0,dashboardHeight+(siteIndex*94)-(hasBuildings?0:47));

        Display(powerCard,0,colonyPowerGeneration.ToString("F1"));
        Display(powerCard,1,colonyPowerDemand.ToString("F1"));
        double powerNet=colonyPowerGeneration-colonyPowerDemand;
        Display(powerCard,2,Signed(powerNet),BalanceTint(powerNet));
        var activity=operations?.WorkerActivityCounts(staffingUsed)??(working:staffingUsed,resting:0);
        Display(populationCard,0,staffingTotal.ToString());
        Display(populationCard,1,activity.working.ToString());
        Display(populationCard,2,activity.resting.ToString());
        int shortage=Math.Max(0,staffingNeed-staffingTotal);
        Display(populationCard,3,shortage.ToString(),shortage>0?NoticeRed:Light);
        Display(roverCard,0,(operations?.ActiveRovers??0).ToString());
        Display(infrastructureCard,0,workingSites.ToString());
        Display(infrastructureCard,1,stoppedSites.ToString(),stoppedSites>0?NoticeRed:Light);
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

    static void Display(DashboardCard card,int index,string text,Color? tint=null)
    {
        card.Values[index].text=text;
        card.Values[index].color=tint??Light;
    }

    readonly HashSet<string> sentGuidance=new HashSet<string>();
    readonly HashSet<string> currentProblems=new HashSet<string>();
    readonly HashSet<string> previousProblems=new HashSet<string>();

    string StructureBlock(BuildingInstance site)
    {
        if(!ColonyPowerNetwork.NeedsCommand(site.Kind)) return null;
        if(BuildingMissingCommand(site)) return "Необходим командный пункт";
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
                "Не забудьте доставить запасы продовольствия, воды и кислорода для экипажа.");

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
                if(!connectedAirlock) connectedAirlock=PressureNetwork.BuildingsReachableFrom(site,networkEdges).Count>1;
            }
            if(site.Kind==BuildingKind.Habitat) habitat=true;
            if(site.Kind==BuildingKind.CargoHangar && site.HasPower) hangar=true;
            if(site!=command && site.Kind!=BuildingKind.SolarStation && ColonyPowerNetwork.NeedsCommand(site.Kind) &&
                site.HasPower && site.Definition.powerDemandKw>0f) poweredColony=true;
            if(command==null || !site.HasPower) continue;
            string block=StructureBlock(site);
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
            Advise("staff","Для работы сооружений необходимо больше работников.");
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

    internal static int ReserveAlertLevel(double days,int current)
    {
        if(days<1 || current==2 && days<1.25) return 2;
        return days<7 || current>0 && days<7.5?1:0;
    }

    void Advise(string key,string message)
    {
        if(sentGuidance.Add(key))
            ArchiveNotice(NoticeKind.Information,"Центр управления полётами\n"+message);
    }

    static string Signed(double value)=>value.ToString("+0.0;-0.0;0.0");
    static Color BalanceTint(double value)=>value<-.001?NoticeRed:value>.001?new Color32(121,220,168,255):Light;
    float colonyPowerGeneration,colonyPowerDemand;
}
