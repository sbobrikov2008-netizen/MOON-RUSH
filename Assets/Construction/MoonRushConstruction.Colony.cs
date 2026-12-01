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
    readonly int[] staffingNeed=new int[3], staffingTotal=new int[3], staffingUsed=new int[3];
    readonly double[] reserves=new double[3], dailyOutput=new double[3], dailyDemand=new double[3];
    double colonyDay, expeditionStarted;
    int roverSlots, workingSites, stoppedSites;
    RectTransform colonyPanel, countryPanel;
    readonly DashboardCard[] resourceCards=new DashboardCard[3], professionCards=new DashboardCard[3];
    readonly List<DashboardCard> siteCards=new List<DashboardCard>();
    DashboardCard powerCard,populationCard,roverCard,infrastructureCard;
    TextMeshProUGUI dayReadout;
    RectTransform dashboardContent;
    ScrollRect dashboardScroll;
    RectTransform buildingDetailsButton;
    TextMeshProUGUI buildingDetailsLabel;
    bool showBuildingDetails;
    float dashboardHeight;

    sealed class DashboardCard
    {
        internal RectTransform Root;
        internal TextMeshProUGUI Caption;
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

    void CreateColonyDashboard(Transform canvas)
    {
        var button=Rect("Colony statistics",canvas,TopLeft,TopLeft,new Vector2(18,-18),new Vector2(224,43));
        HudButton(button,()=>SetDashboardOpen(!colonyPanel.gameObject.activeSelf));
        Centered(button,"Статистика базы",16,Light);
        colonyPanel=Rect("Colony dashboard",canvas,Middle,Middle,Vector2.zero,new Vector2(1010,720));
        Round(Fill(colonyPanel,HudSurface));
        Label(Rect("Statistics title",colonyPanel,TopLeft,TopLeft,new Vector2(26,-13),new Vector2(410,43)),
            "Статистика базы",26,Light,FontStyles.Bold);
        dayReadout=Label(Rect("Colony day",colonyPanel,TopLeft,TopLeft,new Vector2(780,-20),new Vector2(145,32)),"",15,Muted);

        dashboardContent=TravelScroll(colonyPanel,22,20,22,70,out dashboardScroll);
        const float width=966, gap=12;
        const float third=(width-gap*2)/3f;
        float y=10;
        Section("Ресурсы");
        var resources=new[]{("Продовольствие · кг","Food"),("Вода · л","Water"),("Кислород · кг","Oxygen")};
        for(int i=0;i<3;i++)
            resourceCards[i]=DashboardTile(resources[i].Item1,resources[i].Item2,0,y+i*94,width,84,
                "Запас","Выпуск/сут.","Расход/сут.","На сколько человек","Дней запаса");
        y+=282;
        powerCard=DashboardTile("Электросеть","Power",0,y,width,99,"Выработка · кВт","Потребность · кВт","Баланс · кВт","Зданий без питания");
        y+=113;
        Section("Персонал");
        populationCard=DashboardTile("Персонал базы","Population",0,y,width,91,"Всего","Заняты","Требуется","Дефицит");
        y+=103;
        string[] professionTitles={"Диспетчеры","Инженеры","Учёные"};
        for(int i=0;i<3;i++)
            professionCards[i]=DashboardTile(professionTitles[i],"Personnel",i*(third+gap),y,third,105,
                "Всего","Заняты","Требуется","Дефицит");
        y+=119;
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
        var panel=Rect("United States",countryPanel,Middle,Middle,Vector2.zero,new Vector2(510,216));
        Fill(panel,HudSurface);
        Label(Stretch("Country heading",panel,24,82,24,18),$"Выбор страны\n{nation.Spaceport}\n{nation.State} · {nation.Name}",24,Light);
        var start=Rect("Start USA colony",panel,Bottom,Bottom,new Vector2(0,20),new Vector2(300,44));
        HudButton(start,()=>{countryChosen=true;countryPanel.gameObject.SetActive(false);});
        Centered(start,$"Начать экспедицию · {nation.Name}",17,Light);
        PortObject(panel,nation.Flag,"National flag",new Vector2(464,95),new Vector2(46,24));
    }

    static (int engineers,int scientists,int count) CrewRequirement(BuildingKind kind) => kind switch
    {
        BuildingKind.CommandPost or BuildingKind.WaterStation or BuildingKind.Greenhouse or BuildingKind.OxygenStation => (1,0,1),
        BuildingKind.MaterialsStation or BuildingKind.Refinery or BuildingKind.FuelWorks => (2,2,4),
        BuildingKind.ScienceLab or BuildingKind.ResearchModule => (2,4,6),
        _ => (0,0,0)
    };

    internal static double ForecastReserve(double reserve,double dailyNet,double days) => Math.Max(0,reserve+days*dailyNet);

    void TickColony(float seconds)
    {
        double days=seconds/Math.Max(1,colonyBalance.secondsPerDay);
        Array.Clear(staffingNeed,0,3);
        Array.Clear(staffingTotal,0,3);
        Array.Clear(staffingUsed,0,3);
        Array.Clear(dailyOutput,0,3);
        foreach(var member in personnel.Members)
        {
            member.Assignment=null;
            member.Workplace=null;
            if(member.Arrival>=0 && !member.Lost) staffingTotal[(int)member.Profession]++;
        }
        int population=staffingTotal[0]+staffingTotal[1]+staffingTotal[2];
        if(population>0 && !flagUnlocked)
        {
            flagUnlocked=true;
            expeditionStarted=colonyDay;
            RefreshButtons();
        }
        workingSites=stoppedSites=roverSlots=0;
        int rovers=0, managed=0, activeManaged=0;
        bool command=false;
        bool workingLab=false;
        foreach(var site in placed)
        {
            if(site==null) continue;
            var rule=CrewRequirement(site.Kind);
            site.AssignedWorkers=site.AssignedEngineers=site.AssignedScientists=0;
            site.RequiredWorkers=rule.count;
            site.DispatcherMissing=false;
            site.MissingLaboratory=BuildingInstance.NeedsLaboratory(site.Kind);
            site.CommandUnavailable=false;
            site.StaffEfficiency=rule.count==0?1f:0f;
            staffingNeed[1]+=rule.engineers;
            staffingNeed[2]+=rule.scientists;
            if(rule.count>0) managed++;
            if(site.Kind==BuildingKind.CargoHangar && site.HasPower) rovers+=LunarColonyOperations.HangarCapacity;
        }

        // Start the command post with its engineer alone. Dispatch capacity gates other staffed sites.
        foreach(var kind in StaffingOrder)
        foreach(var site in placed)
        {
            if(site==null || site.Kind!=kind || !site.HasPower) continue;
            var rule=CrewRequirement(kind);
            site.AssignedEngineers=Assign(CrewProfession.Engineer,rule.engineers,site.Definition.title,kind);
            site.AssignedScientists=Assign(CrewProfession.Scientist,rule.scientists,site.Definition.title,kind);
            site.AssignedWorkers=site.AssignedEngineers+site.AssignedScientists;
            if(site.AssignedWorkers<rule.count) continue;
            if(kind!=BuildingKind.CommandPost && (!command || activeManaged>=staffingTotal[0]*3))
            {
                site.DispatcherMissing=true;
                continue;
            }
            if(site.MissingLaboratory && !workingLab) continue;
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
        staffingNeed[0]=(managed+2)/3+(rovers+perDispatcher-1)/perDispatcher;
        int siteDispatchers=Math.Min(staffingTotal[0],(activeManaged+2)/3);
        Assign(CrewProfession.Dispatcher,siteDispatchers,"Координация базы",BuildingKind.CommandPost);
        if(command)
            roverSlots=Math.Min(rovers,Assign(CrewProfession.Dispatcher,(rovers+perDispatcher-1)/perDispatcher,
                "Управление луноходами",BuildingKind.CommandPost)*perDispatcher);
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
        dailyDemand[0]=population*colonyBalance.foodPerPerson;
        dailyDemand[1]=population*colonyBalance.waterPerPerson;
        dailyDemand[2]=population*colonyBalance.oxygenPerPerson;
        double requestedDays=days;
        if(days>0)
            for(int i=0;i<3;i++)
            {
                double deficit=dailyDemand[i]-dailyOutput[i];
                if(deficit<=1e-8) continue;
                double stockDays=reserves[i]/deficit;
                if(stockDays>days) continue;
                foreach(var member in personnel.Members)
                {
                    if(member.Arrival<0 || member.Lost || i==2 && operations!=null && operations.HasSuitOxygen(member)) continue;
                    double limit=i==2?0d:i==1?2d:6d;
                    double previous=stockDays>0?0:member.DaysWithoutSupply[i];
                    double exposureStarts=Math.Max(stockDays,member.Arrival-colonyDay);
                    days=Math.Min(days,exposureStarts+Math.Max(0d,limit-previous));
                }
            }
        colonyDay+=days;
        delivery.ColonyDay=colonyDay;
        if(!expeditionComplete && flagUnlocked && colonyDay-expeditionStarted>=colonyBalance.expeditionDays)
        {
            expeditionComplete=true;
            Notify(NoticeKind.Positive,"Центр управления полётами\nЗавершён двухлетний этап американской лунной экспедиции.");
        }
        bool casualties=false;
        for(int i=2;i>=0;i--)
        {
            double deficit=dailyDemand[i]-dailyOutput[i];
            double covered=deficit>1e-8?Math.Min(days,reserves[i]/deficit):days;
            if(requestedDays>0)
                foreach(var member in personnel.Members)
                {
                    if(member.Arrival<0 || member.Lost) continue;
                    if(covered>0 || deficit<=1e-8) member.DaysWithoutSupply[i]=0d;
                    if(deficit<=1e-8 || reserves[i]>days*deficit+1e-10 || i!=2 && covered>=days) continue;
                    double shortage=colonyDay-Math.Max(member.Arrival,colonyDay-days+covered);
                    if(shortage<0) continue;
                    bool oxygenReserve=i==2 && operations!=null && operations.HasSuitOxygen(member);
                    if(oxygenReserve)
                    {
                        member.DaysWithoutSupply[i]=0d;
                        continue;
                    }
                    member.DaysWithoutSupply[i]+=shortage;
                    double limit=i==2?0d:i==1?2d:6d;
                    if(member.DaysWithoutSupply[i]+1e-8<limit) continue;
                    casualties|=ReportSurvivalDeath(member,i switch
                    {
                        2=>"Нехватка кислорода",
                        1=>"Обезвоживание",
                        _=>"Истощение из-за нехватки продовольствия"
                    });
                }
            reserves[i]=ForecastReserve(reserves[i],-deficit,days);
        }
        if(casualties)
        {
            TickColony((float)((requestedDays-days)*Math.Max(1,colonyBalance.secondsPerDay)));
            return;
        }
        int escalation=0;
        for(int i=0;i<3;i++)
        {
            double deficit=dailyDemand[i]-dailyOutput[i];
            reserveDays[i]=deficit>.001?reserves[i]/deficit:double.PositiveInfinity;
            int next=ReserveAlertLevel(reserveDays[i],reserveAlertLevels[i]);
            if(next>reserveAlertLevels[i]) escalation=Math.Max(escalation,next);
            reserveAlertLevels[i]=next;
        }
        if(escalation>0)
        {
            var alert=new System.Text.StringBuilder("Главный инженер\n");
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
            Notify(escalation==2?NoticeKind.Emergency:NoticeKind.Warning,alert.ToString());
        }
        RefreshColonyDashboard();

        int Assign(CrewProfession role,int need,string workplace,BuildingKind kind)
        {
            int count=0;
            foreach(var member in personnel.Members)
            {
                if(count>=need) break;
                if(member.Profession!=role || member.Arrival<0 || member.Lost || member.Assignment!=null) continue;
                member.Assignment=workplace;
                member.Workplace=kind;
                count++;
            }
            staffingUsed[(int)role]+=count;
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
        string detail=rule.count==0?"\nПерсонал не требуется":"\nНеобходимый персонал"+
            (rule.engineers>0?$"\nИнженеры: {site.AssignedEngineers} из {rule.engineers}":"")+
            (rule.scientists>0?$"\nУчёные: {site.AssignedScientists} из {rule.scientists}":"");
        if(site.MissingLaboratory) detail+="\nНеобходима работающая научная лаборатория.";
        if(!site.HasPower) detail+="\nНет электропитания.";
        else if(site.DispatcherMissing) detail+="\nНет доступного диспетчера или работающего командного пункта.";
        else if(site.AssignedWorkers<rule.count)
        {
            int engineers=rule.engineers-site.AssignedEngineers, scientists=rule.scientists-site.AssignedScientists;
            string missing=engineers>0?$"{engineers} "+(engineers==1?"инженера":"инженеров"):"";
            if(scientists>0) missing+=(engineers>0?" и ":"")+$"{scientists} "+(scientists==1?"учёного":"учёных");
            detail+=$"\nНе хватает {missing}. Работа остановлена.";
        }
        if(output.Item1<=0f) return detail;
        double actual=output.Item1*site.EffectiveWork;
        if(site.Kind is BuildingKind.FuelWorks or BuildingKind.Refinery)
            actual=industry.FactoryRate(site)*colonyBalance.secondsPerDay;
        if((site.Kind is BuildingKind.ScienceLab or BuildingKind.ResearchModule) &&
            (industry.EarthResearch || industry.ResearchRemaining<=0)) actual=0;
        return detail+$"\nВыпуск {actual:F1} из {output.Item1:F1} {output.Item2}";
    }

    void RefreshColonyDashboard()
    {
        if(colonyPanel==null || !colonyPanel.gameObject.activeSelf) return;
        dayReadout.text=$"Сутки {colonyDay:F1}";
        for(int i=0;i<resourceCards.Length;i++)
        {
            double net=dailyOutput[i]-dailyDemand[i];
            var card=resourceCards[i];
            Display(card,0,reserves[i].ToString("F1"));
            Display(card,1,dailyOutput[i].ToString("F1"));
            Display(card,2,dailyDemand[i].ToString("F1"));
            Display(card,3,$"{dailyOutput[i]/Math.Max(.001,i==0?colonyBalance.foodPerPerson:i==1?colonyBalance.waterPerPerson:colonyBalance.oxygenPerPerson):F0} чел.");
            Display(card,4,net<-.001?(reserves[i]/-net).ToString("F1"):"—",net<-.001?NoticeRed:Muted);
        }
        int unpowered=0,siteIndex=0;
        bool hasBuildings=false;
        foreach(var site in placed)
        {
            if(site==null || site.Kind==BuildingKind.UnitedStatesFlag) continue;
            hasBuildings=true;
            bool shortStaff=site.AssignedWorkers<site.RequiredWorkers;
            if(!site.HasPower) unpowered++;
            if(!showBuildingDetails) continue;
            if(siteIndex>=siteCards.Count)
                siteCards.Add(DashboardTile("",null,0,dashboardHeight+siteIndex*94,966,86,"Состояние"));
            var row=siteCards[siteIndex++];
            row.Root.gameObject.SetActive(true);
            row.Caption.text=site.Definition.title;
            Display(row,0,!site.HasPower?"Без электропитания":
                shortStaff?$"Персонал {site.AssignedWorkers}/{site.RequiredWorkers}":
                site.DispatcherMissing?"Нет диспетчера":site.MissingLaboratory?"Нет работающей лаборатории":"Работает",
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
        Display(powerCard,3,unpowered.ToString(),unpowered>0?NoticeRed:Light);
        int total=0,used=0,need=0,deficit=0;
        for(int i=0;i<3;i++)
        {
            Personnel(professionCards[i],staffingTotal[i],staffingUsed[i],staffingNeed[i],Math.Max(0,staffingNeed[i]-staffingTotal[i]));
            total+=staffingTotal[i]; used+=staffingUsed[i]; need+=staffingNeed[i];
            deficit+=Math.Max(0,staffingNeed[i]-staffingTotal[i]);
        }
        Personnel(populationCard,total,used,need,deficit);
        Display(roverCard,0,(operations?.ActiveRovers??0).ToString());
        Display(infrastructureCard,0,workingSites.ToString());
        Display(infrastructureCard,1,stoppedSites.ToString(),stoppedSites>0?NoticeRed:Light);
    }

    static void Personnel(DashboardCard card,int total,int used,int need,int deficit)
    {
        Display(card,0,total.ToString());
        Display(card,1,used.ToString());
        Display(card,2,need.ToString());
        Display(card,3,deficit.ToString(),deficit>0?NoticeRed:Light);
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
        if(!site.HasPower) return "Недостаточно электроэнергии или нет подключения к сети";
        if(site.DispatcherMissing) return "Недостаточно диспетчеров";
        if(site.AssignedWorkers<site.RequiredWorkers) return "Недостаточно сотрудников";
        return industry.ProductionBlock(site);
    }

    void UpdateColonyGuidance()
    {
        if(delivery.Number==0)
            Advise("first","Для основания лунной базы рекомендуем доставить следующие сооружения:\n\n"+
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
            if(command==null) continue;
            string block=StructureBlock(site);
            if(!string.IsNullOrEmpty(block)) currentProblems.Add(site.Definition.title+" не работает. "+block+".");
        }
        foreach(string problem in currentProblems)
            if(!previousProblems.Contains(problem)) ArchiveNotice(NoticeKind.Emergency,problem);
        previousProblems.Clear();
        previousProblems.UnionWith(currentProblems);
        if(command!=null && colonyPowerGeneration>0f && poweredColony && sentGuidance.Add("first-power"))
            Notify(NoticeKind.Positive,"Поздравляем! Первые сооружения базы успешно подключены к электросети.");

        int population=staffingTotal[0]+staffingTotal[1]+staffingTotal[2];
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
        if(command!=null)
            for(int role=0;role<3;role++)
                if(staffingNeed[role]>staffingTotal[role])
                {
                    Advise("staff","Для работы сооружения необходимо больше сотрудников.");
                    break;
                }
        if(!hangar || delivery.ConstructionRobots==0)
            Advise("rover","Рекомендуем построить ангар и доставить луноход. Без ангара луноход не сможет работать, а без лунохода ангар не будет выполнять свою основную функцию.");
    }

    bool ReportSurvivalDeath(ColonyPersonnel.Member member,string cause)
    {
        if(!member.RecordDeath(cause)) return false;
        SaveCrewMemorials();
        Notify(NoticeKind.Emergency,$"Главный инженер\nПогиб сотрудник: {member.Name} — {member.Role}.\nПричина: {cause}. Дата: {member.DeathDate}.");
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
