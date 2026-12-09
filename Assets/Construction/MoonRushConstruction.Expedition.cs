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
    readonly Image[] ecg=new Image[56];
    ColonyPersonnel.Member profileMember;
    ExpeditionSelection profileRover;
    float profileRate,profilePhase,nextProfileUpdate;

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
        for(int i=0;i<ecg.Length;i++)
        {
            ecg[i]=Fill(Rect("ЭКГ",grid,Vector2.zero,Middle,Vector2.zero,new Vector2(1,2)),StatsMint);
            ecg[i].raycastTarget=false;
        }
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
            text.Append($"\n{resourceNames[resource]}: {member.Supplies[resource]:0.##} {(resource==1?"л":"кг")} · {SupplyDuration(DaysForResource(resource))}");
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
        float targetRate=lost?0f:state.Contains("Отдых")?57f:state.Contains("Направ") || state.Contains("Идёт")?89f:
            WorkerLocation(profileMember)=="На поверхности Луны"?105f:72f;
        if(!lost && profileRate<=0f) profileRate=targetRate;
        profileRate=lost?0f:Mathf.MoveTowards(profileRate,targetRate,Time.unscaledDeltaTime*8f);
        bool critical=!lost && (profileMember.DaysWithoutSupply[1]>1d || profileMember.DaysWithoutSupply[0]>4d);
        profilePhase=Mathf.Repeat(profilePhase+Time.unscaledDeltaTime*profileRate/60f,1f);
        Color ink=lost?Color.gray:critical?StatsRed:StatsMint;
        subjectPulse.color=ink;
        subjectPulse.text=$"{Mathf.RoundToInt(profileRate)} уд/мин · {(lost?"Погиб":critical?"Критическое состояние":"Стабильно")}";
        Vector2 previous=new Vector2(0,28);
        for(int i=0;i<=ecg.Length;i++)
        {
            float x=i*353f/ecg.Length;
            float t=Mathf.Repeat(i*2.35f/ecg.Length-profilePhase,1f);
            float y=28f+(lost?0f:Wave(t));
            Vector2 point=new Vector2(x,y);
            if(i>0)
            {
                var segment=ecg[i-1];
                Vector2 delta=point-previous;
                segment.color=ink;
                segment.rectTransform.anchoredPosition=(point+previous)*.5f;
                segment.rectTransform.sizeDelta=new Vector2(delta.magnitude+.3f,1.8f);
                segment.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            }
            previous=point;
        }
    }

    static float Wave(float t)
    {
        if(t<.25f) return 4f*Mathf.Sin(t*Mathf.PI/.25f);
        if(t<.35f) return Mathf.Lerp(0,-6,(t-.25f)/.10f);
        if(t<.43f) return Mathf.Lerp(-6,23,(t-.35f)/.08f);
        if(t<.53f) return Mathf.Lerp(23,-10,(t-.43f)/.10f);
        if(t<.62f) return Mathf.Lerp(-10,0,(t-.53f)/.09f);
        if(t<.89f) return 6f*Mathf.Sin((t-.62f)*Mathf.PI/.27f);
        return 0f;
    }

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
