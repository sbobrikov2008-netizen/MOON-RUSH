using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    [Header("Earth supply missions")]
    [SerializeField, Min(1)] int cargoCapacityKg=48000;
    [SerializeField, Min(1)] int passengerCapacity=8;
    [SerializeField, Min(1f)] float transitSeconds=26f;
    readonly LunarDelivery delivery=new LunarDelivery();
    RectTransform travelOverlay, travelFrame, orbitView, portView, manifestPanel, loadPanel;
    TextMeshProUGUI banner, manifest, capacityLabel, launchLabel;
    RawImage earthGlobe, earthBlend, moonGlobe, moonBlend, portSky, firstStage, booster, lander, exhaust2D, freight2D, boarding2D;
    RectTransform tracker, routeLayer, cargoMeter, accessBridge;
    Button launchControl, launchFromPad, followFlight;
    readonly List<Image> flownRoute=new List<Image>();
    readonly List<RawImage> portTrucks=new List<RawImage>(), vapor=new List<RawImage>();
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
        inspectionCharacteristics.text=$"Тип груза: {cargo.Type}\nКоличество: {cargo.Quantity}\nМасса: {cargo.Mass:N0} кг\nРейс: {cargo.Flight}";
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
        delivery.MassLimit=Mathf.Max(1,cargoCapacityKg);
        delivery.SeatLimit=Mathf.Max(1,passengerCapacity);
        delivery.Journey=Mathf.Max(1f,transitSeconds);
        AddManifests();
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
        CreateOrbitView();
        CreatePortView();

        TravelButton(travelFrame,"На лунную базу",1194,748,216,44,()=>ShowTravel(0));
        banner=TravelLabel(travelFrame,"",30,785,940,60,21,Light);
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

    void CreateOrbitView()
    {
        Fill(orbitView,new Color32(3,7,15,255));
        FlightBackdrop(orbitView,"Distant stars","Stars");
        for(int orbit=0;orbit<2;orbit++)
        for(int i=0;i<40;i++)
        {
            Vector2 Point(int step)
            {
                float a=step*Mathf.PI/20f;
                return new Vector2(360+Mathf.Cos(a)*(260+orbit*50),449+Mathf.Sin(a)*(178+orbit*28));
            }
            TravelLine(orbitView,Point(i),Point(i+1),1f,new Color(.37f,.61f,.75f,.21f));
        }
        routeLayer=Stretch("Transfer route",orbitView,0,0,0,0);
        for(int i=0;i<64;i++)
        {
            Vector2 a=TransferPoint(i/64f),b=TransferPoint((i+1)/64f);
            TravelLine(routeLayer,a,b,1.5f,new Color(.47f,.71f,.78f,.42f));
            flownRoute.Add(TravelLine(routeLayer,a,b,2.5f,Accent));
        }
        (earthGlobe,earthBlend)=TravelPlanet("Земля",236,617,355,()=>ShowTravel(2));
        (moonGlobe,moonBlend)=TravelPlanet("Луна",1070,510,208,()=>ShowTravel(0));
        tracker=Rect("Transport tracker",orbitView,Vector2.zero,Middle,Vector2.zero,new Vector2(42,42));
        HudButton(tracker,ShowManifest);
        Thumbnail(Stretch("Lander marker",tracker,5,5,5,5),FlightPicture("Lander"));

        (RawImage,RawImage) TravelPlanet(string name,float x,float y,float size,System.Action select)
        {
            var body=Rect(name,orbitView,TopLeft,TopLeft,new Vector2(x,-(810-y)),new Vector2(size,size));
            var halo=HudButton(body,()=>select()).targetGraphic;
            halo.color=new Color32(44,108,132,40);
            var atlas=FlightPicture(name=="Земля"?"Earth":"Moon") as Texture2D;
            var raw=Picture(Stretch("Planet artwork",body,5,5,5,5),atlas);
            var blend=Picture(Stretch("Planet rotation blend",body,5,5,5,5),atlas);
            TravelLabel(orbitView,name,x+size*.36f,y-size-10,180,34,25,Light);
            return (raw,blend);
        }
    }

    void CreatePortView()
    {
        FlightBackdrop(portView,"Spaceport artwork","Spaceport");
        portSky=FlightBackdrop(portView,"High altitude","Stars");
        TravelButton(portView,"К карте",30,90,174,44,()=>ShowTravel(1));
        booster=PortSprite("Booster",99,375);
        firstStage=PortSprite("Booster",99,210);
        firstStage.uvRect=new Rect(0,0,1f,.56f);
        lander=PortSprite("Lander",99,108);
        exhaust2D=PortSprite("Flame",65,125);
        exhaust2D.transform.SetSiblingIndex(1);
        accessBridge=PortSprite("Truss",78,12).rectTransform;
        freight2D=PortSprite("Crate",29,22);
        boarding2D=PortSprite("Crew",18,21);
        for(int i=0;i<3;i++) portTrucks.Add(PortSprite("Truck",61,31));
        for(int i=0;i<8;i++) vapor.Add(PortSprite("Vapor",100,75));

        loadPanel=TravelPanel(portView,"Mission preparation",850,685,552,590);
        TravelLabel(loadPanel,"Подготовка рейса",22,564,335,48,26,Light);
        TravelButton(loadPanel,"×",488,560,42,38,()=>loadPanel.gameObject.SetActive(false));
        TravelButton(loadPanel,"Рейс",391,560,86,38,ShowManifest);
        string[] tabs={"Люди","Сооружения","Ресурсы"};
        for(int i=0;i<tabs.Length;i++)
        {
            int index=i;
            loadTabs[i]=TravelButton(loadPanel,tabs[i],22+i*169,505,160,39,()=>ShowLoadCategory(index));
            loadTabLabels[i]=loadTabs[i].GetComponentInChildren<TextMeshProUGUI>();
        }
        var first=TravelScroll(loadPanel,16,124,16,138,out cargoScroll);
        for(int tab=0;tab<loadPages.Length;tab++)
        {
            var panel=tab==0?first:Rect("Cargo page",cargoScroll.viewport,TopLeft,TopLeft,Vector2.zero,Vector2.zero);
            panel.anchorMax=Vector2.one;
            loadPages[tab]=panel;
            float y=0f;
            foreach(var item in delivery.Items)
            {
                if((int)item.Kind!=tab) continue;
                var row=Rect(item.Name,panel,TopLeft,TopLeft,new Vector2(0,-y),new Vector2(505,83));
                Round(Fill(row,HudTile));
                Thumbnail(Rect("Cargo photo",row,TopLeft,TopLeft,new Vector2(8,-8),new Vector2(90,65)),item.Image);
                var title=Label(Rect("Payload item title",row,TopLeft,TopLeft,new Vector2(105,-5),new Vector2(272,35)),
                    item.Name,16,Light,FontStyles.Bold);
                FitHudText(title,14f,16f);
                var details=Label(Rect("Payload item details",row,TopLeft,TopLeft,new Vector2(105,-40),new Vector2(272,41)),
                    $"{item.Description}\n{item.Kilograms:N0} кг",13,Muted);
                WrapText(details);
                var less=TravelButton(row,"−",383,65,30,47,()=>{delivery.Adjust(item,-1);RefreshTravel();});
                var qtd=TravelLabel(row,"0",420,57,41,30,16,Light);
                var more=TravelButton(row,"+",463,65,30,47,()=>{delivery.Adjust(item,1);RefreshTravel();});
                cargoRows.Add((item,qtd,less,more));
                y+=91f;
            }
            panel.sizeDelta=new Vector2(0f,y);
        }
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
        // Transparent hit areas follow the two stacked sprites.
        HudButton(Stretch("Select booster",booster.rectTransform,13,0,13,0),OpenLaunchVehicle).targetGraphic.color=Color.clear;
        HudButton(Stretch("Select lander",lander.rectTransform,18,0,18,0),OpenLaunchVehicle).targetGraphic.color=Color.clear;
        ShowLoadCategory(0);
        loadPanel.gameObject.SetActive(false);

        RawImage PortSprite(string name,float width,float height)
        {
            var image=Picture(Rect(name,portView,Vector2.zero,Bottom,Vector2.zero,new Vector2(width,height)),
                FlightPicture(name) as Texture2D);
            return image;
        }
    }

    void AddManifests()
    {
        Add("Инженер","Обслуживание оборудования и систем базы",150,LunarDelivery.Category.Crew,"Engineer");
        Add("Учёный","Анализ образцов и полевые исследования",150,LunarDelivery.Category.Crew,"Scientist");
        Add("Пилот","Управление транспортом и связь",150,LunarDelivery.Category.Crew,"Pilot");
        Add("Специалист экспедиции","Поддержка экипажа и полевых операций",150,LunarDelivery.Category.Crew,"Specialist");
        var definitions=catalogBuildings;
        foreach(var kind in ColonyCatalog)
            if(definitions.TryGetValue(kind,out var item)) Module(item);
        foreach(var kind in new[]{BuildingKind.ScienceLab,BuildingKind.MaterialsStation,BuildingKind.Refinery,BuildingKind.FuelWorks,BuildingKind.FuelStorage})
            if(definitions.TryGetValue(kind,out var item)) Module(item);
        Add("Продовольствие","Рационы длительного хранения",350,LunarDelivery.Category.Supplies,"Food");
        Add("Вода","Герметичные ёмкости",800,LunarDelivery.Category.Supplies,"Water");
        Add("Научное оборудование","Приборы для анализа и полевых работ",420,LunarDelivery.Category.Supplies,"Research");
        Add("Запасные детали","Ремонтные узлы и расходники",520,LunarDelivery.Category.Supplies,"Spares");
        Add("Строительные материалы","Панели, крепёж и металлический профиль",1100,LunarDelivery.Category.Supplies,"Materials");
        Add("Системы жизнеобеспечения","Фильтры и резервные насосы",750,LunarDelivery.Category.Supplies,"LifeSupport");

        void Module(BuildingDefinition item)
        {
            delivery.Items.Add(new LunarDelivery.Cargo{Name=item.title,Description="Комплект в транспортном контейнере",
                Kilograms=Mathf.RoundToInt(item.footprintRadius*340f),Kind=LunarDelivery.Category.Modules,Image=item.thumbnail});
        }
        void Add(string name,string detail,int mass,LunarDelivery.Category kind,string image) =>
            delivery.Items.Add(new LunarDelivery.Cargo{Name=name,Description=detail,Kilograms=mass,Kind=kind,Image=FlightPicture(image) ?? FlightPicture(kind==LunarDelivery.Category.Crew?"Crew":"Crate")});
    }

    void OpenLaunchVehicle()
    {
        if(delivery.State<=LunarDelivery.Stage.Ready) loadPanel.gameObject.SetActive(true);
        else ShowManifest();
        RefreshTravel();
    }

    void FlightAction()
    {
        if(delivery.State==LunarDelivery.Stage.Planning && delivery.Begin()) loadPanel.gameObject.SetActive(false);
        else if(delivery.State==LunarDelivery.Stage.Ready)
        {
            delivery.Launch();
            loadPanel.gameObject.SetActive(false);
        }
        RefreshTravel();
    }

    void ShowTravel(int screen)
    {
        if(travelScreen==0 && screen!=0)
        {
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
        travelScreen=screen;
        travelOverlay.gameObject.SetActive(screen!=0);
        if(screen==0) return;
        travelFade.alpha=.35f;
        orbitView.gameObject.SetActive(screen==1);
        portView.gameObject.SetActive(screen==2);
        loadPanel.gameObject.SetActive(false);
        manifestPanel.gameObject.SetActive(false);
        RefreshTravel();
        if(screen==1) AnimateOrbit();
        else AnimatePort();
    }

    void ShowManifest()
    {
        manifestPanel.gameObject.SetActive(true);
        manifest.text=delivery.Manifest()+"\n\n"+DeliveryStatus();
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
        if(travelScreen==0) return;
        if(Input.GetKeyDown(KeyCode.Escape))
        {
            if(manifestPanel.gameObject.activeSelf) manifestPanel.gameObject.SetActive(false);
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
            LunarDelivery.Stage.Planning=>"Выберите груз и специалистов",
            LunarDelivery.Stage.Loading=>$"Загрузка · {delivery.Elapsed/delivery.LoadingTime:P0}",
            LunarDelivery.Stage.Ready=>"Груз на борту. Ракета готова к запуску",
            LunarDelivery.Stage.Countdown=>$"Старт через {Mathf.CeilToInt(4f-delivery.Elapsed)} с",
            LunarDelivery.Stage.Launch=>"Старт с Земли",
            LunarDelivery.Stage.Transit=>$"Перелёт · {delivery.Progress:P0} · до Луны {Mathf.CeilToInt(delivery.Journey-delivery.Elapsed)} с",
            LunarDelivery.Stage.Holding=>"Ожидание свободной посадочной площадки",
            LunarDelivery.Stage.Landing=>"Снижение над лунной базой",
            LunarDelivery.Stage.Unloading=>$"Разгрузка · {delivery.Delivered} из {delivery.Containers} контейнеров",
            _=>"Взлёт с Луны"
        };
    }

    void RefreshTravel()
    {
        banner.text=(travelScreen==1?"Земля — Луна":"Земной космодром")+"\n"+DeliveryStatus();
        if(manifestPanel.gameObject.activeSelf) manifest.text=delivery.Manifest()+"\n\n"+DeliveryStatus();
        bool planning=delivery.State==LunarDelivery.Stage.Planning;
        int mass=delivery.Mass, passengers=delivery.Passengers;
        capacityLabel.text=$"Груз {mass:N0} / {delivery.MassLimit:N0} кг · Осталось {delivery.MassLimit-mass:N0} кг\nПассажиры {passengers} / {delivery.SeatLimit}";
        cargoMeter.sizeDelta=new Vector2(506f*mass/delivery.MassLimit,6);
        foreach(var row in cargoRows)
        {
            row.quantity.text=row.item.Count.ToString();
            row.less.interactable=planning && row.item.Count>0;
            row.more.interactable=planning && row.item.Kilograms<=delivery.MassLimit-mass &&
                (row.item.Kind!=LunarDelivery.Category.Crew || passengers<delivery.SeatLimit);
        }
        launchFromPad.gameObject.SetActive(delivery.State==LunarDelivery.Stage.Ready && !loadPanel.gameObject.activeSelf);
        followFlight.gameObject.SetActive(delivery.State>=LunarDelivery.Stage.Transit);
        launchControl.interactable=planning?mass>0:delivery.State==LunarDelivery.Stage.Ready;
        launchLabel.text=delivery.State==LunarDelivery.Stage.Ready?"Запустить ракету":planning?"Начать загрузку":DeliveryStatus();
    }

    static Vector2 TransferPoint(float t)=>Vector2.Lerp(new Vector2(533,465),new Vector2(1094,437),t)+
        Vector2.up*(Mathf.Sin(t*Mathf.PI)*145f);

    void AnimateOrbit()
    {
        RotatePlanet(earthGlobe,earthBlend,Time.unscaledTime*1.16f);
        RotatePlanet(moonGlobe,moonBlend,Time.unscaledTime*.56f);
        bool active=delivery.State>=LunarDelivery.Stage.Transit;
        tracker.gameObject.SetActive(active);
        routeLayer.gameObject.SetActive(active);
        for(int i=0;i<flownRoute.Count;i++) flownRoute[i].enabled=delivery.Progress>=(i+1f)/flownRoute.Count;
        float t=delivery.Progress;
        tracker.anchoredPosition=TransferPoint(t);
        Vector2 axis=TransferPoint(Mathf.Min(1,t+.01f))-TransferPoint(Mathf.Max(0,t-.01f));
        tracker.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg-90);
    }

    static void RotatePlanet(RawImage globe,RawImage blend,float position)
    {
        int current=Mathf.FloorToInt(position)%16;
        globe.uvRect=AtlasFrame(current);
        blend.uvRect=AtlasFrame((current+1)%16);
        blend.color=new Color(1f,1f,1f,position-Mathf.FloorToInt(position));

        Rect AtlasFrame(int frame)=>new Rect(frame%4*.25f,.75f-frame/4*.25f,.25f,.25f);
    }

    void AnimatePort()
    {
        bool loading=delivery.State==LunarDelivery.Stage.Loading;
        bool launch=delivery.State==LunarDelivery.Stage.Launch;
        bool onStand=delivery.State<LunarDelivery.Stage.Transit;
        float t=launch?delivery.Elapsed:0f;
        bool orbiting=launch && t>=3.6f;
        float cut=Mathf.Clamp01((t-3.45f)/1.15f);
        portSky.color=new Color(1,1,1,launch?cut:0f);
        float lift=Mathf.Lerp(Mathf.Min(t*t*12f,170f),-62f,cut);
        lift+=Mathf.Max(0,t-7.35f)*Mathf.Max(0,t-7.35f)*86f;
        float stackScale=Mathf.Lerp(1f,.60f,cut);
        Vector2 basePoint=new Vector2(704,273);
        bool separation=t>=4.9f;
        float fall=Mathf.Max(0,t-4.9f);
        booster.uvRect=separation?new Rect(0,.56f,1,.44f):new Rect(0,0,1,1);
        booster.rectTransform.sizeDelta=new Vector2(99,separation?165:375);
        booth(booster,basePoint+Vector2.up*(lift+(separation?210f*stackScale-Mathf.Max(0,t-6.5f)*74f:0f))+
            Vector2.right*Mathf.Max(0,t-6.5f)*29f,onStand && t<8.8f,stackScale);
        booth(firstStage,basePoint+Vector2.up*(lift-fall*fall*54f)+Vector2.left*fall*31f,separation && t<8f,stackScale);
        firstStage.rectTransform.localRotation=Quaternion.Euler(0,0,fall*17f);
        booth(lander,basePoint+new Vector2(0,367f*stackScale+lift),onStand,stackScale);
        booth(exhaust2D,basePoint+Vector2.up*(lift-103f),launch && !orbiting,.85f+.12f*Mathf.Sin(Time.time*27f));
        accessBridge.anchoredPosition=new Vector2(755+Mathf.Min(t,2f)*18f,601);
        accessBridge.gameObject.SetActive(onStand);
        for(int i=0;i<portTrucks.Count;i++)
        {
            float progress=Mathf.Repeat(Time.time*(loading?.19f:.045f)+i*.32f,1f);
            booth(portTrucks[i],Vector2.Lerp(new Vector2(206+i*38,121-i*29),new Vector2(690,277),progress),
                !launch,Mathf.Lerp(1.12f,.52f,progress));
        }
        float load=Mathf.Clamp01(delivery.Elapsed/delivery.LoadingTime);
        float cycle=Mathf.Repeat(delivery.Elapsed*.56f,1f);
        booth(freight2D,new Vector2(737,274+Mathf.SmoothStep(0f,160f,cycle)),loading && delivery.Freight>0 && load<.78f,1);
        booth(boarding2D,new Vector2(768,317+Mathf.SmoothStep(0f,281f,cycle)),loading && delivery.Passengers>0 && load>.45f,1);
        for(int i=0;i<vapor.Count;i++)
        {
            float age=Mathf.Clamp01(t*.33f-i*.045f);
            booth(vapor[i],basePoint+new Vector2((i-3.5f)*age*62f,-23+age*18),launch && t<5.3f,.6f+age*2.4f);
            vapor[i].color=new Color(.9f,.94f,1f,Mathf.Clamp01(t*2f)*(1-age)*.72f);
        }

        void booth(RawImage image,Vector2 position,bool visible,float scale)
        {
            image.gameObject.SetActive(visible);
            image.rectTransform.anchoredPosition=position;
            image.rectTransform.localScale=Vector3.one*scale;
        }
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
