using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    ExpeditionSelection expeditionSelection;
    float nextExpeditionRefresh;
    readonly Dictionary<(ExpeditionObject kind, int index), Texture> expeditionPortraits =
        new Dictionary<(ExpeditionObject kind, int index), Texture>();
    readonly HashSet<(ExpeditionObject kind, int index)> pendingPortraits =
        new HashSet<(ExpeditionObject kind, int index)>();

    RectTransform subjectProfile,subjectGraph;
    ScrollRect subjectScroll;
    RawImage subjectPhoto;
    TMPro.TextMeshProUGUI subjectNumber,subjectName,subjectState,subjectPulse,subjectDetails;
    UnityEngine.UI.Button subjectLocate;
    const float EcgWidth=353f, EcgSpeed=6.5f, EcgPeriod=3.5f, EcgCycleWidth=EcgSpeed*EcgPeriod;
    static readonly Vector2[] EcgCycle={
        new Vector2(0f,0f),new Vector2(.08f,0f),new Vector2(.15f,2.5f),new Vector2(.20f,0f),
        new Vector2(.24f,-3f),new Vector2(.29f,13f),new Vector2(.36f,-5f),new Vector2(.42f,0f),
        new Vector2(.51f,3.5f),new Vector2(.62f,0f),new Vector2(1f,0f)
    };
    RectTransform ecgStrip;
    Image ecgFlatline;
    ColonyPersonnel.Member profileMember;
    ExpeditionSelection profileRover;
    float profileRate,nextProfileUpdate;
    double profileEcgStart;

    void CreateSubjectProfile(Transform canvas)
    {
        subjectProfile=Rect("Личное дело / паспорт",canvas,Vector2.one,Vector2.one,new Vector2(-24,-26),new Vector2(420,665));
        Round(Fill(subjectProfile,StatsBackground));
        subjectNumber=StatLabel(subjectProfile,"",18,11,330,24,16,Muted);
        var close=Rect("Закрыть дело",subjectProfile,Vector2.one,Vector2.one,new Vector2(-10,-8),new Vector2(38,35));
        HudButton(close,CloseSubjectProfile);
        Centered(close,"×",19,Light);
        var content=TravelScroll(subjectProfile,15,53,15,48,out subjectScroll);
        subjectPhoto=Thumbnail(Rect("Портрет или модель",content,TopLeft,TopLeft,new Vector2(0,0),new Vector2(142,142)),null);
        subjectName=StatLabel(content,"",155,5,220,64,23,Light,TMPro.FontStyles.Bold);
        FitHudText(subjectName,15,23);
        subjectState=StatLabel(content,"",155,74,220,62,15,Muted);
        FitHudText(subjectState,12,15);
        subjectGraph=Rect("Жизненные показатели",content,TopLeft,TopLeft,new Vector2(0,-153),new Vector2(377,131));
        Round(Fill(subjectGraph,StatsTile));
        StatLabel(subjectGraph,"Жизненные показатели",12,5,350,23,14,Muted);
        subjectPulse=StatLabel(subjectGraph,"",12,26,350,30,22,StatsMint,TMPro.FontStyles.Bold);
        var grid=Rect("Медицинская сетка",subjectGraph,TopLeft,TopLeft,new Vector2(12,-64),new Vector2(353,56));
        Fill(grid,StatsBackground);
        for(int i=1;i<12;i++)
            Fill(Rect("Вертикаль",grid,Vector2.zero,Vector2.zero,new Vector2(i*29,0),new Vector2(1,56)),StatsTrack).raycastTarget=false;
        for(int i=1;i<4;i++)
            Fill(Rect("Горизонталь",grid,Vector2.zero,Vector2.zero,new Vector2(0,i*14),new Vector2(353,1)),StatsTrack).raycastTarget=false;
        grid.gameObject.AddComponent<RectMask2D>();
        ecgStrip=Stretch("Лента ЭКГ",grid,0f,0f,0f,0f);
        int cycles=Mathf.CeilToInt(EcgWidth/EcgCycleWidth)+1;
        for(int cycle=0;cycle<cycles;cycle++)
            for(int point=1;point<EcgCycle.Length;point++)
                TravelLine(ecgStrip,EcgPoint(cycle,point-1),EcgPoint(cycle,point),1.35f,StatsMint);
        ecgFlatline=TravelLine(grid,new Vector2(0f,28f),new Vector2(EcgWidth,28f),1.35f,Color.gray);
        subjectDetails=StatLabel(content,"",0,301,378,250,16,Light);
        subjectDetails.alignment=TMPro.TextAlignmentOptions.TopLeft;
        WrapText(subjectDetails);
        var locate=Rect("Найти на карте",subjectProfile,Bottom,Bottom,new Vector2(0,8),new Vector2(387,38));
        subjectLocate=HudButton(locate,FollowProfileSubject);
        Centered(locate,"Найти на карте",16,Light);
        subjectProfile.gameObject.SetActive(false);
    }

    void CloseSubjectProfile()
    {
        if(subjectProfile!=null) subjectProfile.gameObject.SetActive(false);
        profileMember=null;
        profileRover=default;
    }

    void OpenSubjectProfile(ColonyPersonnel.Member member,ExpeditionSelection rover,bool follow)
    {
        if(subjectProfile==null) return;
        CloseInspection();
        profileMember=member;
        profileRover=rover;
        subjectPhoto.material=member?.Lost==true?MemorialMaterial():null;
        ShowThumbnail(subjectPhoto,member!=null?CrewPortrait(member):null);
        subjectPhoto.enabled=subjectPhoto.texture!=null;
        if(member==null && expeditionPortraits.TryGetValue((rover.Kind,rover.Index),out var cached))
        {
            ShowThumbnail(subjectPhoto,cached);
            subjectPhoto.enabled=cached!=null;
        }
        else if(member==null && pendingPortraits.Add((rover.Kind,rover.Index)))
            StartCoroutine(RenderStudio("Луноход",parent=>operations.CreatePortrait(rover,parent),shot=>
            {
                expeditionPortraits[(rover.Kind,rover.Index)]=shot;
                if(profileRover.Root==rover.Root)
                {
                    ShowThumbnail(subjectPhoto,shot);
                    subjectPhoto.enabled=shot!=null;
                }
            },()=>
            {
                pendingPortraits.Remove((rover.Kind,rover.Index));
                return profileRover.Root==rover.Root;
            }));
        subjectProfile.gameObject.SetActive(true);
        subjectProfile.SetAsLastSibling();
        subjectScroll.verticalNormalizedPosition=1f;
        nextProfileUpdate=0f;
        profileRate=0f;
        profileEcgStart=Time.unscaledTimeAsDouble;
        UpdateSubjectProfile();
        if(follow) FollowProfileSubject();
    }

    void FollowProfileSubject()
    {
        if(profileMember?.Lost==true) return;
        Transform target=profileMember!=null?operations?.WorkerRoot(profileMember):profileRover.Root;
        if(target==null) return;
        var member=profileMember;
        travelControls?.Follow(()=>member==null?target:member.Lost?null:operations.WorkerRoot(member));
    }

    string WorkerSupplySummary(ColonyPersonnel.Member member)
    {
        if(member.Lost || member.Arrival<0) return string.Empty;
        var text=new System.Text.StringBuilder("\n\n<b>Личные запасы и обеспеченность базы</b>");
        for(int resource=0;resource<3;resource++)
            text.Append($"\n{resourceNames[resource]}: {member.Supplies[resource]:0.##} {(resource==1?"л":"кг")} · {SurvivalDuration(DaysForResource(resource))}");
        return text.ToString();
    }

    void UpdateSubjectProfile()
    {
        if(subjectProfile==null || !subjectProfile.gameObject.activeSelf || travelScreen!=0) return;
        float canvasScale=Mathf.Max(.01f,hudCanvas.scaleFactor);
        float scalar=Mathf.Min(1.65f,Mathf.Min(Screen.width*.92f/(420f*canvasScale),Screen.height*.92f/(665f*canvasScale)));
        subjectProfile.localScale=Vector3.one*scalar;
        bool person=profileMember!=null, lost=profileMember?.Lost==true;
        if(Time.unscaledTime>=nextProfileUpdate)
        {
            nextProfileUpdate=Time.unscaledTime+.25f;
            subjectGraph.gameObject.SetActive(person);
            subjectLocate.gameObject.SetActive(!lost && (person?operations?.WorkerRoot(profileMember)!=null:profileRover.Active));
            subjectPhoto.material=lost?MemorialMaterial():null;
            Image background=subjectProfile.GetComponent<Image>();
            background.color=lost?new Color32(33,34,37,255):StatsBackground;
            subjectName.color=lost?Color.gray:Light;
            subjectDetails.color=lost?Color.gray:Light;
            if(person)
            {
                var member=profileMember;
                subjectNumber.text=$"Личное дело · {System.Array.IndexOf(personnel.Members,member)+1:000}";
                subjectName.text=member.Name;
                subjectState.text=$"{member.Age} лет · США\n{member.Role}\n{(lost?"Погиб":member.Assignment==null?"Свободный работник":"Работает")}";
                string activity=lost?"Погиб":operations?.WorkerActivity(member)??"Ожидает высадки";
                string residence=member.Arrival>=0?
                    $"На Луне: {System.Math.Max(0,colonyDay-member.Arrival):0.#} сут.\nДо конца миссии: {System.Math.Max(0,colonyBalance.expeditionDays-(colonyDay-member.Arrival)):0.#} сут.":"";
                string death=lost?$"\nДата: {member.DeathDate}\nПричина: {member.DeathCause}":"";
                subjectDetails.text=$"<b>Текущее занятие</b>\n{activity} · {WorkerLocation(member)}\n\n"+
                    $"<b>Рабочее место</b>\n{(lost?"Освобождено":member.Assignment??"Свободный работник")}\n\n"+
                    $"<b>Личные данные</b>\n{member.Home}\n{member.University}"+
                    (string.IsNullOrEmpty(member.ArrivalFlight)?"":$"\nРейс прибытия: {member.ArrivalFlight}")+
                    (string.IsNullOrEmpty(member.DeathFlight)?"":$"\nРейс гибели: {member.DeathFlight}")+
                    $"\n\n<b>Срок пребывания</b>\n{residence}{death}"+WorkerSupplySummary(member);
                if(lost && operations?.WorkerRoot(member) is Transform root) travelControls?.StopFollowing(root);
            }
            else
            {
                subjectNumber.text=$"Паспорт техники · {profileRover.Index+1:000}";
                subjectName.text=$"Луноход VIPER-{profileRover.Index+1:00}";
                subjectState.text=profileRover.Active?operations.CurrentActivity(profileRover):"Недоступен";
                subjectDetails.text=operations.RoverPassport(profileRover,colonyDay);
            }
            var rect=subjectDetails.rectTransform;
            rect.anchoredPosition=new Vector2(0,person?-301:-160);
            float height=subjectDetails.GetPreferredValues(subjectDetails.text,378,float.PositiveInfinity).y+12;
            rect.sizeDelta=new Vector2(378,height);
            subjectScroll.content.sizeDelta=new Vector2(0,-rect.anchoredPosition.y+height);
        }
        if(!person) return;
        string state=operations?.WorkerActivity(profileMember)??"Ожидает";
        bool critical=false;
        if(!lost && profileMember.Arrival>=0 && staffingTotal>0)
            for(int i=0;i<3;i++)
            {
                double rate=(dailyDemand[i]-dailyOutput[i])/staffingTotal;
                double survival=TimeToSupplyDeath(profileMember.Supplies[i],profileMember.DaysWithoutSupply[i],
                    forecastSupplyLevels[i],rate,SurvivalDays(i));
                critical|=survival<3d;
            }

        bool resting=state.StartsWith("Отдых");
        bool physical=state.StartsWith("Идёт") || state.StartsWith("Направ") || state.StartsWith("Несёт") ||
            state.StartsWith("Собирает") || state.StartsWith("Обслуживает") ||
            WorkerLocation(profileMember)=="На поверхности Луны" && !state.StartsWith("Ожидает");
        float targetRate=resting?56f:physical?92f:72f;
        if(critical) targetRate+=12f;
        if(!lost && profileRate<=0f) profileRate=targetRate;
        profileRate=lost?0f:Mathf.MoveTowards(profileRate,targetRate,Time.unscaledDeltaTime*3f);
        subjectPulse.color=lost?Color.gray:critical?StatsRed:StatsMint;
        string pulse=$"{Mathf.RoundToInt(profileRate)} уд/мин · {(lost?"Погиб":critical?"Критическое состояние":"Стабильно")}";
        if(subjectPulse.text!=pulse) subjectPulse.text=pulse;
        ecgStrip.gameObject.SetActive(!lost);
        ecgFlatline.gameObject.SetActive(lost);
        if(!lost)
            ecgStrip.anchoredPosition=new Vector2(-EcgOffset(Time.unscaledTimeAsDouble-profileEcgStart),0f);
    }

    static Vector2 EcgPoint(int cycle,int point)
    {
        Vector2 vertex=EcgCycle[point];
        return new Vector2((cycle+vertex.x)*EcgCycleWidth,28f+vertex.y);
    }

    internal static float EcgOffset(double seconds) => (float)((seconds%EcgPeriod)*EcgSpeed);

    void InspectExpedition(ExpeditionSelection selection)
    {
        if(selection.Passenger?.Person is ColonyPersonnel.Member person || selection.Kind==ExpeditionObject.Rover)
        {
            OpenSubjectProfile(selection.Passenger?.Person,selection,false);
            return;
        }
        if(expeditionSelection.Root==selection.Root) return;
        CloseInspection();
        SetCatalogOpen(false);
        expeditionSelection=selection;
        inspectionTitle.text=selection.Kind==ExpeditionObject.Wreck?"Обломки ракеты":selection.Kind==ExpeditionObject.Rocket && selection.Index==1?"Falcon 9":ExpeditionDossier.Title(selection);
        inspectionDescription.text=selection.Kind==ExpeditionObject.Wreck?operations.WreckDescription(selection.Root):selection.Kind==ExpeditionObject.Rocket?(operations.ParkedExpeditionManifest(selection.Root)??operations.ActiveRocketManifest()):
            ExpeditionDossier.Description(selection);
        inspectionPower.text="";
        inspectionCharacteristics.text="";
        RefreshRocketRemoval();
        var key=(selection.Kind,selection.Index);
        expeditionPortraits.TryGetValue(key,out Texture photo);
        if(selection.Passenger?.Person is ColonyPersonnel.Member member)
            photo=CrewPortrait(member);
        ShowThumbnail(inspectionImage,photo);
        inspectionImage.enabled=photo!=null;
        if(photo==null && selection.Kind!=ExpeditionObject.Wreck && pendingPortraits.Add(key))
            StartCoroutine(RenderStudio(inspectionTitle.text,parent=>operations.CreatePortrait(selection,parent),picture=>
            {
                expeditionPortraits[key]=picture;
                if(expeditionSelection.Active && expeditionSelection.Kind==key.Item1 && expeditionSelection.Index==key.Item2)
                {
                    inspectionImage.enabled=true;
                    ShowThumbnail(inspectionImage,picture);
                }
            }, () =>
            {
                pendingPortraits.Remove(key);
                return expeditionSelection.Active && expeditionSelection.Kind==key.Item1 && expeditionSelection.Index==key.Item2;
            }));
        inspectionPanel.gameObject.SetActive(true);
        nextExpeditionRefresh=0f;
        RefreshExpeditionCard();
        UpdateInspectionScale();
        ResetInspectionScroll();
    }

    void RefreshRocketRemoval()
    {
        bool wreck=expeditionSelection.Kind==ExpeditionObject.Wreck;
        bool rocket=expeditionSelection.Kind==ExpeditionObject.Rocket && operations!=null &&
            operations.IsParkedExpedition(expeditionSelection.Root);
        removeBuildingButton.gameObject.SetActive(wreck);
        if(wreck && !removalPending) removeBuildingLabel.text="Убрать обломки";
        if(expeditionSelection.Kind!=ExpeditionObject.Rocket) return;
        actionsPanel.gameObject.SetActive(rocket);
        if(!rocket) return;
        primaryAction.gameObject.SetActive(false);
        mapAction.gameObject.SetActive(false);
        deleteAction.gameObject.SetActive(true);
        actionsHint.text="";
        deleteActionText.text=removalPending?"Подтвердить удаление":"Удалить";
    }

    void RefreshExpeditionCard()
    {
        if(ReferenceEquals(expeditionSelection.Root,null)) return;
        if(!expeditionSelection.Active)
        {
            CloseInspection();
            return;
        }
        if(Time.unscaledTime<nextExpeditionRefresh) return;
        nextExpeditionRefresh=Time.unscaledTime+.4f;
        RefreshRocketRemoval();
        string activity=operations.CurrentActivity(expeditionSelection);
        if(expeditionSelection.Passenger?.Person is ColonyPersonnel.Member member && member.Arrival>=0)
        {
            double spent=System.Math.Max(0,colonyDay-member.Arrival);
            string currentActivity=activity;
            activity=$"{member.Profile}\nМестоположение: {WorkerLocation(member)}\nНа Луне {spent:F1} сут. · срок {colonyBalance.expeditionDays:F0} сут."+
                $" · осталось {System.Math.Max(0,colonyBalance.expeditionDays-spent):F1} сут.";
            if(member.Assignment!=null) activity+="\nНазначение: "+member.Assignment;
            activity+="\nТекущее занятие: "+currentActivity;
        }
        if(inspectionStock.text!=activity) inspectionStock.text=activity;
        inspectionStock.gameObject.SetActive(activity.Length>0);
    }
}
