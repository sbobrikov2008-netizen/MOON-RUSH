using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    static readonly BuildingKind[] ColonyCatalog =
    {
        BuildingKind.LandingPad, BuildingKind.CommandPost, BuildingKind.SolarStation,
        BuildingKind.Habitat, BuildingKind.WaterStation, BuildingKind.OxygenStation, BuildingKind.Greenhouse,
        BuildingKind.CargoHangar, BuildingKind.AirlockCapsule, BuildingKind.PressureCorridor, BuildingKind.DockingNode
    };

    static readonly (BuildingKind kind, string assetName)[] RequiredIndustry =
    {
        (BuildingKind.ScienceLab, "ScienceLab"),
        (BuildingKind.Refinery, "Refinery"),
        (BuildingKind.FuelWorks, "FuelWorks"),
        (BuildingKind.FuelStorage, "FuelStorage")
    };

    const float CatalogCardWidth=282f, CatalogCardHeight=345f, CatalogSpacing=13f;
    static readonly Vector2 TopLeft=new Vector2(0f,1f), Middle=new Vector2(.5f,.5f), Bottom=new Vector2(.5f,0f);
    static readonly Color HudSurface=new Color32(14,24,37,241);
    static readonly Color HudTile=new Color32(23,43,64,234);
    readonly RectTransform[] catalogPages=new RectTransform[2];
    readonly Button[] catalogTabs=new Button[2];
    readonly TextMeshProUGUI[] catalogTabTitles=new TextMeshProUGUI[2];
    ScrollRect catalogScroll;
    Dictionary<BuildingKind,BuildingDefinition> catalogBuildings;
    CanvasGroup catalogFade;
    Sprite cornerSprite;
    bool catalogOpen;
    RectTransform catalogInfo;
    RawImage catalogInfoPhoto;
    TextMeshProUGUI catalogInfoTitle,catalogInfoDetail;
    ScrollRect catalogInfoScroll;
    UnityEngine.Events.UnityAction catalogInfoBuild;
    string catalogInfoKey;

    void CreateCatalog(Transform canvas)
    {
        panel=Rect("Construction catalog",canvas,Bottom,Bottom,new Vector2(0f,96f),new Vector2(-56f,452f));
        panel.anchorMin=new Vector2(0f,0f);
        panel.anchorMax=new Vector2(1f,0f);
        Round(Fill(panel,HudSurface));
        catalogFade=panel.gameObject.AddComponent<CanvasGroup>();
        catalogFade.alpha=0f;
        catalogFade.blocksRaycasts=false;
        catalogFade.interactable=false;
        panel.gameObject.SetActive(false);

        Label(Rect("Catalog title",panel,TopLeft,TopLeft,new Vector2(22f,-14f),new Vector2(240f,34f)),
            "Строительство",24,Light,FontStyles.Bold);
        for(int i=0;i<catalogTabs.Length;i++)
        {
            int page=i;
            var tab=Rect("Catalog tab",panel,TopLeft,TopLeft,new Vector2(268f+i*216f,-12f),new Vector2(204f,39f));
            catalogTabs[i]=HudButton(tab,()=>SetCatalogTab(page));
            catalogTabTitles[i]=Centered(tab,i==0?"Инфраструктура":"Промышленность",18,Light);
            catalogTabTitles[i].textWrappingMode=TextWrappingModes.NoWrap;
            catalogTabTitles[i].enableAutoSizing=false;
            catalogTabTitles[i].margin=new Vector4(10f,0f,10f,0f);
        }
        var close=Rect("Close catalog",panel,Vector2.one,Vector2.one,new Vector2(-17f,-13f),new Vector2(40f,38f));
        HudButton(close,()=>SetCatalogOpen(false));
        Centered(close,"×",26,Light);

        var viewport=Stretch("Catalog viewport",panel,18f,36f,18f,66f);
        Fill(viewport,Color.clear);
        viewport.gameObject.AddComponent<RectMask2D>();
        catalogScroll=viewport.gameObject.AddComponent<ScrollRect>();
        catalogScroll.viewport=viewport;
        catalogScroll.horizontal=true;
        catalogScroll.vertical=false;
        catalogScroll.movementType=ScrollRect.MovementType.Clamped;
        catalogScroll.scrollSensitivity=48f;

        var track=Rect("Catalog horizontal scrollbar",panel,new Vector2(0f,0f),new Vector2(.5f,.5f),
            new Vector2(0f,18f),new Vector2(-42f,10f));
        track.anchorMax=new Vector2(1f,0f);
        track.anchoredPosition=new Vector2(0f,18f);
        Round(Fill(track,HudTile));
        var gripArea=Stretch("Catalog scrollbar inset",track,2f,1f,2f,1f);
        var grip=Stretch("Catalog scrollbar handle",gripArea,0f,0f,0f,0f);
        var handle=Fill(grip,Accent);
        Round(handle);
        var scrollbar=track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction=Scrollbar.Direction.LeftToRight;
        scrollbar.handleRect=grip;
        scrollbar.targetGraphic=handle;
        catalogScroll.horizontalScrollbar=scrollbar;
        catalogScroll.horizontalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;

        for(int i=0;i<catalogPages.Length;i++)
            catalogPages[i]=Rect("Catalog card row",viewport,TopLeft,TopLeft,Vector2.zero,
                new Vector2(0f,CatalogCardHeight));

        catalogBuildings=CatalogDefinitions(buildings);
        foreach(BuildingKind kind in ColonyCatalog) Add(kind,0);
        var flag=ScriptableObject.CreateInstance<BuildingDefinition>();
        flag.kind=BuildingKind.UnitedStatesFlag;
        flag.title="Флаг США";
        flag.description=flag.inspectionDescription="Национальный флаг, символизирующий присутствие страны на Луне";
        flag.characteristics="";
        flag.footprintRadius=1.4f;
        flag.maximumSlope=9f;
        flag.maximumRelief=.35f;
        flag.thumbnail=Resources.Load<Texture2D>("Sideport/UsFlag");
        flag.prefab=new LunarVehicleModels(OperationsMaterial).GroundFlagTemplate(transform);
        catalogBuildings.Add(flag.kind,flag);
        Add(flag.kind,0);
        var airport=ScriptableObject.CreateInstance<BuildingDefinition>();
        airport.kind=BuildingKind.LunarAirport;
        airport.title="Лунный аэропорт";
        airport.description=airport.inspectionDescription="Автономный аэропорт с посадочной полосой, терминалом и стоянкой на один шаттл.";
        airport.footprintRadius=ShuttleConfiguration.AirportRadius;
        airport.maximumCount=0;
        airport.maximumSlope=2f;
        airport.maximumRelief=.8f;
        airport.prefab=ShuttleModels.Airport(transform,OperationsMaterial);
        catalogBuildings.Add(airport.kind,airport);
        Add(airport.kind,0);
        Add(BuildingKind.ScienceLab,1);
        Add(BuildingKind.MaterialsStation,1);
        Add(BuildingKind.Refinery,1);
        Add(BuildingKind.FuelWorks,1);
        Add(BuildingKind.FuelStorage,1);
        AddTool(true);
        AddTool(false);
        foreach(var row in catalogPages)
            row.sizeDelta=new Vector2(row.childCount*CatalogCardWidth+Mathf.Max(0,row.childCount-1)*CatalogSpacing,
                CatalogCardHeight);
        CreateCatalogInfo(canvas);
        RefreshButtons();
        SetCatalogTab(0);

        void Add(BuildingKind kind,int page)
        {
            if(!catalogBuildings.TryGetValue(kind,out var definition))
            {
                Debug.LogError($"MOON RUSH: опись строительства не содержит исправного определения {kind}.",this);
                return;
            }
            string caption=definition.title;
            string description=CatalogText(definition.description);
            if(kind==BuildingKind.FuelStorage) description+="\n<color=#65DFCE>До 100% экономии на покупке топлива</color>";
            var button=CreateCatalogCard(catalogPages[page],caption,description,definition.thumbnail,
                ()=>Select(definition),out var status,out var photo);
            selectionButtons.Add(definition,(button,status));
            AddBuildingMetrics((RectTransform)button.transform,definition);
            AddCatalogInfoButton((RectTransform)button.transform,caption,photo,
                ()=>BuildingSpecs(definition),()=>Select(definition));
            if(definition.thumbnail==null)
                StartCoroutine(RenderThumbnail(definition,shot=>
                {
                    catalogRenders[definition]=shot;
                    ShowThumbnail(photo,shot);
                    if(catalogInfoKey==caption)
                    {
                        ShowThumbnail(catalogInfoPhoto,shot);
                        catalogInfoPhoto.enabled=shot!=null;
                    }
                }));
        }

        void AddTool(bool conveyor)
        {
            string title=LinkTitle(conveyor);
            Texture fallback=Resources.Load<Texture2D>(conveyor?"ConveyorCatalog":"PipelineCatalog");
            var card=CreateCatalogCard(catalogPages[1],title,LinkPurpose(conveyor),fallback,()=>BeginPipe(conveyor),out _,out var photo);
            AddCatalogInfoButton((RectTransform)card.transform,title,photo,
                ()=>LinkPurpose(conveyor),()=>BeginPipe(conveyor));
            StartCoroutine(RenderStudio(title,parent=>BuildLinkStudio(parent,conveyor),shot=>
            {
                linkThumbnails[conveyor?1:0]=shot;
                ShowThumbnail(photo,shot);
                if(catalogInfoKey==title)
                {
                    ShowThumbnail(catalogInfoPhoto,shot);
                    catalogInfoPhoto.enabled=shot!=null;
                }
                if(inspectedPipe!=null && ColonyIndustry.IsSolid(inspectedPipe.Cargo)==conveyor)
                    ShowThumbnail(inspectionImage,shot);
            }));
        }
    }

    Button CreateCatalogCard(Transform parent,string title,string description,Texture image,
        UnityEngine.Events.UnityAction select,out TextMeshProUGUI status,out RawImage photo)
    {
        var card=Rect(title,parent,TopLeft,TopLeft,new Vector2(parent.childCount*(CatalogCardWidth+CatalogSpacing),0f),
            new Vector2(CatalogCardWidth,CatalogCardHeight));
        var button=HudButton(card,select);
        var frame=Rect("Building illustration",card,TopLeft,TopLeft,new Vector2(10f,-10f),new Vector2(262f,131f));
        photo=Thumbnail(frame,image);
        var heading=Label(Rect("Building title",card,TopLeft,TopLeft,new Vector2(12f,-148f),new Vector2(258f,46f)),
            title,19,Light,FontStyles.Bold);
        FitHudText(heading,15f,19f);
        var details=Label(Rect("Building purpose",card,TopLeft,TopLeft,new Vector2(12f,-195f),new Vector2(258f,53f)),
            description,14,Muted);
        WrapText(details);
        status=Label(Rect("Availability",card,TopLeft,TopLeft,new Vector2(12f,-321f),new Vector2(255f,19f)),
            "Доступно",12,Accent,FontStyles.Bold);
        return button;
    }

    void CreateCatalogInfo(Transform canvas)
    {
        catalogInfo=Rect("Характеристики сооружения",canvas,Middle,Middle,Vector2.zero,new Vector2(650,690));
        Round(Fill(catalogInfo,StatsBackground));
        catalogInfoTitle=StatLabel(catalogInfo,"",22,13,545,43,23,Light,FontStyles.Bold);
        FitHudText(catalogInfoTitle,14,23);
        var close=Rect("Закрыть сведения",catalogInfo,Vector2.one,Vector2.one,new Vector2(-12,-12),new Vector2(38,35));
        HudButton(close,CloseCatalogInfo);
        Centered(close,"×",18,Light);
        var content=TravelScroll(catalogInfo,22,63,22,62,out catalogInfoScroll);
        catalogInfoPhoto=Thumbnail(Rect("Настоящая модель",content,TopLeft,TopLeft,Vector2.zero,new Vector2(588,218)),null);
        catalogInfoDetail=StatLabel(content,"",0,234,588,280,17,Light);
        catalogInfoDetail.alignment=TextAlignmentOptions.TopLeft;
        WrapText(catalogInfoDetail);
        var build=Rect("Построить",catalogInfo,Bottom,Bottom,new Vector2(0,10),new Vector2(606,42));
        var buildButton=HudButton(build,()=>
        {
            var action=catalogInfoBuild;
            CloseCatalogInfo();
            action?.Invoke();
        });
        Centered(build,"Построить",17,Light);
        StyleAction(buildButton,UiMint);
        catalogInfo.gameObject.SetActive(false);
    }

    void CloseCatalogInfo()
    {
        if(catalogInfo!=null) catalogInfo.gameObject.SetActive(false);
        catalogInfoKey=null;
        catalogInfoBuild=null;
    }

    void AddCatalogInfoButton(RectTransform card,string name,RawImage photo,
        System.Func<string> details,UnityEngine.Events.UnityAction build)
    {
        var info=Rect("Информация",card,Vector2.one,Vector2.one,new Vector2(-15,-15),new Vector2(37,34));
        HudButton(info,()=>
        {
            catalogInfoKey=name;
            catalogInfoBuild=build;
            catalogInfoTitle.text=name;
            catalogInfoDetail.text=details();
            var size=catalogInfoDetail.rectTransform;
            float height=MeasureLabel(catalogInfoDetail,catalogInfoDetail.text,588).y+12;
            size.sizeDelta=new Vector2(588,height);
            catalogInfoScroll.content.sizeDelta=new Vector2(0,234+height);
            ShowThumbnail(catalogInfoPhoto,photo.texture);
            catalogInfoPhoto.enabled=photo.texture!=null;
            catalogInfo.gameObject.SetActive(true);
            catalogInfo.SetAsLastSibling();
            catalogInfoScroll.verticalNormalizedPosition=1f;
        });
        Centered(info,"i",17,StatsMint);
    }

    void AddBuildingMetrics(RectTransform card,BuildingDefinition definition)
    {
        var needs=new List<(string icon,string value)>();
        var yields=new List<(string icon,string value)>();
        var kind=definition.kind;
        if(definition.powerDemandKw>0f) needs.Add(("Power",$"{definition.powerDemandKw:0.#} кВт"));
        int workers=CrewRequirement(kind);
        if(workers>0) needs.Add(("HudWorker",$"{workers} чел."));
        if(definition.solarCapacityKw>0f) yields.Add(("HudSolar",$"{definition.solarCapacityKw:0.#} кВт"));
        switch(kind)
        {
            case BuildingKind.Greenhouse:
                LifeSupport("HudFood","кг",colonyBalance.greenhouseCapacity,colonyBalance.foodPerPerson);
                break;
            case BuildingKind.WaterStation:
                LifeSupport("HudWater","л",colonyBalance.waterCapacity,colonyBalance.waterPerPerson);
                break;
            case BuildingKind.OxygenStation:
                LifeSupport("HudOxygen","кг",colonyBalance.oxygenCapacity,colonyBalance.oxygenPerPerson);
                break;
            case BuildingKind.MaterialsStation:
                yields.Add(("HudOre",$"{definition.productionPerMinute:0.#} ед./мин"));
                break;
            case BuildingKind.Refinery:
                yields.Add(("HudRefined",$"{colonyBalance.refineryPerMinute:0.#} ед./мин"));
                break;
            case BuildingKind.FuelWorks:
                yields.Add(("HudFuel",$"{colonyBalance.fuelPerMinute:0.#} ед./мин"));
                break;
            case BuildingKind.ScienceLab:
                yields.Add(("HudResearch",$"{colonyBalance.lunariteDiscoverySeconds:0.#} с / анализ"));
                break;
            case BuildingKind.FuelStorage:
                needs.Add(("HudFuel",$"{ColonyIndustry.FuelCapacity:0.#} кг"));
                break;
            case BuildingKind.CargoHangar:
                needs.Add(("Rover",$"{LunarColonyOperations.HangarCapacity} мест"));
                break;
            default:
                if(definition.capacity>0) needs.Add(("HudPeople",$"{definition.capacity} мест"));
                break;
        }

        bool paired=needs.Count>0 && yields.Count>0;
        if(paired)
        {
            var rule=Rect("Разделитель характеристик",card,TopLeft,TopLeft,new Vector2(119,-253),new Vector2(1,63));
            Fill(rule,StatsMint).raycastTarget=false;
            Column("Потребление",needs,12,100);
            Column("Производство",yields,130,140);
        }
        else
        {
            var metrics=needs.Count>0?needs:yields;
            if(metrics.Count>2)
            {
                Column("Потребление",metrics.GetRange(0,2),12,113);
                Column("",metrics.GetRange(2,metrics.Count-2),130,140);
            }
            else if(metrics.Count>0)
                Column(needs.Count>0?"Характеристики":"Производство",metrics,12,258);
        }

        void LifeSupport(string icon,string unit,float people,float daily)
        {
            yields.Add((icon,$"{people*daily:0.#} {unit}/сут."));
            yields.Add(("HudPeople",$"{people:0} чел."));
        }
        void Column(string title,List<(string icon,string value)> items,float x,float width)
        {
            StatLabel(card,title,x,251,width,18f,13,StatsMint,FontStyles.Bold);
            for(int i=0;i<items.Count;i++)
            {
                float y=272f+i*22f;
                StatIcon(card,items[i].icon,x,y,18);
                var value=StatLabel(card,items[i].value,x+23f,y-2f,width-23f,21f,16,Light);
                FitHudText(value,13,16);
                value.textWrappingMode=TextWrappingModes.NoWrap;
            }
        }
    }

    string BuildingSpecs(BuildingDefinition definition)
    {
        var kind=definition.kind;
        int workers=CrewRequirement(kind);
        string energy=definition.solarCapacityKw>0?
            $"{definition.solarCapacityKw:0.#} кВт":$"{definition.powerDemandKw:0.#} кВт";
        string production=kind switch
        {
            BuildingKind.Greenhouse=>$"{colonyBalance.greenhouseCapacity*colonyBalance.foodPerPerson:0.#} кг еды/сут. · до {colonyBalance.greenhouseCapacity:0} чел.",
            BuildingKind.WaterStation=>$"{colonyBalance.waterCapacity*colonyBalance.waterPerPerson:0.#} л воды/сут. · до {colonyBalance.waterCapacity:0} чел.",
            BuildingKind.OxygenStation=>$"{colonyBalance.oxygenCapacity*colonyBalance.oxygenPerPerson:0.#} кг O₂/сут. · до {colonyBalance.oxygenCapacity:0} чел.",
            BuildingKind.MaterialsStation=>$"До {definition.productionPerMinute:0.#} ед. лунита/мин на месторождении",
            BuildingKind.Refinery=>$"До {colonyBalance.refineryPerMinute:0.#} ед. концентрата/мин · требуется лунит",
            BuildingKind.FuelWorks=>$"До {colonyBalance.fuelPerMinute:0.#} ед. топлива/мин · требуются вода и концентрат",
            BuildingKind.ScienceLab=>$"Базовый анализ образца: {colonyBalance.lunariteDiscoverySeconds:0.#} с",
            BuildingKind.FuelStorage=>$"До {ColonyIndustry.FuelCapacity:0.#} кг топлива",
            _=>null
        };
        string conditions=kind switch
        {
            BuildingKind.LandingPad=>"Принимает транспортную ракету при наличии готового свободного места.",
            BuildingKind.SolarStation=>"Выработка зависит от прямого солнечного света и затенения. Для передачи мощности требуется кабельная сеть.",
            BuildingKind.CargoHangar=>$"Подключается кабелем. Обслуживает до {LunarColonyOperations.HangarCapacity} луноходов.",
            BuildingKind.Refinery=>"Перерабатывает единицу сырого лунита в единицу концентрата. Требуется подача сырья.",
            BuildingKind.FuelWorks=>"На единицу топлива расходует по единице концентрата и воды. Требуется подключение подачи обоих ресурсов.",
            BuildingKind.FuelStorage=>"Получает готовое топливо по промышленному трубопроводу.\n<color=#65DFCE>До 100% экономии на покупке топлива</color>",
            BuildingKind.AirlockCapsule=>"Соединяет поверхность Луны с герметичной сетью базы.",
            BuildingKind.PressureCorridor or BuildingKind.DockingNode=>"Соединяет совместимые герметичные шлюзы.",
            _=>ColonyPowerNetwork.NeedsCommand(kind)?"Требуется действующий командный пункт.":""
        };
        return CatalogText(definition.inspectionDescription??definition.description)+"\n\n"+
            (definition.solarCapacityKw>0?"Выработка электроэнергии: до ":"Потребление электроэнергии: ")+energy+
            $"\nРаботники: {workers}"+(definition.capacity>0?$"\nВместимость: {definition.capacity}"+(kind==BuildingKind.FuelStorage?" кг":""):"")+
            $"\nСтоимость: {(kind==BuildingKind.PressureCorridor?Cash(LunarEconomy.ConstructionRate(LunarEconomy.CorridorPerMeter))+"/м":Cash(LunarEconomy.ConstructionPrice(kind)))}"+
            (production!=null?$"\nПроизводство: {production}":"")+"\n"+conditions+"\n"+CatalogText(definition.characteristics);
    }

    void SetCatalogTab(int page)
    {
        for(int i=0;i<catalogPages.Length;i++)
        {
            bool current=i==page;
            catalogPages[i].gameObject.SetActive(current);
            catalogTabs[i].targetGraphic.color=current?Accent:HudTile;
            catalogTabTitles[i].color=current?Panel:Light;
        }
        catalogScroll.content=catalogPages[page];
        catalogScroll.StopMovement();
        catalogPages[page].anchoredPosition=Vector2.zero;
        catalogScroll.horizontalNormalizedPosition=0f;
    }

    static Dictionary<BuildingKind,BuildingDefinition> CatalogDefinitions(BuildingDefinition[] sceneDefinitions)
    {
        var definitions=new Dictionary<BuildingKind,BuildingDefinition>();
        if(sceneDefinitions!=null)
            foreach(var definition in sceneDefinitions)
                if(definition!=null && definition.prefab!=null && definition.kind is not (BuildingKind.ResearchModule or BuildingKind.UnitedStatesFlag) && !definitions.ContainsKey(definition.kind))
                    definitions.Add(definition.kind,definition);

        foreach(var entry in RequiredIndustry)
        {
            if(definitions.ContainsKey(entry.kind)) continue;
            var original=Resources.Load<BuildingDefinition>(entry.assetName);
            if(original!=null && original.kind==entry.kind && original.prefab!=null)
            {
                definitions.Add(entry.kind,original);
                continue;
            }
            var prefab=Resources.Load<GameObject>("IndustryModels/"+entry.assetName);
            if(prefab==null) continue;
            // The prefab is imported independently from the ScriptableObject's object reference.
            var recovered=original!=null && original.kind==entry.kind ?
                UnityEngine.Object.Instantiate(original):RecoverIndustrialDefinition(entry.kind);
            recovered.prefab=prefab;
            if(recovered.thumbnail==null) recovered.thumbnail=Resources.Load<Texture2D>("IndustryImages/"+entry.assetName);
            definitions.Add(entry.kind,recovered);
        }
        return definitions;
    }

    static BuildingDefinition RecoverIndustrialDefinition(BuildingKind kind)
    {
        var item=ScriptableObject.CreateInstance<BuildingDefinition>();
        item.kind=kind;
        item.maximumCount=kind==BuildingKind.ScienceLab?1:0;
        item.maximumSlope=11f;
        item.maximumRelief=2.4f;
        (item.title,item.description,item.footprintRadius,item.powerDemandKw,item.powerPriority)=kind switch
        {
            BuildingKind.ScienceLab=>("Научная лаборатория","Исследует образцы и открывает месторождения.",16.3f,7f,6),
            BuildingKind.Refinery=>("Перерабатывающий цех","Сортирует реголит и выпускает концентрат.",13.25f,10f,7),
            BuildingKind.FuelWorks=>("Цех очистки и производства ракетного топлива","Производит топливо из концентрата и воды.",21.3f,13f,8),
            _=>("Хранилище ракетного топлива","Принимает готовое топливо в две горизонтальные цистерны.",24f,1.8f,8)
        };
        item.inspectionDescription=item.description;
        return item;
    }

    static string CatalogText(string value)
    {
        string clean=value?.Trim().TrimStart('\uFEFF','\u200B','\uFFFD').TrimStart() ?? string.Empty;
        if(clean=="|") return string.Empty;
        // Older imports can expose a YAML block marker as literal text.
        if(clean.StartsWith("|-") || clean.StartsWith("|+") || clean.StartsWith("|\n") || clean.StartsWith("|\r"))
            clean=clean.Substring(clean[1]=='-' || clean[1]=='+'?2:1).TrimStart();
        return clean;
    }

    void SetCatalogOpen(bool open)
    {
        if(panel==null || catalogOpen==open) return;
        catalogOpen=open;
        if(!open) CloseCatalogInfo();
        if(open)
        {
            Cancel();
            SetCatalogTab(0);
            panel.gameObject.SetActive(true);
        }
        catalogFade.blocksRaycasts=open;
        catalogFade.interactable=open;
    }

    Button HudButton(RectTransform rect,UnityEngine.Events.UnityAction action)
    {
        var button=MakeButton(rect,HudTile,action);
        Round((Image)button.targetGraphic);
        AddHudBorder(rect);
        return button;
    }

    static void AddHudBorder(RectTransform rect)
    {
        var border=rect.gameObject.AddComponent<Outline>();
        border.effectColor=new Color32(117,192,185,96);
        border.effectDistance=new Vector2(1f,1f);
    }

    TextMeshProUGUI Centered(RectTransform parent,string text,int size,Color tint)
    {
        var label=Label(Stretch("Button label",parent,5f,1f,5f,1f),text,size,tint,FontStyles.Bold);
        label.alignment=TextAlignmentOptions.Center;
        FitHudText(label,size-3,size);
        return label;
    }

    static void FitHudText(TextMeshProUGUI label,float min,float max)
    {
        WrapText(label);
        label.enableAutoSizing=true;
        label.fontSizeMin=min;
        label.fontSizeMax=max;
    }

    static RectTransform Stretch(string name,Transform parent,float left,float bottom,float right,float top)
    {
        var rect=Rect(name,parent,Vector2.zero,Middle,Vector2.zero,Vector2.zero);
        rect.anchorMax=Vector2.one;
        rect.offsetMin=new Vector2(left,bottom);
        rect.offsetMax=new Vector2(-right,-top);
        return rect;
    }

    void Round(Image image)
    {
        if(cornerSprite==null)
        {
            const int size=32;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="HUD rounded corners"};
            texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                var corner=new Vector2(Mathf.Max(0f,Mathf.Abs(x-15.5f)-6f),Mathf.Max(0f,Mathf.Abs(y-15.5f)-6f));
                pixels[y*size+x]=new Color32(255,255,255,(byte)(255f*Mathf.Clamp01(9.5f-corner.magnitude)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            cornerSprite=Sprite.Create(texture,new Rect(0f,0f,size,size),Middle,100f,0,SpriteMeshType.FullRect,
                new Vector4(11f,11f,11f,11f));
        }
        image.sprite=cornerSprite;
        image.type=Image.Type.Sliced;
    }
}
