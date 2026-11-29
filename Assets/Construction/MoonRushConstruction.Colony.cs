using System;
using System.Text;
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
    TextMeshProUGUI colonyReadout;
    sealed class Nation
    {
        internal readonly string Name, Spaceport, ArtPrefix, Flag;
        internal Nation(string name,string spaceport,string artPrefix,string flag)
        { Name=name; Spaceport=spaceport; ArtPrefix=artPrefix; Flag=flag; }
    }
    static readonly Nation UnitedStates=new Nation("США","Техас","Texas","UsFlag");
    Nation nation=UnitedStates;
    bool countryChosen;

    void CreateColonyDashboard(Transform canvas)
    {
        reserves[0]=colonyBalance.foodReserve;
        reserves[1]=colonyBalance.waterReserve;
        reserves[2]=colonyBalance.oxygenReserve;
        var button=Rect("Colony statistics",canvas,TopLeft,TopLeft,new Vector2(300,-17),new Vector2(190,43));
        HudButton(button,()=>{colonyPanel.gameObject.SetActive(!colonyPanel.gameObject.activeSelf); RefreshColonyDashboard();});
        Centered(button,"Статистика колонии",15,Light);
        colonyPanel=Rect("Colony dashboard",canvas,Middle,Middle,Vector2.zero,new Vector2(714,480));
        Fill(colonyPanel,HudSurface);
        var close=Rect("Close statistics",colonyPanel,Vector2.one,Vector2.one,new Vector2(-12,-10),new Vector2(38,35));
        HudButton(close,()=>colonyPanel.gameObject.SetActive(false));
        Centered(close,"×",22,Light);
        var scrollBody=TravelScroll(colonyPanel,24,56,24,20,out _);
        scrollBody.anchorMax=new Vector2(1,1);
        scrollBody.sizeDelta=Vector2.zero;
        scrollBody.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        colonyReadout=Label(scrollBody,"",17,Light);
        colonyReadout.alignment=TextAlignmentOptions.TopLeft;
        WrapText(colonyReadout);
        colonyPanel.gameObject.SetActive(false);
    }

    void CreateCountrySelection(Transform canvas)
    {
        countryPanel=Stretch("Choose expedition country",canvas,0,0,0,0);
        Fill(countryPanel,new Color(.025f,.047f,.073f,.94f));
        var panel=Rect("United States",countryPanel,Middle,Middle,Vector2.zero,new Vector2(455,216));
        Fill(panel,HudSurface);
        Label(Stretch("Country heading",panel,24,82,24,18),$"Выбор страны\n{nation.Name} · {nation.Spaceport}",24,Light);
        var start=Rect("Start USA colony",panel,Bottom,Bottom,new Vector2(0,20),new Vector2(300,44));
        HudButton(start,()=>{countryChosen=true;countryPanel.gameObject.SetActive(false);});
        Centered(start,$"Начать экспедицию · {nation.Name}",17,Light);
        PortObject(panel,nation.Flag,"National flag",new Vector2(386,111),new Vector2(46,24));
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
        var text=new StringBuilder("<b>Статистика колонии</b>\n");
        text.AppendLine($"Сутки {colonyDay:F1} · Работают {workingSites} · Простой {stoppedSites}");
        string[] labels={"Еда, кг","Вода, л","Кислород, кг"};
        text.AppendLine("\nРесурс · запас / выпуск / расход / баланс за сутки");
        for(int i=0;i<3;i++)
        {
            double net=dailyOutput[i]-dailyDemand[i];
            string tint=net<-.001?"#FF7D89":net>.001?"#79DCA8":"#E3EAF2";
            text.AppendLine($"{labels[i]} · {reserves[i]:F1} / {dailyOutput[i]:F1} / {dailyDemand[i]:F1} / <color={tint}>{net:+0.0;-0.0;0.0}</color>"+
                (net<-.001?$" · запас на {reserves[i]/-net:F1} сут.":""));
        }
        text.AppendLine($"\nЭлектропитание · {gridStatus.text} · баланс {colonyPowerDelta:+0.0;-0.0;0.0} кВт");
        text.AppendLine($"\nНаселение: {staffingTotal[0]+staffingTotal[1]+staffingTotal[2]} · луноходы: {operations?.ActiveRovers??0} · лимит: {roverSlots}");
        for(int i=0;i<3;i++)
            text.AppendLine($"{ColonyPersonnel.RoleName((CrewProfession)i)} · {staffingTotal[i]} всего, {staffingUsed[i]} занято, "+
                $"{staffingTotal[i]-staffingUsed[i]} свободно, {staffingNeed[i]} нужно, дефицит {Math.Max(0,staffingNeed[i]-staffingTotal[i])}");
        int understaffed=0, unpowered=0;
        foreach(var site in placed)
        {
            if(site==null) continue;
            if(site.AssignedWorkers<site.RequiredWorkers) understaffed++;
            if(!site.HasPower) unpowered++;
        }
        text.AppendLine($"\nНехватка персонала: {understaffed} · без питания: {unpowered}");
        foreach(var site in placed)
        {
            if(site==null) continue;
            string state=!site.HasPower?"нет питания":site.AssignedWorkers<site.RequiredWorkers?
                $"штат {site.AssignedWorkers}/{site.RequiredWorkers}":"в работе";
            text.AppendLine($"{site.Definition.title} · {site.EffectiveWork:P0} · {state}");
        }
        colonyReadout.text=text.ToString();
    }

    float colonyPowerDelta;
}
