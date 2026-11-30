using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    [Header("Earth supply missions")]
    [SerializeField, Min(1f)] float transitSeconds=26f;
    readonly LunarDelivery delivery=new LunarDelivery();
    RectTransform travelOverlay, travelFrame, orbitView, portView, manifestPanel, loadPanel, launchRisk;
    RectTransform rocketPicker,payloadCard;
    TextMeshProUGUI payloadTitle,payloadDetails;
    RawImage payloadPhoto;
    LunarDelivery.Cargo inspectedPayload;
    bool rocketSelected;
    int selectedForFlight;
    TextMeshProUGUI banner, manifest, capacityLabel, launchLabel, fuelGauge;
    RectTransform fuelFill;
    RectTransform cargoMeter;
    Button launchControl, launchFromPad, followFlight, smallRocketButton, largeRocketButton;
    readonly List<(LunarDelivery.Cargo item,TextMeshProUGUI quantity,Button less,Button more)> cargoRows=
        new List<(LunarDelivery.Cargo,TextMeshProUGUI,Button,Button)>();
    readonly RectTransform[] loadPages=new RectTransform[3];
    readonly Button[] loadTabs=new Button[3];
    readonly TextMeshProUGUI[] loadTabLabels=new TextMeshProUGUI[3];
    ScrollRect cargoScroll;
    int travelScreen, displayedCategory;
    float travelRefresh;
    CanvasGroup travelFade;
    LunarDelivery.Stage lastDeliveryStage;
    bool travelControlsEnabled;
    int lunarCullingMask;
    CameraClearFlags lunarClearFlags;
    Color lunarBackground;
    MoonRushCamera travelControls;
    LunarColonyOperations.DeliveredCargo inspectedCargo;

    void InspectDeliveredCargo(LunarColonyOperations.DeliveredCargo cargo)
    {
        if(inspectedCargo==cargo) return;
        CloseInspection();
        SetCatalogOpen(false);
        inspectedCargo=cargo;
        inspectionTitle.text=cargo.Name;
        inspectionDescription.text=cargo.Description;
        inspectionPower.text="";
        inspectionCharacteristics.text=$"Контейнер №{cargo.Number} | {cargo.Type}\nКоличество: {cargo.Quantity}\nМасса: {cargo.Mass:N0} кг\nРейс: {cargo.Flight}";
        inspectionStock.gameObject.SetActive(false);
        removeBuildingButton.gameObject.SetActive(false);
        inspectionImage.enabled=true;
        ShowThumbnail(inspectionImage,cargo.Image!=null?cargo.Image:FlightPicture("Crate"));
        inspectionPanel.gameObject.SetActive(true);
        UpdateInspectionScale();
        ResetInspectionScroll();
    }

    Texture2D FlightPicture(string name)=>Resources.Load<Texture2D>("Flight/"+name);

    RawImage FlightBackdrop(Transform view,string label,string resource)
    {
        var texture=FlightPicture(resource);
        var picture=Picture(Stretch(label,view,0,0,0,0),texture);
        picture.enabled=texture!=null;
        if(texture==null) Debug.LogError($"MOON RUSH: отсутствует изображение Flight/{resource}.",this);
        return picture;
    }

    void CreateTravel(Transform canvas)
    {
        travelControls=mapCamera.GetComponent<MoonRushCamera>();
        ChooseRocket(true);
        rocketSelected=false;
        delivery.RoverBatteryKwh=colonyBalance.roverBatteryKwh;
        delivery.AvailableGroundCrew=()=>staffingTotal[0]+staffingTotal[1]+staffingTotal[2];
        delivery.CargoUnloaded+=item=>
        {
            if(item.Supply>=0) reserves[item.Supply]+=item.Kilograms;
        };
        delivery.Journey=Mathf.Max(1f,transitSeconds);
        AddManifests();
        delivery.StockChanged+=RefreshButtons;
        var toggle=Rect("Open space map",canvas,Vector2.zero,Vector2.zero,new Vector2(30f,28f),new Vector2(216f,56f));
        HudButton(toggle,()=>ShowTravel(1));
        var icon=Thumbnail(Rect("Orbit",toggle,TopLeft,TopLeft,new Vector2(16,-12),new Vector2(32,32)),FlightPicture("Orbit"));
        icon.color=Accent;
        Label(Rect("Map title",toggle,TopLeft,TopLeft,new Vector2(58,-12),new Vector2(145,34)),
            "Карта",21,Light,FontStyles.Bold);

        travelOverlay=Stretch("Earth and Moon screens",canvas,0,0,0,0);
        Fill(travelOverlay,new Color32(3,7,15,255));
        travelFade=travelOverlay.gameObject.AddComponent<CanvasGroup>();
        travelFrame=Rect("Travel composition",travelOverlay,Middle,Middle,Vector2.zero,new Vector2(1440,810));
        orbitView=Stretch("Orbital map",travelFrame,0,0,0,0);
        portView=Stretch("Earth spaceport",travelFrame,0,0,0,0);
        orbitView.gameObject.AddComponent<RectMask2D>();
        portView.gameObject.AddComponent<RectMask2D>();
        CreateOrbitView();
        CreatePortView();

        TravelButton(travelFrame,"На лунную базу",1194,748,216,44,()=>ShowTravel(0));
        banner=TravelLabel(orbitView,"",30,785,940,60,21,Light);
        manifestPanel=TravelPanel(travelFrame,"Flight dossier",988,677,410,574);
        var dossierContent=TravelScroll(manifestPanel,18,55,18,45,out _);
        manifest=TravelLabel(dossierContent,"",0,0,350,400,18,Light);
        manifest.rectTransform.anchorMax=Vector2.one;
        manifest.rectTransform.sizeDelta=Vector2.zero;
        manifest.alignment=TextAlignmentOptions.TopLeft;
        var flow=dossierContent.gameObject.AddComponent<VerticalLayoutGroup>();
        flow.childControlHeight=true; flow.childControlWidth=true; flow.childForceExpandHeight=false;
        dossierContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        TravelButton(manifestPanel,"×",346,560,44,36,()=>manifestPanel.gameObject.SetActive(false));
        manifestPanel.gameObject.SetActive(false);
        travelOverlay.gameObject.SetActive(false);
    }

    void CreatePortView()
    {
        BuildSideport();
        TravelButton(portView,"К карте",30,90,174,44,()=>ShowTravel(1));
        loadPanel=TravelPanel(portView,"Mission preparation",850,685,552,590);
        TravelButton(loadPanel,"Тип ракеты",22,553,152,33,OpenRocketPicker);
        rocketPicker=TravelPanel(portView,"Rocket selection",395,630,650,270);
        TravelLabel(rocketPicker,"Тип ракеты",24,244,570,44,26,Light);
        smallRocketButton=TravelButton(rocketPicker,"Малая экспедиционная",24,184,287,48,()=>ChooseForLoading(true));
        largeRocketButton=TravelButton(rocketPicker,"Большая транспортная",339,184,287,48,()=>ChooseForLoading(false));
        TravelLabel(rocketPicker,$"{colonyBalance.smallModules} сооружения · {colonyBalance.smallSeats} места\nПосадка на грунт",24,119,285,65,16,Muted);
        TravelLabel(rocketPicker,$"{colonyBalance.largeModules} сооружения · {colonyBalance.largeSeats} мест\nПосадка только на станции",339,119,285,65,16,Muted);
        TravelButton(rocketPicker,"Закрыть",24,41,136,32,()=>rocketPicker.gameObject.SetActive(false));
        rocketPicker.gameObject.SetActive(false);
        payloadCard=TravelPanel(portView,"Payload specifications",471,654,347,496);
        payloadTitle=TravelLabel(payloadCard,"",18,476,266,62,19,Light);
        WrapText(payloadTitle);
        payloadPhoto=Thumbnail(Rect("Item image",payloadCard,TopLeft,TopLeft,new Vector2(18,-79),new Vector2(310,159)),null);
        payloadDetails=TravelLabel(payloadCard,"",18,241,310,219,15,Muted);
        FitHudText(payloadDetails,12,15);
        TravelButton(payloadCard,"×",299,479,34,32,ClosePayloadCard);
        payloadCard.gameObject.SetActive(false);
        TravelButton(loadPanel,"×",488,560,42,38,()=>{loadPanel.gameObject.SetActive(false); ClosePayloadCard();});
        TravelButton(loadPanel,"Рейс",391,560,86,38,ShowManifest);
        string[] tabs={"Персонал","Сооружения","Груз"};
        for(int i=0;i<tabs.Length;i++)
        {
            int index=i;
            loadTabs[i]=TravelButton(loadPanel,tabs[i],22+i*169,505,160,39,()=>ShowLoadCategory(index));
            loadTabLabels[i]=loadTabs[i].GetComponentInChildren<TextMeshProUGUI>();
        }
        var first=TravelScroll(loadPanel,16,159,16,138,out cargoScroll);
        for(int tab=0;tab<loadPages.Length;tab++)
        {
            var panel=tab==0?first:Rect("Cargo page",cargoScroll.viewport,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
            panel.anchorMax=Vector2.one;
            loadPages[tab]=panel;
            float y=0f;
            foreach(var item in delivery.Items)
            {
                if((int)item.Kind!=tab) continue;
                float height=item.Person==null?83f:112f;
                var row=Rect(item.Name,panel,TopLeft,TopLeft,new Vector2(0,-y),new Vector2(505,height));
                Round(Fill(row,HudTile));
                var photoFrame=Rect("Cargo photo",row,TopLeft,TopLeft,new Vector2(8,-8),new Vector2(90,65));
                var cargoPhoto=Thumbnail(photoFrame,item.Image);
                if(item.Person==null)
                {
                    MakeButton(photoFrame,Color.clear,()=>ShowPayloadCard(item));
                    var titleHit=Rect("Payload details",row,TopLeft,TopLeft,new Vector2(103,0),new Vector2(271,79));
                    MakeButton(titleHit,Color.clear,()=>ShowPayloadCard(item));
                    if(item.Robot || item.Image==null && item.Module.HasValue)
                        StartCoroutine(RenderStudio(item.Name,parent=>item.Robot?new LunarVehicleModels(OperationsMaterial).Rover(parent).Root:
                            Instantiate(catalogBuildings[item.Module.Value].prefab,parent).transform,shot=>
                            { item.Image=shot; ShowThumbnail(cargoPhoto,shot); if(inspectedPayload==item) ShowThumbnail(payloadPhoto,shot); }));
                }
                var title=Label(Rect("Payload item title",row,TopLeft,TopLeft,new Vector2(105,-5),new Vector2(272,35)),
                    item.Name,16,Light,FontStyles.Bold);
                FitHudText(title,14f,16f);
                var details=Label(Rect("Payload item details",row,TopLeft,TopLeft,new Vector2(105,-40),new Vector2(272,height-42f)),
                    $"{item.Description}\n{item.Kilograms:N0} кг",13,Muted);
                WrapText(details);
                var less=TravelButton(row,"−",383,65,30,47,()=>{delivery.Adjust(item,-1);RefreshTravel();});
                var qtd=TravelLabel(row,"0",420,57,41,30,16,Light);
                var more=TravelButton(row,"+",463,65,30,47,()=>{delivery.Adjust(item,1);RefreshTravel();});
                cargoRows.Add((item,qtd,less,more));
                if(item.Person!=null) personnelLabels[item.Person]=details;
                y+=height+8f;
            }
            panel.sizeDelta=new Vector2(0f,y);
        }
        fuelGauge=TravelLabel(loadPanel,"",20,153,516,28,15,Light);
        var fuelTrack=Rect("Fuel readout",loadPanel,TopLeft,TopLeft,new Vector2(22,-462),new Vector2(506,5));
        Fill(fuelTrack,HudTile).raycastTarget=false;
        fuelFill=Rect("Fuel volume",fuelTrack,new Vector2(0,.5f),new Vector2(0,.5f),Vector2.zero,new Vector2(0,5));
        Fill(fuelFill,Accent).raycastTarget=false;
        capacityLabel=TravelLabel(loadPanel,"",20,116,516,45,15,Light);
        var bar=Rect("Cargo capacity",loadPanel,TopLeft,TopLeft,new Vector2(22,-526),new Vector2(506,6));
        Fill(bar,HudTile);
        cargoMeter=Rect("Cargo used",bar,new Vector2(0f,.5f),new Vector2(0f,.5f),Vector2.zero,new Vector2(0,6));
        Fill(cargoMeter,Accent).raycastTarget=false;
        launchControl=TravelButton(loadPanel,"",22,50,506,39,FlightAction);
        launchLabel=launchControl.GetComponentInChildren<TextMeshProUGUI>();
        TravelButton(portView,"Подготовка / рейс",1040,94,362,45,OpenLaunchVehicle);
        launchFromPad=TravelButton(portView,"Запустить ракету",1040,150,362,45,FlightAction);
        followFlight=TravelButton(portView,"Следить за полётом",1040,150,362,45,()=>ShowTravel(1));
        launchRisk=TravelPanel(portView,"Launch risk",495,530,450,208);
        TravelLabel(launchRisk,"Посадочная площадка отсутствует",22,184,407,35,20,Light);
        var risk=TravelLabel(launchRisk,"Без площадки к моменту прибытия ракета потерпит крушение.",
            22,139,405,60,17,Light);
        WrapText(risk);
        TravelButton(launchRisk,"Отмена",22,50,123,35,()=>launchRisk.gameObject.SetActive(false));
        TravelButton(launchRisk,"Запустить на свой риск",160,50,265,35,ConfirmLaunch);
        launchRisk.gameObject.SetActive(false);
        ShowLoadCategory(0);
        loadPanel.gameObject.SetActive(false);
    }

    void AddManifests()
    {
        for(int i=0;i<personnel.Members.Length;i++)
        {
            var member=personnel.Members[i];
            delivery.Items.Add(new LunarDelivery.Cargo{Name=member.Name,Description=ColonyPersonnel.Duties(member.Profession),Person=member,
                Kilograms=150,Kind=LunarDelivery.Category.Crew,Image=FlightPicture("Portrait"+i)});
        }
        delivery.Items.Add(new LunarDelivery.Cargo{Name="Луноход",Description="Лунный монтаж и разгрузка",
            Robot=true,Kilograms=950,Kind=LunarDelivery.Category.Supplies,Image=FlightPicture("Crate")});
        var definitions=catalogBuildings;
        foreach(var kind in ColonyCatalog)
            if(kind!=BuildingKind.PressureCorridor && definitions.TryGetValue(kind,out var item)) Module(item);
        foreach(var kind in new[]{BuildingKind.ScienceLab,BuildingKind.ResearchModule,BuildingKind.MaterialsStation,BuildingKind.Refinery,BuildingKind.FuelWorks,BuildingKind.FuelStorage})
            if(definitions.TryGetValue(kind,out var item)) Module(item);
        Add("Продовольствие","Рационы длительного хранения",350,LunarDelivery.Category.Supplies,"Food",0);
        Add("Кислород","Баллоны для системы жизнеобеспечения",300,LunarDelivery.Category.Supplies,"LifeSupport",2);
        Add("Вода","Герметичные ёмкости",800,LunarDelivery.Category.Supplies,"Water",1);

        void Module(BuildingDefinition item)
        {
            delivery.Items.Add(new LunarDelivery.Cargo{Name=item.title,Description="Комплект в транспортном контейнере",
                Kilograms=Mathf.RoundToInt(item.footprintRadius*340f),Kind=LunarDelivery.Category.Modules,Module=item.kind,Image=item.thumbnail});
        }
        void Add(string name,string detail,int mass,LunarDelivery.Category kind,string image,int supply=-1) =>
            delivery.Items.Add(new LunarDelivery.Cargo{Name=name,Description=detail,Kilograms=mass,Kind=kind,Supply=supply,Image=FlightPicture(image) ?? FlightPicture(kind==LunarDelivery.Category.Crew?"Crew":"Crate")});
    }

    readonly Dictionary<ColonyPersonnel.Member,TextMeshProUGUI> personnelLabels=new Dictionary<ColonyPersonnel.Member,TextMeshProUGUI>();
    void ChooseRocket(bool small)
    {
        if(delivery.State!=LunarDelivery.Stage.Planning || !small && LandingPad()==null) return;
        int seats=small?colonyBalance.smallSeats:colonyBalance.largeSeats;
        int modules=small?colonyBalance.smallModules:colonyBalance.largeModules;
        int mass=small?colonyBalance.smallMass:colonyBalance.largeMass;
        int packed=0;
        foreach(var item in delivery.Items)
            if(item.Kind==LunarDelivery.Category.Modules) packed+=item.Count;
        if(delivery.Mass>mass || delivery.Passengers+delivery.Robots*2>seats || packed>modules) return;
        delivery.Small=small;
        delivery.SeatLimit=seats;
        delivery.ModuleLimit=modules;
        delivery.MassLimit=mass;
        if(loadPanel!=null) RefreshTravel();
    }

    string RosterStatus(ColonyPersonnel.Member member)
    {
        string place=member.Lost?"Погиб в экспедиции":member.InFlight?"В составе рейса":
            member.Arrival<0?"Земля · доступен":$"Луна · {colonyDay-member.Arrival:F1}/{colonyBalance.expeditionDays:F0} сут.";
        return $"{member.Role}, {member.Age} лет · {nation.Name}\n{place}\n{ColonyPersonnel.Duties(member.Profession)}";
    }

    void OpenRocketPicker()
    {
        if(delivery.State!=LunarDelivery.Stage.Planning) return;
        ClosePayloadCard();
        loadPanel.gameObject.SetActive(false);
        rocketPicker.gameObject.SetActive(true);
        RefreshTravel();
    }

    void ChooseForLoading(bool small)
    {
        ChooseRocket(small);
        if(delivery.Small!=small) return;
        rocketSelected=true;
        selectedForFlight=delivery.Number;
        rocketPicker.gameObject.SetActive(false);
        loadPanel.gameObject.SetActive(true);
        RefreshTravel();
    }

    void ClosePayloadCard()
    {
        inspectedPayload=null;
        if(payloadCard!=null) payloadCard.gameObject.SetActive(false);
    }

    void ShowPayloadCard(LunarDelivery.Cargo item)
    {
        inspectedPayload=item;
        payloadCard.gameObject.SetActive(true);
        RefreshPayloadCard();
    }

    internal static double ResourceDays(double quantity,double dailyRate,int people) =>
        people<=0 || dailyRate<=0?0:quantity/(dailyRate*people);

    void RefreshPayloadCard()
    {
        var item=inspectedPayload;
        if(item==null) return;
        payloadTitle.text=item.Name;
        ShowThumbnail(payloadPhoto,item.Image);
        if(item.Module is BuildingKind kind && catalogBuildings.TryGetValue(kind,out var definition))
        {
            var rule=CrewRequirement(kind);
            string crew=rule.count==0?"Автоматический":$"{ColonyPersonnel.RoleName(rule.role)} × {rule.count}";
            payloadDetails.text=$"{definition.description}\n\nЗона монтажа: Ø {definition.footprintRadius*2:F1} м\nШтат: {crew}\n"+
                $"Мощность: {definition.powerDemandKw:F1} кВт"+(definition.capacity>0?$"\nВместимость: {definition.capacity}":"")+
                PayloadProduction(kind,definition);
        }
        else if(item.Robot)
            payloadDetails.text=$"Автономная разгрузка и монтаж сооружений.\n\nМест в ракете: 2\nМасса: {item.Kilograms:N0} кг"+
                $"\nМонтажный аккумулятор: {colonyBalance.roverBatteryKwh:F0} кВт·ч";
        else
        {
            double rate=item.Supply==0?colonyBalance.foodPerPerson:item.Supply==1?colonyBalance.waterPerPerson:colonyBalance.oxygenPerPerson;
            string unit=item.Supply==1?"л":"кг";
            int crew=delivery.Passengers;
            payloadDetails.text=$"В контейнере: {item.Kilograms:N0} {unit}\nНа человека в сутки: {rate:F2} {unit}"+
                $"\nОдин контейнер на человека: {ResourceDays(item.Kilograms,rate,1):F1} сут.\n\nКонтейнеров выбрано: {item.Count}"+
                $"\nДля экипажа ({crew}): "+(crew==0?"—":$"{ResourceDays((double)item.Count*item.Kilograms,rate,crew):F1} сут.");
        }
    }

    string PayloadProduction(BuildingKind kind,BuildingDefinition definition)=>kind switch
    {
        BuildingKind.Greenhouse=>$"\nДо {colonyBalance.greenhouseCapacity*colonyBalance.foodPerPerson:F1} кг еды/сут.",
        BuildingKind.WaterStation=>$"\nДо {colonyBalance.waterCapacity*colonyBalance.waterPerPerson:F1} л/сут.",
        BuildingKind.OxygenStation=>$"\nДо {colonyBalance.oxygenCapacity*colonyBalance.oxygenPerPerson:F1} кг кислорода/сут.",
        BuildingKind.SolarStation=>$"\nДо {definition.solarCapacityKw:F1} кВт при прямом освещении.",
        BuildingKind.MaterialsStation=>$"\nДо {definition.productionPerMinute*colonyBalance.secondsPerDay/60f:F1} ед. лунита/сут.",
        BuildingKind.Refinery=>$"\nДо {colonyBalance.refineryPerMinute*colonyBalance.secondsPerDay/60f:F1} ед. концентрата/сут.",
        BuildingKind.FuelWorks=>$"\nДо {colonyBalance.fuelPerMinute*colonyBalance.secondsPerDay/60f:F1} ед. топлива/сут.",
        BuildingKind.LandingPad=>"\nПринимает большие транспортные ракеты.",
        BuildingKind.CommandPost=>"\nУправляет энергосетью, полётами и луноходами.",
        BuildingKind.ScienceLab or BuildingKind.ResearchModule=>"\nИсследует образцы и открывает месторождения.",
        _=>""
    };

    void OpenLaunchVehicle()
    {
        if(delivery.State==LunarDelivery.Stage.Planning && !rocketSelected) OpenRocketPicker();
        else if(delivery.State<=LunarDelivery.Stage.Ready) loadPanel.gameObject.SetActive(true);
        else ShowManifest();
        RefreshTravel();
    }

    void FlightAction()
    {
        if(rocketSelected && delivery.State==LunarDelivery.Stage.Planning && delivery.Begin())
        {
            loadPanel.gameObject.SetActive(false);
            ClosePayloadCard();
        }
        else if(delivery.State==LunarDelivery.Stage.Ready)
        {
            if(!delivery.Small && LandingPad()==null) launchRisk.gameObject.SetActive(true);
            else ConfirmLaunch();
        }
        RefreshTravel();
    }

    void ConfirmLaunch()
    {
        launchRisk.gameObject.SetActive(false);
        delivery.Launch();
        loadPanel.gameObject.SetActive(false);
        RefreshTravel();
    }

    void ShowTravel(int screen)
    {
        if(travelScreen==0 && screen!=0)
        {
            SetDashboardOpen(false);
            lunarCullingMask=mapCamera.cullingMask;
            lunarClearFlags=mapCamera.clearFlags;
            lunarBackground=mapCamera.backgroundColor;
            // Keep the URP base camera presenting Display 1. The overlay owns the visible scene.
            mapCamera.cullingMask=0;
            mapCamera.clearFlags=CameraClearFlags.SolidColor;
            mapCamera.backgroundColor=new Color32(3,7,15,255);
            if(travelControls!=null) { travelControlsEnabled=travelControls.enabled; travelControls.enabled=false; }
            Cancel(); CloseInspection(); SetCatalogOpen(false);
        }
        if(travelScreen!=0 && screen==0)
        {
            mapCamera.cullingMask=lunarCullingMask;
            mapCamera.clearFlags=lunarClearFlags;
            mapCamera.backgroundColor=lunarBackground;
            if(travelControls!=null) travelControls.enabled=travelControlsEnabled;
        }
        launchRisk.gameObject.SetActive(false);
        rocketPicker.gameObject.SetActive(false);
        ClosePayloadCard();
        travelScreen=screen;
        travelOverlay.gameObject.SetActive(screen!=0);
        if(screen==0) return;
        travelFade.alpha=.35f;
        orbitView.gameObject.SetActive(screen==1);
        portView.gameObject.SetActive(screen==2);
        loadPanel.gameObject.SetActive(false);
        manifestPanel.gameObject.SetActive(false);
        planetCard.gameObject.SetActive(false);
        RefreshTravel();
        if(screen==1) AnimateOrbit();
        else AnimatePort();
    }

    void ShowManifest()
    {
        manifestPanel.gameObject.SetActive(true);
        manifest.text=delivery.Manifest()+"\n\n"+(travelScreen==2?SpaceportStatus():DeliveryStatus());
    }

    void ShowLoadCategory(int index)
    {
        displayedCategory=index;
        for(int i=0;i<loadPages.Length;i++)
        {
            bool current=i==index;
            loadPages[i].gameObject.SetActive(current);
            loadTabs[i].targetGraphic.color=current?Accent:HudTile;
            loadTabLabels[i].color=current?Panel:Light;
        }
        cargoScroll.content=loadPages[displayedCategory];
        cargoScroll.StopMovement();
        cargoScroll.content.anchoredPosition=Vector2.zero;
        cargoScroll.verticalNormalizedPosition=1f;
    }

    void TickTravel()
    {
        delivery.Tick(Time.deltaTime);
        if(delivery.State==LunarDelivery.Stage.Planning && selectedForFlight!=delivery.Number)
        {
            rocketSelected=false;
            selectedForFlight=delivery.Number;
        }
        UpdateRendezvous();
        if(travelScreen==0) return;
        if(Input.GetKeyDown(KeyCode.Escape))
        {
            if(launchRisk.gameObject.activeSelf) launchRisk.gameObject.SetActive(false);
            else if(rocketPicker.gameObject.activeSelf) rocketPicker.gameObject.SetActive(false);
            else if(payloadCard.gameObject.activeSelf) ClosePayloadCard();
            else if(manifestPanel.gameObject.activeSelf) manifestPanel.gameObject.SetActive(false);
            else if(travelScreen==1 && planetCard.gameObject.activeSelf) planetCard.gameObject.SetActive(false);
            else if(travelScreen==2 && loadPanel.gameObject.activeSelf) loadPanel.gameObject.SetActive(false);
            else ShowTravel(travelScreen==2?1:0);
            return;
        }
        var size=travelOverlay.rect.size;
        travelFrame.localScale=Vector3.one*Mathf.Min(size.x/1440,size.y/810);
        travelFade.alpha=Mathf.MoveTowards(travelFade.alpha,1f,Time.unscaledDeltaTime*4f);
        if(Time.unscaledTime>=travelRefresh || lastDeliveryStage!=delivery.State)
        {
            lastDeliveryStage=delivery.State; travelRefresh=Time.unscaledTime+.16f;
            RefreshTravel();
        }
        if(travelScreen==1) AnimateOrbit();
        else AnimatePort();
    }

    string DeliveryStatus()
    {
        var s=delivery.State;
        return s switch
        {
            LunarDelivery.Stage.Planning=>delivery.Containers>0 && !delivery.CanBegin?"Некому разгружать контейнеры":"Подготовка манифеста",
            LunarDelivery.Stage.Loading=>$"Загрузка · {delivery.Elapsed/delivery.LoadingTime:P0}",
            LunarDelivery.Stage.Ready=>"Груз на борту. Ракета готова к запуску",
            LunarDelivery.Stage.Countdown when delivery.CountdownHeld=>"Отсчёт приостановлен · освобождение стартовой зоны",
            LunarDelivery.Stage.Countdown=>$"Старт через {Mathf.CeilToInt(LunarDelivery.CountdownDuration-delivery.Elapsed)} с",
            LunarDelivery.Stage.Launch=>"Старт с Земли",
            LunarDelivery.Stage.Transit=>$"Перелёт · {delivery.Progress:P0} · до Луны {Mathf.CeilToInt(delivery.Journey-delivery.Elapsed)} с",
            LunarDelivery.Stage.Holding=>"Ожидание свободной посадочной площадки",
            LunarDelivery.Stage.Landing=>"Снижение над лунной базой",
            LunarDelivery.Stage.Crashing=>"Связь нестабильна · аварийное снижение",
            LunarDelivery.Stage.Unloading=>$"Разгрузка · {delivery.Delivered} из {delivery.Containers} контейнеров",
            _=>"Взлёт с Луны"
        };
    }

    string SpaceportStatus()
    {
        var stage=delivery.State;
        if(stage==LunarDelivery.Stage.Loading)
        {
            var phase=delivery.GroundOperation(out float progress,out int container);
            if(phase==LunarDelivery.GroundPhase.Cargo)
            {
                string operation=progress<.22f?"Доставка груза":progress<.57f?"Разгрузка грузовика":
                    progress<.77f?"Подъём контейнера":progress<.90f?"Передача контейнера в ракету":"Возврат техники";
                var parcel=delivery.PackedCargo(container)?.Contents;
                string contents=parcel==null?string.Empty:$" · {parcel.Name} · контейнер {container+1:N0}";
                return $"{operation} · {container+1}/{delivery.Containers}{contents}";
            }
            return phase switch
            {
                LunarDelivery.GroundPhase.Boarding=>"Посадка пассажиров",
                LunarDelivery.GroundPhase.Connect=>"Подключение оборудования",
                LunarDelivery.GroundPhase.Fuel=>$"Заправка · {delivery.FuelFraction:P0}",
                LunarDelivery.GroundPhase.Checks=>"Завершение технической проверки",
                _=>"Отвод платформ и освобождение площадки"
            };
        }
        return stage switch
        {
            LunarDelivery.Stage.Planning=>"Ожидание подготовки",
            LunarDelivery.Stage.Ready=>"Готовность к запуску",
            LunarDelivery.Stage.Countdown when delivery.CountdownHeld=>"Отсчёт приостановлен · освобождение стартовой зоны",
            LunarDelivery.Stage.Countdown=>$"Старт через {Mathf.CeilToInt(LunarDelivery.CountdownDuration-delivery.Elapsed)} с",
            LunarDelivery.Stage.Launch=>"Запуск ракеты",
            _=>"Запуск выполнен"
        };
    }

    void RefreshTravel()
    {
        if(travelScreen==1)
            banner.text=delivery.State<LunarDelivery.Stage.Launch?"Земля — Луна":"Земля — Луна\n"+DeliveryStatus();
        if(manifestPanel.gameObject.activeSelf) manifest.text=delivery.Manifest()+"\n\n"+(travelScreen==2?SpaceportStatus():DeliveryStatus());
        bool planning=delivery.State==LunarDelivery.Stage.Planning;
        smallRocketButton.interactable=planning;
        largeRocketButton.interactable=planning && LandingPad()!=null;
        int mass=delivery.Mass, passengers=delivery.Passengers;
        fuelGauge.text=$"Топливо · {delivery.FuelFraction:P0}";
        fuelFill.sizeDelta=new Vector2(506f*delivery.FuelFraction,5);
        capacityLabel.text=$"Груз {mass:N0} / {delivery.MassLimit:N0} кг · Осталось {delivery.MassLimit-mass:N0} кг\n{(delivery.Small?"Малая":"Большая")} · люди {passengers}, луноходы {delivery.Robots} · мест {passengers+delivery.Robots*2}/{delivery.SeatLimit} · сооружения {delivery.ModuleCount}/{delivery.ModuleLimit}";
        cargoMeter.sizeDelta=new Vector2(506f*mass/delivery.MassLimit,6);
        foreach(var row in cargoRows)
        {
            row.quantity.text=row.item.Count.ToString();
            row.less.interactable=planning && row.item.Count>0;
            row.more.interactable=rocketSelected && delivery.CanAdd(row.item);
            if(row.item.Person!=null)
                personnelLabels[row.item.Person].text=RosterStatus(row.item.Person);
        }
        launchFromPad.gameObject.SetActive(delivery.State==LunarDelivery.Stage.Ready && !loadPanel.gameObject.activeSelf);
        followFlight.gameObject.SetActive(delivery.State>=LunarDelivery.Stage.Launch);
        RefreshPayloadCard();
        launchControl.interactable=planning?rocketSelected && delivery.CanBegin:delivery.State==LunarDelivery.Stage.Ready;
        launchLabel.text=delivery.State==LunarDelivery.Stage.Ready?"Запустить ракету":planning?"Начать загрузку":SpaceportStatus();
    }

    RectTransform TravelPanel(Transform parent,string name,float x,float top,float width,float height)
    {
        var rect=Rect(name,parent,TopLeft,TopLeft,new Vector2(x,top-810f),new Vector2(width,height));
        Round(Fill(rect,HudSurface));
        return rect;
    }

    static float ReferenceHeight(Transform parent)=>((RectTransform)parent).rect.height;

    Button TravelButton(RectTransform parent,string caption,float x,float top,float width,float height,System.Action action)
    {
        var tile=Rect(caption,parent,TopLeft,TopLeft,new Vector2(x,top-ReferenceHeight(parent)),new Vector2(width,height));
        var button=HudButton(tile,()=>action());
        Centered(tile,caption,17,Light);
        return button;
    }

    TextMeshProUGUI TravelLabel(RectTransform parent,string caption,float x,float top,float width,float height,int size,Color color)
    {
        var label=Label(Rect("Travel text",parent,TopLeft,TopLeft,new Vector2(x,top-ReferenceHeight(parent)),new Vector2(width,height)),caption,size,color);
        WrapText(label);
        return label;
    }

    Image TravelLine(Transform parent,Vector2 a,Vector2 b,float width,Color tint)
    {
        var r=Rect("Orbit segment",parent,Vector2.zero,Middle,(a+b)*.5f,new Vector2((b-a).magnitude,width));
        r.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg);
        var image=Fill(r,tint); image.raycastTarget=false; return image;
    }

    RectTransform TravelScroll(RectTransform parent,float left,float bottom,float right,float top,out ScrollRect scroll)
    {
        var viewport=Stretch("Scroll viewport",parent,left,bottom,right,top);
        Fill(viewport,Color.clear);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll=viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport=viewport; scroll.horizontal=false; scroll.vertical=true;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        var content=Rect("Scroll content",viewport,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
        content.anchorMax=Vector2.one;
        scroll.content=content;
        return content;
    }
}
