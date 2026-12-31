using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    [Header("Earth supply missions")]
    [SerializeField, Min(1f)] float transitSeconds=26f;
    readonly LunarDelivery delivery=new LunarDelivery();
    RectTransform travelOverlay, travelFrame, orbitView, portView, manifestPanel, loadPanel, launchRisk, cancelFlightPanel;
    RectTransform rocketPicker,payloadCard;
    RawImage rocketChoiceIcon;
    Image loadingProgress;
    Button portRocketTypeControl, chooseCargoControl, loadRocketControl, launchFromPad, cancelFlightControl;
    TextMeshProUGUI rocketWarning;
    bool returnToLoadPanel;
    TextMeshProUGUI payloadTitle,payloadDetails;
    RawImage payloadPhoto, payloadFlag;
    RectTransform dossierCrew;
    string dossierCrewKey;
    readonly List<RectTransform> dossierPortraitRows=new();
    LunarDelivery.Cargo inspectedPayload;
    bool rocketSelected, pendingLandingRisk;
    long flightBudget=LunarEconomy.InitialBudget;
    TextMeshProUGUI earthFlightQuote, launchConfirmationQuote, launchRiskWarning, launchConfirmationLabel;
    long quotedCancellationFee;
    TextMeshProUGUI cancellationCost;
    int selectedForFlight;
    TextMeshProUGUI manifest, capacityLabel, launchLabel, cargoRocketTitle;
    RectTransform cargoMeter;
    Button launchControl, smallRocketButton, largeRocketButton;
    readonly List<(LunarDelivery.Cargo item,TextMeshProUGUI quantity,Button less,Button more)> cargoRows=
        new List<(LunarDelivery.Cargo,TextMeshProUGUI,Button,Button)>();
    readonly RectTransform[] loadPages=new RectTransform[2];
    readonly Button[] loadTabs=new Button[2];
    readonly TextMeshProUGUI[] loadTabLabels=new TextMeshProUGUI[2];
    ScrollRect cargoScroll;
    int travelScreen, displayedCategory;
    float travelRefresh;
    CanvasGroup travelFade;
    LunarDelivery.Stage lastDeliveryStage;
    bool travelControlsEnabled;
    int lunarCullingMask;
    CameraClearFlags lunarClearFlags;
    Color lunarBackground;
    UnityEngine.Rendering.Universal.UniversalAdditionalCameraData lunarCameraData;
    bool lunarPostProcessing;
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
        if(travelControls!=null)
        {
            travelControls.PointerOnUi=()=>IsOverInterface(Input.mousePosition);
            travelControls.InputSuspended=()=>journalDrag!=null && journalDrag.IsDragging;
        }
        delivery.SupplySecondsPerDay=colonyBalance.secondsPerDay;
        delivery.Ration=DailyRation;
        delivery.FlightCasualty=(member,flight,resource)=>ReportSurvivalDeath(member,SupplyDeathCause(resource),flight);
        delivery.RoverBatteryKwh=colonyBalance.roverBatteryKwh;
        delivery.SuppliesLanded+=RegisterLandedSupplies;
        delivery.Journey=Mathf.Max(1f,transitSeconds);
        AddManifests();
        delivery.StockChanged+=RefreshButtons;
        delivery.SuppliesLanded+=flight=>Grant(0,flight.LivingPassengers()>0);
        delivery.CargoDelivered+=flight=>ArchiveNotice(NoticeKind.Positive,flight.DeliverySummary(),flight.ArrivalUtcTicks,title:"Доставка на Луну");
        delivery.ModuleUsed+=kind=>
        {
            operations?.ConsumeDeliveredModule(kind);
            if(inspectedCargo!=null && (inspectedCargo.Root==null || !inspectedCargo.Root.gameObject.activeSelf))
                CloseInspection();
        };
        CreateLunarNavigation(canvas);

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

        CreateNavigation(orbitView,"Orbit navigation","На Землю","EarthShortcut",2,"На лунную базу","MoonShortcut",0);
        CreateFlightList();
        manifestPanel=TravelPanel(travelFrame,"Flight dossier",988,641,410,538);
        var dossierContent=TravelScroll(manifestPanel,18,55,18,45,out _);
        manifest=TravelLabel(dossierContent,"",0,0,350,400,18,Light);
        manifest.rectTransform.anchorMax=Vector2.one;
        manifest.rectTransform.sizeDelta=Vector2.zero;
        manifest.alignment=TextAlignmentOptions.TopLeft;
        var flow=dossierContent.gameObject.AddComponent<VerticalLayoutGroup>();
        flow.childControlHeight=true; flow.childControlWidth=true; flow.childForceExpandHeight=false;
        dossierContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        dossierCrew=Rect("Crew portraits",dossierContent,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
        AddVerticalFlow(dossierCrew,0,6f);
        TravelButton(manifestPanel,"×",346,524,44,36,()=>manifestPanel.gameObject.SetActive(false));
        followFlightButton=TravelButton(manifestPanel,"Следить за ракетой",18,46,374,36,FollowViewedFlight);
        manifestPanel.gameObject.SetActive(false);
        travelOverlay.gameObject.SetActive(false);
    }

    void CreatePortView()
    {
        BuildSideport();
        CreateNavigation(portView,"Earth navigation","На лунную базу","MoonShortcut",0,"Солнечная система","SolarSystem",1);
        PreparationIcon(TravelButton(portView,"Информация о полёте",1114,786,288,48,ShowManifest),"PortFlightLog",StatsMint);
        loadPanel=TravelPanel(portView,"Mission preparation",850,685,552,590);
        rocketPicker=TravelPanel(portView,"Rocket selection",102,668,1236,510);
        TravelLabel(rocketPicker,"Тип ракеты",24,486,690,42,27,Light);
        smallRocketButton=RocketOption(true,24);
        largeRocketButton=RocketOption(false,420);
        shuttleButton=RocketOption(false,816,true);
        rocketWarning=TravelLabel(rocketPicker,"",24,80,1188,62,17,Muted);
        WrapText(rocketWarning);
        TravelButton(rocketPicker,"×",1168,485,44,38,CloseRocketPicker);
        rocketPicker.gameObject.SetActive(false);
        payloadCard=TravelPanel(portView,"Payload specifications",471,654,347,496);
        payloadTitle=TravelLabel(payloadCard,"",18,476,266,62,19,Light);
        WrapText(payloadTitle);
        payloadFlag=Picture(Rect("Personnel dossier flag",payloadCard,TopLeft,TopLeft,
            new Vector2(260f,-30f),new Vector2(26f,15f)),PortTexture(nation.Flag));
        payloadFlag.gameObject.SetActive(false);
        payloadPhoto=Thumbnail(Rect("Item image",payloadCard,TopLeft,TopLeft,new Vector2(18,-79),new Vector2(310,131)),null);
        payloadDetails=TravelLabel(payloadCard,"",18,270,310,248,15,Muted);
        FitHudText(payloadDetails,12,15);
        TravelButton(payloadCard,"×",299,479,34,32,ClosePayloadCard);
        payloadCard.gameObject.SetActive(false);
        cargoRocketTitle=Label(Rect("Selected rocket",loadPanel,TopLeft,TopLeft,
            new Vector2(22f,-30f),new Vector2(436f,38f)),"",25,Light,FontStyles.Bold);
        TravelButton(loadPanel,"×",488,560,42,38,()=>{loadPanel.gameObject.SetActive(false); ClosePayloadCard(); RefreshTravel();});
        string[] tabs={"Персонал","Груз"};
        for(int i=0;i<tabs.Length;i++)
        {
            int index=i;
            loadTabs[i]=TravelButton(loadPanel,tabs[i],22+i*169,505,160,39,()=>ShowLoadCategory(index));
            loadTabLabels[i]=loadTabs[i].GetComponentInChildren<TextMeshProUGUI>();
        }
        var first=TravelScroll(loadPanel,16,243,27,138,out cargoScroll);
        var scrollTrack=Stretch("Cargo scrollbar",loadPanel,530,243,14,138);
        Fill(scrollTrack,HudTile);
        var slidingArea=Stretch("Handle track",scrollTrack,0,2,0,2);
        var thumb=Stretch("Cargo scroll thumb",slidingArea,0,0,0,0);
        var scrollbar=scrollTrack.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction=Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect=thumb;
        scrollbar.targetGraphic=Fill(thumb,Accent);
        cargoScroll.verticalScrollbar=scrollbar;
        for(int tab=0;tab<loadPages.Length;tab++)
        {
            var panel=tab==0?first:Rect("Cargo page",cargoScroll.viewport,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
            panel.anchorMax=Vector2.one;
            loadPages[tab]=panel;
            float y=0f;
            foreach(var item in delivery.Items)
            {
                if(item.Kind!=(tab==0?LunarDelivery.Category.Crew:LunarDelivery.Category.Supplies)) continue;
                const float height=83f;
                var row=Rect(item.Name,panel,TopLeft,TopLeft,new Vector2(0,-y),new Vector2(509,height));
                var background=(Image)MakeButton(row,HudTile,()=>ShowPayloadCard(item)).targetGraphic;
                Round(background);
                var photoFrame=Rect("Cargo photo",row,TopLeft,TopLeft,new Vector2(8,-8),new Vector2(90,65));
                var cargoPhoto=Thumbnail(photoFrame,item.Image);
                RawImage flag=null;
                if(item.Person!=null)
                    flag=Picture(Rect("Country flag",row,TopLeft,TopLeft,new Vector2(305,-52),new Vector2(27,15)),PortTexture(nation.Flag));
                var info=Rect("Payload information",row,TopLeft,TopLeft,new Vector2(343,-49),new Vector2(26,26));
                var infoBackground=(Image)MakeButton(info,Accent,()=>ShowPayloadCard(item)).targetGraphic;
                Round(infoBackground);
                Centered(info,"i",16,Panel);
                if(item.Robot)
                    StartCoroutine(RenderStudio(item.Name,parent=>new LunarVehicleModels(OperationsMaterial).Rover(parent).Root,shot=>
                        { item.Image=shot; ShowThumbnail(cargoPhoto,shot); if(inspectedPayload==item) ShowThumbnail(payloadPhoto,shot); }));
                var title=Label(Rect("Payload item title",row,TopLeft,TopLeft,new Vector2(105,-5),new Vector2(272,35)),
                    item.Name,16,Light,FontStyles.Bold);
                FitHudText(title,14f,16f);
                var details=Label(Rect("Payload item details",row,TopLeft,TopLeft,new Vector2(105,-40),new Vector2(232,height-42f)),
                    $"{item.Description}\n{item.Kilograms:N0} кг"+(item.Person==null?$" · {Cash(EarthItemCost(item))}":""),13,Muted);
                WrapText(details);
                if(item.Person!=null)
                {
                    var toggle=TravelButton(row,"Выбрать",383,65,112,47,()=>
                    {
                        AdjustFlightCargo(item,item.Count==0?1:-1);
                        RefreshTravel();
                    });
                    workerSelections.Add((item,toggle,toggle.GetComponentInChildren<TextMeshProUGUI>()));
                    personnelRows.Add((item.Person,row,details,cargoPhoto,flag,background,infoBackground));
                }
                else
                {
                    var less=TravelButton(row,"−",383,65,30,47,()=>{AdjustFlightCargo(item,-1);RefreshTravel();});
                    var qtd=TravelLabel(row,"0",420,57,41,30,16,Light);
                    var more=TravelButton(row,"+",463,65,30,47,()=>{AdjustFlightCargo(item,1);RefreshTravel();});
                    cargoRows.Add((item,qtd,less,more));
                }
                y+=height+8f;
            }
            panel.sizeDelta=new Vector2(0f,y+14f);
        }
        capacityLabel=TravelLabel(loadPanel,"",20,237,516,56,14,Light);
        earthFlightQuote=TravelLabel(loadPanel,"",20,166,516,105,14,Light);
        WrapText(earthFlightQuote);
        var bar=Rect("Cargo capacity",loadPanel,TopLeft,TopLeft,new Vector2(22,-413),new Vector2(506,6));
        Fill(bar,HudTile);
        cargoMeter=Rect("Cargo used",bar,new Vector2(0f,.5f),new Vector2(0f,.5f),Vector2.zero,new Vector2(0,6));
        Fill(cargoMeter,Accent).raycastTarget=false;
        launchControl=TravelButton(loadPanel,"",22,50,506,39,FlightAction);
        launchLabel=launchControl.GetComponentInChildren<TextMeshProUGUI>();
        chooseCargoControl=TravelButton(portView,"Выбрать экипаж и груз",1040,234,362,48,OpenLaunchVehicle);
        portRocketTypeControl=TravelButton(portView,"Выбрать ракету",1040,72,362,48,OpenRocketPicker);
        launchFromPad=TravelButton(portView,"Запустить ракету",1040,72,362,48,FlightAction);
        loadRocketControl=TravelButton(portView,"Начать загрузку",1040,72,362,48,FlightAction);
        cancelFlightControl=TravelButton(portView,"Отменить полёт",1040,126,362,48,ShowFlightCancellation);
        StyleAction(portRocketTypeControl,UiMint);
        StyleAction(launchFromPad,UiMint);
        StyleAction(loadRocketControl,UiMint);
        StyleAction(cancelFlightControl,new Color32(104,43,59,243));
        rocketChoiceIcon=PreparationIcon(portRocketTypeControl,"PortRocketPad",Panel);
        PreparationIcon(chooseCargoControl,"PortCrewCargo",StatsMint);
        PreparationIcon(loadRocketControl,"PortCargo",Panel);
        PreparationIcon(launchFromPad,"PortAscent",Panel);
        PreparationIcon(cancelFlightControl,"PortCancel",Light);
        var loadTrack=Stretch("Ход загрузки",loadRocketControl.transform,56,4,16,41);
        Fill(loadTrack,new Color32(27,65,68,155)).raycastTarget=false;
        loadingProgress=MeterFill(loadTrack,UiMint);
        loadTrack.gameObject.SetActive(false);
        cancelFlightPanel=TravelPanel(portView,"Flight cancellation",460,540,520,212);
        TravelLabel(cancelFlightPanel,"Отменить полёт?",22,188,470,40,23,Light);
        cancellationCost=TravelLabel(cancelFlightPanel,"",22,137,470,82,18,Light);
        TravelButton(cancelFlightPanel,"Назад",22,49,150,34,()=>{cancelFlightPanel.gameObject.SetActive(false); RefreshTravel();});
        StyleAction(TravelButton(cancelFlightPanel,"Подтвердить отмену",235,49,263,34,ConfirmFlightCancellation),
            new Color32(104,43,59,243));
        cancelFlightPanel.gameObject.SetActive(false);
        launchRisk=TravelPanel(portView,"Подтверждение рейса",460,565,520,320);
        TravelLabel(launchRisk,"Подтверждение запуска",22,294,476,34,21,Light);
        launchRiskWarning=TravelLabel(launchRisk,"Нет свободной посадочной площадки. Возможна авария.",
            22,253,476,44,16,NoticeYellow);
        WrapText(launchRiskWarning);
        launchConfirmationQuote=TravelLabel(launchRisk,"",22,204,476,129,16,Light);
        WrapText(launchConfirmationQuote);
        TravelButton(launchRisk,"Отмена",22,50,123,35,CancelLaunchRisk);
        launchConfirmationLabel=TravelButton(launchRisk,"Запустить ракету",166,50,332,35,ConfirmLaunch)
            .GetComponentInChildren<TextMeshProUGUI>();
        launchRisk.gameObject.SetActive(false);
        ShowLoadCategory(0);
        loadPanel.gameObject.SetActive(false);
    }

    void AddManifests()
    {
        industry.RequireLunariteResearch=true;
        int originalRosterSize=System.Math.Min(46,personnel.Members.Length);
        for(int i=0;i<originalRosterSize;i++) AddWorker(personnel.Members[i]);
        delivery.Items.Add(new LunarDelivery.Cargo{Name="Луноход",Description="Лунный монтаж и разгрузка",
            Robot=true,Kilograms=950,Kind=LunarDelivery.Category.Supplies,Image=FlightPicture("Crate")});
        // Older flight saves store manifest selections by catalog index.
        var definitions=catalogBuildings;
        foreach(var kind in ColonyCatalog)
            if(kind is not (BuildingKind.PressureCorridor or BuildingKind.DockingNode or BuildingKind.UnitedStatesFlag) &&
                definitions.TryGetValue(kind,out var item)) Module(item);
        foreach(var kind in new[]{BuildingKind.ScienceLab,BuildingKind.MaterialsStation,BuildingKind.Refinery,BuildingKind.FuelWorks,BuildingKind.FuelStorage})
            if(definitions.TryGetValue(kind,out var item)) Module(item);
        Add("Продовольствие","Запас продуктов для одного человека на 14 дней.",4,14*colonyBalance.foodPerPerson,"Food",0);
        Add("Кислород","Запас кислорода для одного человека на 14 дней.",20,14*colonyBalance.oxygenPerPerson,"LifeSupport",2);
        Add("Вода","Запас питьевой воды для одного человека на 14 дней.",4,14*colonyBalance.waterPerPerson,"Water",1);

        // Save manifests are indexed by catalog position: new crew follow the existing cargo.
        for(int i=originalRosterSize;i<personnel.Members.Length;i++) AddWorker(personnel.Members[i]);

        void AddWorker(ColonyPersonnel.Member member)
        {
            delivery.Items.Add(new LunarDelivery.Cargo{Name=member.Name,Description=member.Role,Person=member,
                Kilograms=150,Kind=LunarDelivery.Category.Crew,Image=CrewPortrait(member)});
        }

        void Module(BuildingDefinition item)
        {
            if(delivery.Items.Exists(cargo=>cargo.Module==item.kind)) return;
            delivery.Items.Add(new LunarDelivery.Cargo{Name=item.title,Description="Комплект в транспортном контейнере",
                Kilograms=Mathf.RoundToInt(item.footprintRadius*340f),Kind=LunarDelivery.Category.Modules,Module=item.kind,Image=item.thumbnail});
        }
        void Add(string name,string detail,int tare,double quantity,string image,int supply) =>
            delivery.Items.Add(new LunarDelivery.Cargo{Name=name,Description=detail,Kilograms=SupplyPackageMass(quantity,tare),ResourceQuantity=quantity,Kind=LunarDelivery.Category.Supplies,Supply=supply,Image=FlightPicture(image)});
    }

    readonly List<(ColonyPersonnel.Member member,RectTransform root,TextMeshProUGUI details,RawImage portrait,RawImage flag,Image background,Image infoBackground)>
        personnelRows=new List<(ColonyPersonnel.Member,RectTransform,TextMeshProUGUI,RawImage,RawImage,Image,Image)>();
    readonly List<(LunarDelivery.Cargo item,Button button,TextMeshProUGUI label)> workerSelections=new();
    Material memorialMaterial;
    static readonly Color MemorialBackground=new Color32(46,47,50,255);

    void SaveCrewMemorials() => SaveWorld();

    Material MemorialMaterial()
    {
        if(memorialMaterial==null && Resources.Load<Shader>("Flight/MemorialGrayscale") is Shader shader)
            memorialMaterial=new Material(shader);
        return memorialMaterial;
    }

    void RefreshCrewRoster()
    {
        int living=0;
        foreach(var row in personnelRows) if(!row.member.Lost) living++;
        int nextLiving=0, nextMemorial=living;
        foreach(var row in personnelRows)
        {
            bool lost=row.member.Lost;
            row.root.anchoredPosition=new Vector2(0f,-91f*(lost?nextMemorial++:nextLiving++));
            row.details.text=RosterStatus(row.member)+"\n"+WorkerLocation(row.member);
            if(!lost || row.background.color==MemorialBackground) continue;
            row.portrait.material=row.flag.material=MemorialMaterial();
            row.background.color=MemorialBackground;
            row.infoBackground.color=new Color32(120,122,126,255);
        }
    }
    Button RocketOption(bool small,int x,bool shuttle=false)
    {
        var card=Rect("Rocket option",rocketPicker,TopLeft,TopLeft,new Vector2(x,-72),new Vector2(384,345));
        var button=MakeButton(card,HudTile,()=>ChooseForLoading(small,shuttle));
        Round((Image)button.targetGraphic);
        var model=shuttle?LunarEconomy.Vehicle.Shuttle:small?LunarEconomy.Vehicle.Falcon9:LunarEconomy.Vehicle.Starship;
        var price=LunarEconomy.Vehicles[(int)model];
        var title=price.label;
        TravelLabel(card,title,16,337,352,33,20,Light);
        var photo=Thumbnail(Rect("Vehicle render",card,TopLeft,TopLeft,new Vector2(16,-43),new Vector2(352,166)),
            shuttle?ShuttleIcon:PortTexture(small?"ExpeditionVehicle":"TransferVehicle"));
        StartCoroutine(RenderStudio(title,parent=>
        {
            if(shuttle) return ShuttleModels.Shuttle(parent,OperationsMaterial).root;
            var previewRocket=new LunarVehicleModels(OperationsMaterial).Rocket(parent,small);
            previewRocket.exhaust.gameObject.SetActive(false);
            return previewRocket.root;
        },shot=>ShowThumbnail(photo,shot)));
        int seats=small?colonyBalance.smallSeats:colonyBalance.largeSeats;
        int mass=small?colonyBalance.smallMass:colonyBalance.largeMass;
        string landing=small?"Посадка на грунт. После разгрузки можно убрать вручную.":"Посадка на готовую станцию.";
        var stats=TravelLabel(card,shuttle?$"Припасы и промышленные грузы · до {ShuttleConfiguration.PayloadKg:N0} кг\nБез экипажа и луноходов\nПосадка в лунном аэропорту":$"Экипаж: до {seats}\nЛуноходы: до {seats/2} вместо экипажа\nГруз: до {mass:N0} кг\n{landing}",16,123,352,80,16,Light);
        WrapText(stats);
        FitHudText(stats,14,16);
        TravelLabel(card,$"Базовая стоимость рейса · {Cash(price.preparation+price.fuel)}",16,34,352,27,15,StatsMint);
        return button;
    }

    string RocketSelectionIssue(bool small)
    {
        int seats=small?colonyBalance.smallSeats:colonyBalance.largeSeats;
        int mass=small?colonyBalance.smallMass:colonyBalance.largeMass;
        if(delivery.Mass>mass || delivery.Passengers+delivery.Robots*2>seats)
            return $"Груз не помещается. Измените состав в меню рейса: до {seats} мест и {mass:N0} кг.";
        return null;
    }

    bool ChooseRocket(bool small)
    {
        if(delivery.State!=LunarDelivery.Stage.Planning || RocketSelectionIssue(small)!=null) return false;
        delivery.Small=small;
        delivery.Shuttle=false;
        delivery.ShuttleId=null;
        delivery.SeatLimit=small?colonyBalance.smallSeats:colonyBalance.largeSeats;
        delivery.ModuleLimit=small?colonyBalance.smallModules:colonyBalance.largeModules;
        delivery.MassLimit=small?colonyBalance.smallMass:colonyBalance.largeMass;
        return true;
    }

    static string RosterStatus(ColonyPersonnel.Member member) => $"{member.Role} · {member.Age} лет";

    // Water is billed at one kilogram per litre. The oxygen tare includes its pressure vessel.
    internal static int SupplyPackageMass(double contents,int tare) => (int)System.Math.Ceiling(contents+tare);

    void OpenRocketPicker()
    {
        if(delivery.State!=LunarDelivery.Stage.Planning) return;
        if(rocketPicker.gameObject.activeSelf) return;
        returnToLoadPanel=loadPanel.gameObject.activeSelf;
        ClosePayloadCard();
        loadPanel.gameObject.SetActive(false);
        manifestPanel.gameObject.SetActive(false);
        rocketWarning.text="";
        rocketPicker.SetAsLastSibling();
        rocketPicker.gameObject.SetActive(true);
        RefreshTravel();
    }

    void CloseRocketPicker()
    {
        rocketPicker.gameObject.SetActive(false);
        loadPanel.gameObject.SetActive(returnToLoadPanel);
        RefreshTravel();
    }

    void ChooseForLoading(bool small,bool shuttle=false)
    {
        if(shuttle)
        {
            if(delivery.State!=LunarDelivery.Stage.Planning || delivery.Passengers>0 || delivery.Robots>0 || delivery.Mass>ShuttleConfiguration.PayloadKg)
            {rocketWarning.text=$"Доступны только припасы массой до {ShuttleConfiguration.PayloadKg:N0} кг. Измените состав рейса."; return;}
            delivery.Small=false; delivery.Shuttle=true; delivery.ShuttleId=null;
            delivery.SeatLimit=0; delivery.ModuleLimit=0; delivery.MassLimit=ShuttleConfiguration.PayloadKg;
        }
        else if(!ChooseRocket(small))
        {
            rocketWarning.text=RocketSelectionIssue(small) ?? "Тип ракеты доступен для выбора до начала загрузки.";
            return;
        }
        rocketSelected=true;
        selectedForFlight=delivery.Number;
        CloseRocketPicker();
        AnimatePort();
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
        bool lost=item.Person?.Lost==true;
        payloadPhoto.material=lost?MemorialMaterial():null;
        payloadFlag.material=lost?memorialMaterial:null;
        payloadFlag.gameObject.SetActive(item.Person!=null);
        payloadCard.GetComponent<Image>().color=lost?MemorialBackground:HudSurface;
        ShowThumbnail(payloadPhoto,item.Image);
        if(item.Person!=null)
            payloadDetails.text=lost?
                $"Погиб\nПричина: {item.Person.DeathCause}\nДата: {item.Person.DeathDate}{(string.IsNullOrEmpty(item.Person.DeathFlight)?"":$"\nРейс: {item.Person.DeathFlight}")}\n\n{item.Person.Profile}":
                $"{item.Person.Profile}\nМестоположение: {WorkerLocation(item.Person)}\nСрок экспедиции: {colonyBalance.expeditionDays:F0} суток."+WorkerSupplySummary(item.Person);
        else if(item.Module is BuildingKind kind && catalogBuildings.TryGetValue(kind,out var definition))
        {
            var rule=CrewRequirement(kind);
            string crew=rule==0?"не требуется":rule.ToString();
            string energy=kind==BuildingKind.SolarStation?
                $"\nВыработка электроэнергии: до {definition.solarCapacityKw:0.#} кВт":
                definition.powerDemandKw>0?$"\nПотребление электроэнергии: {definition.powerDemandKw:0.#} кВт":"";
            string dispatch=kind==BuildingKind.CommandPost?
                "\n\nОдин работник управляет тремя зданиями или двумя луноходами. Командный пункт также учитывается в количестве зданий.":"";
            payloadDetails.text=CatalogText(definition.description)+"\n"+energy+
                $"\nНеобходимый персонал: {crew}"+(kind==BuildingKind.CargoHangar?"\nВместимость: 4 лунохода.\nБез ангара луноходы не могут работать.":definition.capacity>0?$"\nВместимость: {definition.capacity}":"")+
                PayloadProduction(kind,definition)+dispatch+
                (kind is BuildingKind.CommandPost or BuildingKind.AirlockCapsule or BuildingKind.Habitat or BuildingKind.SolarStation?
                    "\n\nНеобходим для основания базы":"")+(industry.CanOrder(kind)?"":"\n"+ColonyIndustry.OrderRequirement(kind));
        }
        else if(item.Robot)
            payloadDetails.text=$"Выполняет задачи при наличии работающего ангара и работника за пультом.\n\nМест в ракете: 2\nМасса: {item.Kilograms:N0} кг"+
                $"\nМонтажный аккумулятор: {colonyBalance.roverBatteryKwh:F0} кВт·ч\nДля исследований: 1 работник на {colonyBalance.roversPerDispatcher} лунохода";
        else
        {
            payloadDetails.text=item.Description+
                $"\n\nМасса упаковки: {item.Kilograms:N0} кг\nВыбрано упаковок: {item.Count}"+
                $"\nОбщая масса груза: {item.Count*item.Kilograms:N0} кг";
        }
    }

    string PayloadProduction(BuildingKind kind,BuildingDefinition definition)=>kind switch
    {
        BuildingKind.Greenhouse=>$"\nОбеспечивает продовольствием до {colonyBalance.greenhouseCapacity:F0} человек.",
        BuildingKind.WaterStation=>$"\nОбеспечивает водой до {colonyBalance.waterCapacity:F0} человек.",
        BuildingKind.OxygenStation=>$"\nОбеспечивает кислородом до {colonyBalance.oxygenCapacity:F0} человек.",
        BuildingKind.MaterialsStation=>$"\nДо {definition.productionPerMinute*colonyBalance.secondsPerDay/60f:F1} ед. лунита/сут.",
        BuildingKind.Refinery=>$"\nДо {colonyBalance.refineryPerMinute*colonyBalance.secondsPerDay/60f:F1} ед. концентрата/сут.",
        BuildingKind.FuelWorks=>$"\nДо {colonyBalance.fuelPerMinute*colonyBalance.secondsPerDay/60f:F1} ед. топлива/сут.",
        _=>""
    };

    void OpenLaunchVehicle()
    {
        if(rocketPicker.gameObject.activeSelf) return;
        if(delivery.State==LunarDelivery.Stage.Planning && !rocketSelected) OpenRocketPicker();
        else if(delivery.State<=LunarDelivery.Stage.Ready) loadPanel.gameObject.SetActive(true);
        else ShowManifest();
        RefreshTravel();
    }

    string WorkerLocation(ColonyPersonnel.Member member)
    {
        if(member.Lost) return "Погиб";
        if(member.Arrival>=0) return operations?.CrewLocation(member)??"На поверхности Луны";
        if(!member.InFlight) return "На Земле";
        foreach(var flight in orbitalFlights)
            if(flight.Mission.CrewManifest.Exists(p=>p.Person==member)) return "В космосе";
        if(delivery.State==LunarDelivery.Stage.Loading)
        {
            var phase=delivery.GroundOperation(out float progress,out _);
            if(phase==LunarDelivery.GroundPhase.Cargo) return "На Земле";
            if(phase==LunarDelivery.GroundPhase.Boarding)
            {
                int seat=delivery.CrewManifest.FindIndex(passenger=>passenger.Person==member);
                float elapsed=progress*(2f*(LunarDelivery.CrewBusDrive+LunarDelivery.CrewDoorPause)+
                    delivery.Passengers*LunarDelivery.CrewLiftTrip);
                float boardsAt=LunarDelivery.CrewBusDrive+LunarDelivery.CrewDoorPause+
                    (seat+.88f)*LunarDelivery.CrewLiftTrip;
                if(seat<0 || elapsed<boardsAt) return "На Земле";
            }
        }
        return "На борту ракеты";
    }

    void AdjustFlightCargo(LunarDelivery.Cargo item,int delta)
    {
        if(rocketSelected && delivery.Adjust(item,delta)) return;
        string reason=!rocketSelected?"Сначала выберите ракету":
            delivery.State!=LunarDelivery.Stage.Planning?"Состав рейса уже утверждён":
            item.Person?.Lost==true?"Сотрудник погиб":
            item.Person?.Arrival>=0?"Работник уже находится на Луне":
            item.Person?.InFlight==true?"Работник уже на борту ракеты":
            delta<0?"Этот груз не выбран":
            item.Kilograms>delivery.MassLimit-delivery.Mass?"Превышена допустимая масса груза":
            delivery.Shuttle?"Шаттл перевозит только припасы":
            item.Robot?"В ракете нет двух свободных мест для лунохода":"Все места в ракете заняты";
        Notify(NoticeKind.Warning,reason);
    }

    void FlightAction()
    {
        if(!rocketSelected || cancelFlightPanel.gameObject.activeSelf || pendingLandingRisk) return;
        if(delivery.Shuttle && !HasLunarAirport())
        {Notify(NoticeKind.Warning,ShuttleConfiguration.AirportRequired); RefreshTravel(); return;}
        var quote=EarthVehicleQuote();
        if(delivery.State==LunarDelivery.Stage.Planning && delivery.CanBegin)
        {
            if(!CanPay(quote.preparation+quote.fuel+EarthCargoCost()) || !delivery.Begin()) return;
            economy.launchPreparation=quote.preparation;
            RecordMoney("Подготовка "+quote.label,LunarEconomy.Category.Launch,-quote.preparation);
            loadPanel.gameObject.SetActive(false);
            ClosePayloadCard();
        }
        else if(delivery.State==LunarDelivery.Stage.Ready)
        {
            bool risky=!delivery.Shuttle && !delivery.Small && (operations==null || !operations.HasFreeLandingPad);
            pendingLandingRisk=true; // The same confirmation owns the launch action in both cases.
            launchRiskWarning.gameObject.SetActive(risky);
            launchConfirmationLabel.text=risky?"Запустить на свой риск":"Запустить ракету";
            launchRisk.gameObject.SetActive(true);
        }
        else if(delivery.State==LunarDelivery.Stage.Planning)
            Notify(NoticeKind.Warning,"Выберите экипаж или груз");
        RefreshTravel();
    }

    void ShowFlightCancellation()
    {
        if(!rocketSelected || delivery.State>LunarDelivery.Stage.Ready || pendingLandingRisk) return;
        quotedCancellationFee=delivery.State==LunarDelivery.Stage.Planning?0:LunarEconomy.CancellationFee;
        cancellationCost.text=$"Штраф: {Cash(quotedCancellationFee)}\nВозврат подготовки: {Cash(economy.launchPreparation)}"+
            $"\nБюджет после отмены: {Cash(flightBudget+economy.launchPreparation-quotedCancellationFee)}";
        cancelFlightPanel.gameObject.SetActive(true);
        RefreshTravel();
    }

    void ConfirmFlightCancellation()
    {
        if(!cancelFlightPanel.gameObject.activeSelf || !rocketSelected ||
            !CanPay(System.Math.Max(0L,quotedCancellationFee-economy.launchPreparation)) || !delivery.TryCancel()) return;
        RecordMoney("Возврат за отменённую подготовку",LunarEconomy.Category.Salvage,economy.launchPreparation);
        economy.launchPreparation=0;
        RecordMoney("Отмена рейса",LunarEconomy.Category.Launch,-quotedCancellationFee);
        cancelFlightPanel.gameObject.SetActive(false);
        loadPanel.gameObject.SetActive(false);
        manifestPanel.gameObject.SetActive(false);
        ClosePayloadCard();
        rocketSelected=false;
        RefreshTravel();
        AnimatePort();
    }

    void CancelLaunchRisk()
    {
        pendingLandingRisk=false;
        launchRisk.gameObject.SetActive(false);
        RefreshTravel();
    }

    void ConfirmLaunch()
    {
        pendingLandingRisk=false;
        launchRisk.gameObject.SetActive(false);
        if(delivery.State!=LunarDelivery.Stage.Ready) return;
        if(delivery.Shuttle && !HasLunarAirport())
        {Notify(NoticeKind.Warning,ShuttleConfiguration.AirportRequired); RefreshTravel(); return;}
        var quote=EarthVehicleQuote();
        long cargo=EarthCargoCost();
        long preparation=System.Math.Max(0L,quote.preparation-economy.launchPreparation);
        if(!CanPay(preparation+quote.fuel+cargo)) {RefreshTravel(); return;}
        delivery.Launch();
        if(delivery.State==LunarDelivery.Stage.Countdown)
        {
            if(preparation>0) RecordMoney("Подготовка "+quote.label,LunarEconomy.Category.Launch,-preparation);
            RecordMoney("Топливо · "+quote.label,LunarEconomy.Category.Fuel,-quote.fuel);
            RecordMoney("Груз · "+quote.label,LunarEconomy.Category.Launch,-cargo);
            if(delivery.Shuttle) AssignShuttleForDeparture();
            economy.launchPreparation=0;
            portBeforeLaunchPan=portCameraReturning?portPanGoal:portPan;
            portBeforeLaunchZoom=portCameraReturning?portZoomGoal:portZoom;
        }
        loadPanel.gameObject.SetActive(false);
        RefreshTravel();
    }

    RawImage PreparationIcon(Button button,string resource,Color color)
    {
        var rect=Rect("Значок этапа",button.transform,new Vector2(0,.5f),Middle,new Vector2(34,0),new Vector2(24,24));
        var icon=Picture(rect,Resources.Load<Texture2D>("Dashboard/"+resource));
        icon.color=color;
        icon.raycastTarget=false;
        return icon;
    }

    void CreateLunarNavigation(Transform canvas) =>
        lunarNavigation=CreateNavigation(canvas,"Lunar navigation","На Землю","EarthShortcut",2,
            "Солнечная система","SolarSystem",1);

    RectTransform CreateNavigation(Transform canvas,string name,string top,string topIcon,int topScreen,
        string bottom,string bottomIcon,int bottomScreen)
    {
        const float width=288f, gap=8f, padding=14f, iconSize=34f, iconGap=12f;
        const float height=LunarNavigationButtonHeight;
        Vector2 leftCenter=new Vector2(0f,.5f);
        var navigation=Rect(name,canvas,Vector2.zero,Vector2.zero,
            new Vector2(24f,24f),new Vector2(width,2f*height+gap));
        AddButton(top,top,topIcon,height+gap,topScreen);
        AddButton(bottom,bottom,bottomIcon,0f,bottomScreen);
        return navigation;

        void AddButton(string name,string title,string texture,float y,int screen)
        {
            var tile=Rect(name,navigation,Vector2.zero,Vector2.zero,new Vector2(0f,y),new Vector2(width,height));
            HudButton(tile,()=>ShowTravel(screen));
            var icon=Picture(Rect("Navigation icon",tile,leftCenter,leftCenter,new Vector2(padding,0f),
                new Vector2(iconSize,iconSize)),Resources.Load<Texture2D>("Dashboard/"+texture));
            icon.color=UiMint;
            icon.raycastTarget=false;
            const float labelStart=padding+iconSize+iconGap;
            var caption=Label(Rect("Navigation title",tile,leftCenter,leftCenter,new Vector2(labelStart,0f),
                new Vector2(width-labelStart-padding,height-8f)),title,18,Light,FontStyles.Bold);
            caption.alignment=TextAlignmentOptions.MidlineLeft;
            FitHudText(caption,15f,18f);
            caption.textWrappingMode=TextWrappingModes.NoWrap;
        }
    }

    void UpdateLunarNavigationScale()
    {
        if(lunarNavigation==null || !lunarNavigation.gameObject.activeSelf || hudCanvas==null) return;
        float scale=LunarNavigationScale(Screen.width,hudCanvas.scaleFactor,lunarNavigation.sizeDelta.x);
        if(!Mathf.Approximately(lunarNavigation.localScale.x,scale))
            lunarNavigation.localScale=Vector3.one*scale;
    }

    static float LunarNavigationScale(float screenWidth,float canvasScale,float panelWidth)
    {
        if(canvasScale<=0f) return 1f;
        const float minimumButtonPixels=40f;
        const float maximumScreenFraction=.75f;
        float minScale=minimumButtonPixels/(canvasScale*LunarNavigationButtonHeight);
        float maxScale=screenWidth*maximumScreenFraction/(canvasScale*panelWidth);
        return Mathf.Max(1f,Mathf.Min(minScale,maxScale));
    }

    const float LunarNavigationButtonHeight=48f;
    RectTransform lunarNavigation;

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
            if(mapCamera.TryGetComponent(out lunarCameraData))
            {
                lunarPostProcessing=lunarCameraData.renderPostProcessing;
                lunarCameraData.renderPostProcessing=false;
            }
            SuspendLunarLighting();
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
            if(lunarCameraData!=null) lunarCameraData.renderPostProcessing=lunarPostProcessing;
            if(travelControls!=null) travelControls.enabled=travelControlsEnabled;
        }
        CloseCatalogInfo();
        if(screen!=0) travelControls?.StopFollowing();
        cancelFlightPanel.gameObject.SetActive(false);
        launchRisk.gameObject.SetActive(screen==2 && pendingLandingRisk);
        rocketPicker.gameObject.SetActive(false);
        ClosePayloadCard();
        if(screen==2 && travelScreen!=2 && !portCameraReturning &&
            delivery.State is not (LunarDelivery.Stage.Countdown or LunarDelivery.Stage.Launch)) ResetPortFraming();
        travelScreen=screen;
        RefreshCableQuote();
        RefreshReturnQuote();
        activeFlightPanel.gameObject.SetActive(false);
        followedFlight=null;
        lunarNavigation.gameObject.SetActive(screen==0);
        lunarReadouts.gameObject.SetActive(screen==0);
        shortagePanel.gameObject.SetActive(false);
        RefreshLunarReadouts();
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

    void RegisterLandedSupplies(LunarDelivery flight)
    {
        for(int resource=0;resource<3;resource++)
        {
            reserves[resource]+=flight.DrawUndeliveredSupply(resource,double.MaxValue);
            AllocateSupplies(resource,DailyRation(resource));
        }
    }

    Texture CrewPortrait(ColonyPersonnel.Member member)
    {
        int index=System.Array.IndexOf(personnel.Members,member);
        return index>=0?FlightPicture("Portrait"+index):null;
    }

    void RefreshDossierPortraits()
    {
        var selected=new List<ColonyPersonnel.Member>();
        if(rocketSelected || viewedFlight!=null)
            foreach(var item in (viewedFlight??delivery).Items)
                if(item.Count>0 && item.Person!=null) selected.Add(item.Person);
        string key=string.Join("|",selected.ConvertAll(member=>member.Name+(member.Lost?"!":"")));
        if(key==dossierCrewKey) return;
        dossierCrewKey=key;
        foreach(var old in dossierPortraitRows)
        {
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
        }
        dossierPortraitRows.Clear();
        foreach(var member in selected)
        {
            var row=Rect(member.Name,dossierCrew,TopLeft,TopLeft,Vector2.zero,new Vector2(350f,58f));
            row.gameObject.AddComponent<LayoutElement>().preferredHeight=58f;
            var photo=Thumbnail(Rect("Crew portrait",row,TopLeft,TopLeft,new Vector2(4f,-4f),new Vector2(64f,50f)),
                CrewPortrait(member));
            if(member.Lost)
            {
                photo.material=MemorialMaterial();
                Round(Fill(row,new Color32(51,51,54,255)));
            }
            var name=Label(Stretch("Crew member",row,78f,4f,5f,4f),
                member.Name+(member.Lost?" · Погиб":""),16,member.Lost?Color.gray:Light);
            WrapText(name);
            dossierPortraitRows.Add(row);
        }
    }

    void ShowManifest()
    {
        viewedFlight=null;
        manifestPanel.gameObject.SetActive(true);
        RefreshTravel();
    }

    void ConfigureShuttleCargoRows(bool shuttle)
    {
        if(loadTabs[0].gameObject.activeSelf==!shuttle) return;
        loadTabs[0].gameObject.SetActive(!shuttle);
        float y=0f;
        foreach(var row in cargoRows)
        {
            var rect=(RectTransform)row.more.transform.parent;
            bool visible=!shuttle || !row.item.Robot;
            rect.gameObject.SetActive(visible);
            if(!visible) continue;
            rect.anchoredPosition=new Vector2(0f,-y);
            y+=rect.sizeDelta.y+8f;
        }
        loadPages[1].sizeDelta=new Vector2(0f,y+14f);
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

    static readonly Color UiMint=new Color32(145,241,211,255);
    RectTransform activeFlightPanel,flightListContent;
    TextMeshProUGUI flightCount;
    Button followFlightButton;
    OrbitalFlight followedFlight;
    readonly List<(OrbitalFlight flight,TextMeshProUGUI text,Image progress)> flightRows=new();

    void StyleAction(Button button,Color color)
    {
        button.targetGraphic.color=color;
        button.GetComponentInChildren<TextMeshProUGUI>().color=color==UiMint?Panel:Light;
    }

    void CreateFlightList()
    {
        var toggle=TravelButton(orbitView,"Активные рейсы · 0",1114,786,288,48,()=>
        {
            activeFlightPanel.gameObject.SetActive(orbitalFlights.Count>0 && !activeFlightPanel.gameObject.activeSelf);
            RefreshFlightList();
        });
        flightCount=toggle.GetComponentInChildren<TextMeshProUGUI>();
        activeFlightPanel=TravelPanel(orbitView,"Active flights",1015,729,387,320);
        flightListContent=TravelScroll(activeFlightPanel,10,10,10,10,out _);
        activeFlightPanel.gameObject.SetActive(false);
    }

    void RefreshFlightList()
    {
        if(flightCount==null) return;
        flightCount.text=$"Активные рейсы · {orbitalFlights.Count}";
        if(orbitalFlights.Count==0) activeFlightPanel.gameObject.SetActive(false);
        if(!activeFlightPanel.gameObject.activeSelf) return;
        bool changed=flightRows.Count!=orbitalFlights.Count;
        for(int i=0;!changed && i<flightRows.Count;i++) changed=flightRows[i].flight!=orbitalFlights[i];
        if(changed)
        {
            foreach(var row in flightRows)
            {
                var root=row.text.transform.parent.gameObject;
                root.SetActive(false);
                Destroy(root);
            }
            flightRows.Clear();
            foreach(var flight in orbitalFlights)
            {
                var row=Rect("Active flight",flightListContent,TopLeft,TopLeft,new Vector2(0,-flightRows.Count*104f),new Vector2(351,96));
                Round(Fill(row,HudTile));
                var label=TravelLabel(row,"",10,90,331,54,14,Light);
                TravelButton(row,"Подробнее",223,32,118,27,()=>OpenFlightDetails(flight));
                var progress=Fill(Rect("Flight progress",row,Vector2.zero,Vector2.zero,new Vector2(10,9),new Vector2(196,3)),UiMint);
                flightRows.Add((flight,label,progress));
            }
            flightListContent.sizeDelta=new Vector2(0,flightRows.Count*104f);
        }
        foreach(var row in flightRows)
        {
            var flight=row.flight.Mission;
            row.text.text=$"{FlightName(flight)} · {flight.Flight}\nЗемля → Луна · Людей: {flight.LivingPassengers()}\nДо прибытия: {FlightEta(flight)}";
            row.progress.rectTransform.sizeDelta=new Vector2(196f*flight.Progress,3f);
        }
    }

    static string FlightName(LunarDelivery mission)=>mission.VehicleName;
    static string FlightEta(LunarDelivery mission)=>mission.State==LunarDelivery.Stage.Transit?
        $"{Mathf.CeilToInt(Mathf.Max(0f,mission.Journey-mission.Elapsed))} с":"Ожидает посадки";

    static string FlightDetails(LunarDelivery mission)
    {
        var supplies=new double[3];
        for(int i=0;i<mission.Containers;i++)
        {
            var cargo=mission.PackedCargo(i);
            if(cargo?.Contents.Supply is >=0 and <3) supplies[cargo.Contents.Supply]+=cargo.ResourceQuantity;
        }
        return $"{FlightName(mission)} · {mission.Flight}\nЗемля → Луна\n"+
            $"Статус: {(mission.State==LunarDelivery.Stage.Transit?"В полёте":"Ожидает посадки")}\n"+
            $"Людей: {mission.LivingPassengers()}\nПродовольствие: {supplies[0]:0.##} кг\nВода: {supplies[1]:0.##} л\n"+
            $"Кислород: {supplies[2]:0.##} кг\nЛуноходы: {mission.Robots}\n"+
            $"Полёт завершён на {mission.Progress:P0}\nДо прибытия: {FlightEta(mission)}";
    }

    void OpenFlightDetails(OrbitalFlight flight)
    {
        viewedFlight=flight.Mission;
        activeFlightPanel.gameObject.SetActive(false);
        manifestPanel.gameObject.SetActive(true);
        RefreshTravel();
    }

    void FollowViewedFlight()
    {
        followedFlight=orbitalFlights.Find(f=>f.Mission==viewedFlight);
        if(followedFlight==null) return;
        solarOverview=false;
        focusedPlanet=null;
        orbitZoomGoal=Mathf.Max(.65f,orbitZoomGoal);
        manifestPanel.gameObject.SetActive(false);
    }

    sealed class OrbitalFlight
    {
        internal LunarDelivery Mission;
        internal Vector2 Rendezvous;
        internal RectTransform Marker, Ship;
        internal TransferRoute Route;
        internal bool RunwayReserved;
        internal string AirportId;
        internal Vector3 Runway,ImpactStart;
        internal Quaternion RunwayRotation=Quaternion.identity;
        internal float RunwayTime,ImpactTime;
        internal LunarDelivery.CrashReport ShuttleLoss;
        internal (Transform root,Transform exhaust,Transform gear) RunwayVehicle;
    }

    readonly List<OrbitalFlight> orbitalFlights=new();
    LunarDelivery viewedFlight;

    OrbitalFlight TrackOrbitalFlight(LunarDelivery mission,Vector2 rendezvous)
    {
        var flight=new OrbitalFlight{Mission=mission,Rendezvous=rendezvous};
        flight.Route=CreateTransferRoute($"Траектория {mission.Flight}");
        flight.Marker=Rect($"Рейс {mission.Flight}",orbitalWorld,Vector2.zero,Middle,Vector2.zero,new Vector2(45f,45f));
        MakeButton(flight.Marker,Color.clear,()=>
        {
            OpenFlightDetails(flight);
        });
        flight.Ship=Rect("Oriented transport",flight.Marker,Middle,Middle,Vector2.zero,new Vector2(32f,39f));
        Thumbnail(Stretch("Transport icon",flight.Ship,0,0,0,0),mission.Shuttle?ShuttleIcon:mission.Small?expeditionIcon:transportIcon);
        PositionOrbitalFlight(flight);
        Centered(Rect("Flight number",flight.Marker,TopLeft,TopLeft,new Vector2(-14f,5f),new Vector2(73f,19f)),
            mission.Flight,12,Light);
        orbitalFlights.Add(flight);
        return flight;
    }

    static void PositionOrbitalFlight(OrbitalFlight flight)
    {
        float progress=flight.Mission.Progress;
        flight.Marker.anchoredPosition=TransferPoint(progress,flight.Rendezvous);
        flight.Ship.localRotation=Quaternion.Euler(0,0,TransferHeading(progress,flight.Rendezvous));
    }

    void TickTravel()
    {
        PruneParkedShuttles();
        TickCommercialFlights();
        bool loading=delivery.State==LunarDelivery.Stage.Loading;
        delivery.Tick(Time.deltaTime);
        if(loading && delivery.State==LunarDelivery.Stage.Ready)
            Notify(NoticeKind.Positive,"Загрузка ракеты завершена");
        if(delivery.State==LunarDelivery.Stage.Transit)
        {
            BeginPortCameraReturn();
            var mission=delivery.DetachTransitMission();
            TrackOrbitalFlight(mission,rendezvousFlight==mission.Number?arrivalMoon:
                MoonPosition(Time.time+mission.Journey-mission.Elapsed));
            rocketSelected=false;
            if(mission.Shuttle)
            {
                ArchiveNotice(NoticeKind.Information,$"Space Shuttle отправился с Земли · рейс {mission.Flight}.");
                SaveWorld();
            }
        }
        foreach(var flight in orbitalFlights)
        {
            flight.Mission.ColonyDay=colonyDay;
            flight.Mission.Tick(Time.deltaTime);
            PositionOrbitalFlight(flight);
        }
        if(operations!=null)
            for(int i=0;i<orbitalFlights.Count;i++)
            {
                var flight=orbitalFlights[i];
                if(!(flight.Mission.Shuttle?TickShuttleArrival(flight):operations.TryAcceptArrival(flight.Mission))) continue;
                flight.Marker.gameObject.SetActive(false);
                Destroy(flight.Marker.gameObject);
                flight.Route.Root.gameObject.SetActive(false);
                Destroy(flight.Route.Root.gameObject);
                if(followedFlight==flight) followedFlight=null;
                if(viewedFlight==flight.Mission)
                {
                    viewedFlight=null;
                    manifestPanel.gameObject.SetActive(false);
                }
                orbitalFlights.RemoveAt(i);
                if(flight.ShuttleLoss!=null) ReportLunarImpact(flight.ShuttleLoss);
                else if(flight.Mission.Shuttle) SaveWorld();
                break;
            }
        if(delivery.State==LunarDelivery.Stage.Planning && selectedForFlight!=delivery.Number)
        {
            rocketSelected=false;
            selectedForFlight=delivery.Number;
        }
        UpdateRendezvous();
        if(travelScreen==0) return;
        if(Input.GetKeyDown(KeyCode.Escape))
        {
            if(cancelFlightPanel.gameObject.activeSelf) { cancelFlightPanel.gameObject.SetActive(false); RefreshTravel(); }
            else if(launchRisk.gameObject.activeSelf) CancelLaunchRisk();
            else if(rocketPicker.gameObject.activeSelf) CloseRocketPicker();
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
            LunarDelivery.Stage.Planning=>"Подготовка манифеста",
            LunarDelivery.Stage.Loading=>$"Загрузка · {delivery.Elapsed/delivery.LoadingTime:P0}",
            LunarDelivery.Stage.Ready=>"Груз на борту. Ракета готова к запуску",
            LunarDelivery.Stage.Countdown when delivery.CountdownHeld=>"Отсчёт приостановлен · освобождение стартовой зоны",
            LunarDelivery.Stage.Countdown=>$"Старт через {Mathf.CeilToInt(LunarDelivery.CountdownDuration-delivery.Elapsed)} с",
            LunarDelivery.Stage.Launch=>"Старт с Земли",
            LunarDelivery.Stage.Transit=>$"Перелёт · {delivery.Progress:P0} · до Луны {Mathf.CeilToInt(delivery.Journey-delivery.Elapsed)} с",
            LunarDelivery.Stage.Holding=>delivery.Small?"Поиск места посадки на грунт":"Проверка посадочной площадки",
            LunarDelivery.Stage.Landing=>"Снижение над лунной базой",
            LunarDelivery.Stage.Crashing=>"Связь нестабильна · аварийное снижение",
            LunarDelivery.Stage.Unloading=>$"Разгрузка · {delivery.Delivered} из {delivery.Containers} контейнеров",
            _=>"Разгрузка завершена"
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
                var parcel=delivery.VisualPackedCargo(container);
                string contents=parcel==null?string.Empty:parcel.Contents.Supply is >=0 and <3?
                    " · Припасы":$" · {parcel.Contents.Name}";
                return $"{operation} · {container+1}/{delivery.VisualContainers}{contents}";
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
        bool planning=delivery.State==LunarDelivery.Stage.Planning;
        if(manifestPanel.gameObject.activeSelf)
        {
            followFlightButton.gameObject.SetActive(travelScreen==1 && viewedFlight!=null &&
                orbitalFlights.Exists(f=>f.Mission==viewedFlight));
            manifest.text=viewedFlight!=null?FlightDetails(viewedFlight):planning && !rocketSelected?"Ракета не выбрана":
                delivery.Manifest()+"\n\n"+(travelScreen==2?SpaceportStatus():DeliveryStatus());
            RefreshDossierPortraits();
        }
        smallRocketButton.interactable=planning;
        largeRocketButton.interactable=planning;
        bool showRocketControls=!loadPanel.gameObject.activeSelf && !rocketPicker.gameObject.activeSelf &&
            !cancelFlightPanel.gameObject.activeSelf && !pendingLandingRisk;
        portRocketTypeControl.gameObject.SetActive(planning && showRocketControls);
        StyleAction(portRocketTypeControl,rocketSelected?HudTile:UiMint);
        rocketChoiceIcon.color=rocketSelected?StatsMint:Panel;
        ((RectTransform)portRocketTypeControl.transform).anchoredPosition=new Vector2(1040,
            (rocketSelected?180f:72f)-ReferenceHeight(portView));
        bool configuringRocket=planning && rocketSelected && showRocketControls;
        chooseCargoControl.gameObject.SetActive(configuringRocket);
        bool shuttleSelected=rocketSelected && delivery.Shuttle;
        ConfigureShuttleCargoRows(shuttleSelected);
        if(shuttleSelected && displayedCategory==0) ShowLoadCategory(1);

        cargoRocketTitle.text=rocketSelected?delivery.VehicleName:"";
        smallRocketButton.targetGraphic.color=rocketSelected && delivery.Small?new Color(.15f,.47f,.5f):HudTile;
        shuttleButton.targetGraphic.color=rocketSelected && delivery.Shuttle?new Color(.15f,.47f,.5f):HudTile;
        largeRocketButton.targetGraphic.color=rocketSelected && !delivery.Small && !delivery.Shuttle?new Color(.15f,.47f,.5f):HudTile;
        int mass=delivery.Mass, passengers=delivery.Passengers;
        capacityLabel.text=$"Масса груза: {mass:N0} / {delivery.MassLimit:N0} кг"+
            (shuttleSelected?"":$"\nВыбрано работников: {passengers} / {delivery.SeatLimit}")+
            $"\nКонтейнеры с припасами: {delivery.VisualSupplyContainers} · груз {Cash(EarthCargoCost())}";
        cargoMeter.sizeDelta=new Vector2(506f*mass/delivery.MassLimit,6);
        foreach(var row in cargoRows)
        {
            row.quantity.text=row.item.Count.ToString();
            row.less.interactable=true;
            row.more.interactable=true;
        }
        foreach(var worker in workerSelections)
        {
            var member=worker.item.Person;
            worker.label.text=member.Available?(worker.item.Count>0?"Выбран":"Выбрать"):WorkerLocation(member);
            worker.label.enableAutoSizing=true;
            worker.label.fontSizeMin=10f;
            worker.button.gameObject.SetActive(member.Available);
            worker.button.interactable=member.Available;
        }
        RefreshCrewRoster();
        var earthPrice=EarthVehicleQuote();
        long freightPrice=EarthCargoCost(), total=earthPrice.preparation+earthPrice.fuel+freightPrice;
        long remainder=flightBudget-total+economy.launchPreparation;
        string quote=$"Подготовка {Cash(earthPrice.preparation)} · топливо {Cash(earthPrice.fuel)}"+
            $"\nГруз {Cash(freightPrice)} · рейс {Cash(total)}\nОстаток бюджета {Cash(remainder)}";
        earthFlightQuote.text=quote;
        earthFlightQuote.color=remainder<0?StatsRed:Light;
        launchConfirmationQuote.text=quote;
        launchConfirmationQuote.color=earthFlightQuote.color;
        bool ready=delivery.State==LunarDelivery.Stage.Ready && !pendingLandingRisk;
        bool loading=delivery.State==LunarDelivery.Stage.Loading;
        loadRocketControl.gameObject.SetActive(configuringRocket || loading && showRocketControls);
        loadRocketControl.interactable=configuringRocket;
        float loaded=loading?Mathf.Clamp01(delivery.Elapsed/delivery.LoadingTime):0f;
        int percent=Mathf.Min(99,Mathf.FloorToInt(100f*loaded));
        loadingProgress.transform.parent.gameObject.SetActive(loading);
        SetMeter(loadingProgress,percent/100f);
        loadRocketControl.GetComponentInChildren<TextMeshProUGUI>().text=loading?$"Загрузка — {percent}%":"Начать загрузку";
        RefreshFlightList();
        launchFromPad.gameObject.SetActive(ready && showRocketControls);
        cancelFlightControl.gameObject.SetActive(rocketSelected && delivery.State<=LunarDelivery.Stage.Ready && showRocketControls);
        RefreshPayloadCard();
        launchControl.interactable=planning?rocketSelected:ready;
        launchLabel.text=planning?"Начать загрузку":ready?"Запустить ракету":SpaceportStatus();
    }

    RectTransform TravelPanel(Transform parent,string name,float x,float top,float width,float height)
    {
        var rect=Rect(name,parent,TopLeft,TopLeft,new Vector2(x,top-810f),new Vector2(width,height));
        Round(Fill(rect,HudSurface));
        AddHudBorder(rect);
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
