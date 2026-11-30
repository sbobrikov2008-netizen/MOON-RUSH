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
        BuildingKind.Greenhouse,BuildingKind.ScienceLab,BuildingKind.ResearchModule,BuildingKind.MaterialsStation,
        BuildingKind.Refinery,BuildingKind.FuelWorks};
    readonly int[] staffingNeed=new int[3], staffingTotal=new int[3], staffingUsed=new int[3];
    readonly double[] reserves=new double[3], dailyOutput=new double[3], dailyDemand=new double[3];
    double colonyDay;
    int roverSlots, workingSites, stoppedSites;
    RectTransform colonyPanel, countryPanel;
    readonly DashboardCard[] resourceCards=new DashboardCard[3], professionCards=new DashboardCard[3];
    readonly List<DashboardCard> siteCards=new List<DashboardCard>();
    DashboardCard powerCard,populationCard,roverCard,infrastructureCard;
    TextMeshProUGUI dayReadout;
    RectTransform dashboardContent;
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
    bool countryChosen;

    void CreateColonyDashboard(Transform canvas)
    {
        reserves[0]=colonyBalance.foodReserve;
        reserves[1]=colonyBalance.waterReserve;
        reserves[2]=colonyBalance.oxygenReserve;
        var button=Rect("Colony statistics",canvas,TopLeft,TopLeft,new Vector2(18,-18),new Vector2(224,43));
        HudButton(button,()=>SetDashboardOpen(!colonyPanel.gameObject.activeSelf));
        Centered(button,"Статистика колонии",16,Light);
        colonyPanel=Rect("Colony dashboard",canvas,Middle,Middle,Vector2.zero,new Vector2(1010,720));
        Round(Fill(colonyPanel,HudSurface));
        Label(Rect("Statistics title",colonyPanel,TopLeft,TopLeft,new Vector2(26,-13),new Vector2(410,43)),
            "Статистика колонии",26,Light,FontStyles.Bold);
        dayReadout=Label(Rect("Colony day",colonyPanel,TopLeft,TopLeft,new Vector2(780,-20),new Vector2(145,32)),"",15,Muted);

        dashboardContent=TravelScroll(colonyPanel,22,20,22,70,out _);
        const float width=966, gap=12;
        const float third=(width-gap*2)/3f;
        float y=10;
        Section("Ресурсы");
        var resources=new[]{("Еда · кг","Food"),("Вода · л","Water"),("Кислород · кг","Oxygen")};
        for(int i=0;i<3;i++)
            resourceCards[i]=DashboardTile(resources[i].Item1,resources[i].Item2,i*(third+gap),y,third,105,
                "Запас","Выпуск/сут.","Расход/сут.","Баланс/сут.","Дней");
        y+=119;
        Section("Электроэнергия");
        powerCard=DashboardTile("Электросеть","Power",0,y,width,99,"Выработка · кВт","Потребность · кВт","Баланс · кВт","Зданий без питания");
        y+=113;
        Section("Персонал");
        populationCard=DashboardTile("Население","Population",0,y,width,91,"Всего","Заняты","Свободны","Требуется","Дефицит");
        y+=103;
        for(int i=0;i<3;i++)
            professionCards[i]=DashboardTile(ColonyPersonnel.RoleName((CrewProfession)i),"Personnel",i*(third+gap),y,third,105,
                "Всего","Заняты","Свободны","Нужно","Дефицит");
        y+=119;
        Section("Инфраструктура");
        roverCard=DashboardTile("Луноходы","Rover",0,y,third,99,"Активны","Лимит управления");
        infrastructureCard=DashboardTile("Здания",null,third+gap,y,width-third-gap,99,"Работают","Простаивают","Неполный штат");
        dashboardHeight=y+111;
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
        if(open) RefreshColonyDashboard();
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
        float cell=(width-24)/labels.Length;
        for(int i=0;i<labels.Length;i++)
        {
            float at=12+i*cell;
            var label=Label(Rect("Metric",root,TopLeft,TopLeft,new Vector2(at,-37),new Vector2(cell-3,17)),labels[i],11,Muted);
            FitHudText(label,9,11);
            values[i]=Label(Rect("Value",root,TopLeft,TopLeft,new Vector2(at,-55),new Vector2(cell-3,32)),"—",24,Light,FontStyles.Bold);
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

    (CrewProfession role,int count,float[] curve) CrewRequirement(BuildingKind kind) => kind switch
    {
        BuildingKind.CommandPost=>(CrewProfession.Operator,colonyBalance.commandStaff,colonyBalance.commandEfficiency),
        BuildingKind.WaterStation=>(CrewProfession.Engineer,colonyBalance.waterStaff,null),
        BuildingKind.Greenhouse=>(CrewProfession.Engineer,colonyBalance.greenhouseStaff,colonyBalance.greenhouseEfficiency),
        BuildingKind.OxygenStation=>(CrewProfession.Engineer,colonyBalance.oxygenStaff,colonyBalance.industrialEfficiency),
        BuildingKind.MaterialsStation=>(CrewProfession.Engineer,colonyBalance.miningStaff,colonyBalance.industrialEfficiency),
        BuildingKind.FuelWorks=>(CrewProfession.Engineer,colonyBalance.fuelStaff,colonyBalance.industrialEfficiency),
        BuildingKind.Refinery=>(CrewProfession.Engineer,colonyBalance.refiningStaff,null),
        BuildingKind.ResearchModule=>(CrewProfession.Scientist,colonyBalance.moduleStaff,colonyBalance.moduleEfficiency),
        BuildingKind.ScienceLab=>(CrewProfession.Scientist,colonyBalance.labStaff,colonyBalance.researchEfficiency),
        _=>(CrewProfession.Operator,0,null)
    };

    internal static double ForecastReserve(double reserve,double dailyNet,double days) => Math.Max(0,reserve+days*dailyNet);

    void TickColony(float seconds)
    {
        double days=seconds/Math.Max(1,colonyBalance.secondsPerDay);
        colonyDay+=days;
        delivery.ColonyDay=colonyDay;
        Array.Clear(staffingNeed,0,3);
        Array.Clear(staffingTotal,0,3);
        Array.Clear(staffingUsed,0,3);
        Array.Clear(dailyOutput,0,3);
        foreach(var member in personnel.Members)
        {
            member.Assignment=null;
            if(member.Arrival>=0 && !member.Lost) staffingTotal[(int)member.Profession]++;
        }
        int population=staffingTotal[0]+staffingTotal[1]+staffingTotal[2];
        workingSites=stoppedSites=roverSlots=0;
        float command=0f;
        int rovers=0;
        foreach(var site in placed)
        {
            if(site==null) continue;
            site.AssignedWorkers=0;
            var rule=CrewRequirement(site.Kind);
            site.RequiredWorkers=rule.count;
            site.StaffEfficiency=rule.count==0?1f:0f;
            staffingNeed[(int)rule.role]+=rule.count;
            if(site.Kind==BuildingKind.CargoHangar && site.HasPower) rovers+=2;
        }

        // Life support gets the first choice of engineers; assignments never consume two shifts.
        foreach(var kind in StaffingOrder)
        foreach(var site in placed)
        {
            if(site==null || site.Kind!=kind || !site.HasPower) continue;
            var rule=CrewRequirement(kind);
            site.AssignedWorkers=Assign(rule.role,rule.count,site.Definition.title);
            site.StaffEfficiency=rule.curve!=null && rule.curve.Length>site.AssignedWorkers
                ?Mathf.Clamp01(rule.curve[site.AssignedWorkers]):rule.count<=0?1f:(float)site.AssignedWorkers/rule.count;
            if(kind==BuildingKind.CommandPost) command+=site.StaffEfficiency;
        }
        int perOperator=Math.Max(1,colonyBalance.roversPerOperator);
        int roverJobs=(rovers+perOperator-1)/perOperator;
        staffingNeed[0]+=roverJobs;
        if(command>0f)
            roverSlots=Math.Min(Mathf.CeilToInt(Mathf.Clamp01(command)*rovers),Assign(CrewProfession.Operator,
                Math.Min(roverJobs,Mathf.CeilToInt(command*roverJobs)),"Управление луноходами")*perOperator);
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
        for(int i=0;i<3;i++) reserves[i]=ForecastReserve(reserves[i],dailyOutput[i]-dailyDemand[i],days);
        RefreshColonyDashboard();

        int Assign(CrewProfession role,int need,string workplace)
        {
            int count=0;
            foreach(var member in personnel.Members)
            {
                if(count>=need) break;
                if(member.Profession!=role || member.Arrival<0 || member.Lost || member.Assignment!=null) continue;
                member.Assignment=workplace;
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
            BuildingKind.ScienceLab=>(colonyBalance.secondsPerDay/26f,"исследований/сут."),
            BuildingKind.ResearchModule=>(colonyBalance.secondsPerDay/26f*colonyBalance.researchModuleRate,"исследований/сут."),
            _=>(0f,"")
        };
        string reason=!site.HasPower?" · нет питания":site.AssignedWorkers<rule.count?" · неполный штат":"";
        string detail=rule.count==0?"\nАвтоматическая эксплуатация":
            $"\n{ColonyPersonnel.RoleName(rule.role)} · {site.AssignedWorkers}/{rule.count} · эффективность {site.EffectiveWork:P0}{reason}";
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
            Display(card,3,Signed(net),BalanceTint(net));
            Display(card,4,net<-.001?(reserves[i]/-net).ToString("F1"):"—",net<-.001?NoticeRed:Muted);
        }
        int understaffed=0,unpowered=0,siteIndex=0;
        foreach(var site in placed)
        {
            if(site==null) continue;
            if(site.AssignedWorkers<site.RequiredWorkers) understaffed++;
            if(!site.HasPower) unpowered++;
            if(siteIndex>=siteCards.Count)
                siteCards.Add(DashboardTile("",null,0,dashboardHeight+siteIndex*94,966,86,"Эффективность","Состояние"));
            var row=siteCards[siteIndex++];
            row.Root.gameObject.SetActive(true);
            row.Caption.text=site.Definition.title;
            Display(row,0,site.EffectiveWork.ToString("P0"));
            Display(row,1,!site.HasPower?"Без электропитания":
                site.AssignedWorkers<site.RequiredWorkers?$"Штат {site.AssignedWorkers}/{site.RequiredWorkers}":"В работе",
                !site.HasPower || site.AssignedWorkers<site.RequiredWorkers?NoticeRed:Light);
        }
        for(int i=siteIndex;i<siteCards.Count;i++) siteCards[i].Root.gameObject.SetActive(false);
        dashboardContent.sizeDelta=new Vector2(0,dashboardHeight+siteIndex*94);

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
        Display(roverCard,1,roverSlots.ToString());
        Display(infrastructureCard,0,workingSites.ToString());
        Display(infrastructureCard,1,stoppedSites.ToString(),stoppedSites>0?NoticeRed:Light);
        Display(infrastructureCard,2,understaffed.ToString(),understaffed>0?NoticeRed:Light);
    }

    static void Personnel(DashboardCard card,int total,int used,int need,int deficit)
    {
        Display(card,0,total.ToString());
        Display(card,1,used.ToString());
        Display(card,2,(total-used).ToString());
        Display(card,3,need.ToString());
        Display(card,4,deficit.ToString(),deficit>0?NoticeRed:Light);
    }

    static void Display(DashboardCard card,int index,string text,Color? tint=null)
    {
        card.Values[index].text=text;
        card.Values[index].color=tint??Light;
    }

    static string Signed(double value)=>value.ToString("+0.0;-0.0;0.0");
    static Color BalanceTint(double value)=>value<-.001?NoticeRed:value>.001?new Color32(121,220,168,255):Light;
    float colonyPowerGeneration,colonyPowerDemand;
}
