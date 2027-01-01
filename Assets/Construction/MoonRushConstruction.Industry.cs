using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class MoonRushConstruction
{
    readonly ColonyIndustry industry = new ColonyIndustry();
    readonly Dictionary<(BuildingInstance a, BuildingInstance b), SolarPowerCable> solarPeers =
        new Dictionary<(BuildingInstance, BuildingInstance), SolarPowerCable>();
    readonly HashSet<BuildingInstance> disabledSolar = new HashSet<BuildingInstance>();
    readonly RaycastHit[] sunlightHits = new RaycastHit[32];
    readonly List<Vector3> deposits = new List<Vector3>();
    readonly List<LineRenderer> coverageRings = new List<LineRenderer>();
    Coroutine wiringJob;
    BuildingInstance pipeStart;
    bool pipeMode;
    GameObject depositMap;
    Material depositMaterial;
    readonly Dictionary<ColonyIndustry.Resource, Material> pipeMaterials =
        new Dictionary<ColonyIndustry.Resource, Material>();
    bool conveyorMode, waterMode;
    BuildingInstance quotedPipeTarget;
    Vector3[] quotedPipePath;
    Material conveyorGlass;

    void UpdateIndustry(float elapsed)
    {
        int before = industry.Surveys;
        int previousStage=industry.LunariteStage;
        industry.RequireLunariteResearch=true;
        industry.DiscoverySeconds=colonyBalance.lunariteDiscoverySeconds;
        industry.RawAnalysisSeconds=colonyBalance.rawAnalysisSeconds;
        industry.ConcentrateAnalysisSeconds=colonyBalance.concentrateAnalysisSeconds;

        industry.RefineryRate=colonyBalance.refineryPerMinute;
        industry.FuelRate=colonyBalance.fuelPerMinute;
        double beforeDay=colonyDay;
        TickColony(elapsed);
        industry.Tick(elapsed,placed,CommandPost()?.EffectiveWork>0f);
        TickGrants(colonyDay-beforeDay);
        RefreshReturnQuote();
        bool discovered=industry.Surveys>before && industry.LastDeposit is Vector3 sampledSite && RevealDeposit(sampledSite);
        string advancement=industry.LunariteStage!=previousStage?industry.LunariteStage switch
        {
            1=>"В образцах обнаружен лунит.",
            2=>"Состав лунита определён.",
            _=>"Свойства концентрата изучены."
        }:null;
        if(discovered || advancement!=null)
        {
            string result=discovered?$"Открыто месторождение лунита № {deposits.Count}.":"";
            if(advancement!=null) result=(result+" "+advancement).Trim();
            ArchiveNotice(NoticeKind.Positive,"Научный отдел\n"+result);
        }
        if(advancement!=null)
        {
            string instruction=industry.LunariteStage switch
            {
                1=>"Постройте добывающую станцию, чтобы начать добычу лунита. Месторождения дают более высокую выработку.",
                2=>"Постройте станцию очистки, чтобы перерабатывать добытый лунит в концентрат.",
                _=>"Постройте производственный цех, чтобы получать готовый лунит из концентрата."
            };
            ArchiveNotice(NoticeKind.Information,"Научный отдел\n"+instruction,category:JournalCategory.Guidance);
            RefreshButtons();
        }
        if(industry.LunariteStage==0 && industry.Samples>0 && industry.ResearchRemaining<=0f && HasResearchLab())
            Advise("lunarite-research","Откройте карточку исследовательского центра и нажмите «Исследовать». Центр изучит образцы и сможет открыть месторождение лунита.");
        UpdateColonyGuidance();
        RecommendGovernmentMilestones();
        RefreshBuildingActions();
        RefreshInspectionPower();
    }

    void Research()
    {
        BuildingInstance site=inspectedBuilding;
        if(site==null) return;
        if(CommandPost()==null)
        {
            ShowMissingCommandAction();
            Notify(NoticeKind.Warning,"Командный пункт не построен");
            return;
        }
        if(CommandPost().EffectiveWork<=0f)
        {
            Notify(NoticeKind.Warning,"Командный пункт не работает");
            actionFeedback="<color=#FF7070>Командный пункт не работает</color>";
            actionFeedbackUntil=Time.unscaledTime+4f;
            RefreshBuildingActions();
            return;
        }
        bool lab=site.Kind is BuildingKind.ScienceLab or BuildingKind.ResearchModule;
        if(!lab && HasResearchLab())
        {
            Notify(NoticeKind.Warning,"Исследование доступно в исследовательском центре");
            return;
        }
        if(lab && site.EffectiveWork<=0f)
        {
            Notify(NoticeKind.Warning,StructureBlock(site)??"Исследовательский центр не готов");
            return;
        }
        if(industry.ResearchRemaining>0f || industry.Samples==0)
        {
            Notify(NoticeKind.Warning,industry.ResearchRemaining>0f?"Исследование уже идёт":"Нет образцов для исследования");
            return;
        }
        if(industry.BeginResearch(lab && site.EffectiveWork>0f,lab,site.Kind==BuildingKind.LandingPad))
            RefreshBuildingActions();
        else Notify(NoticeKind.Warning,"Исследование уже идёт или пока недоступно");
    }

    void ToggleDeposits()
    {
        if (deposits.Count==0 || depositMap==null) return;
        depositMap.SetActive(!depositMap.activeSelf);
        RefreshBuildingActions();
    }

    bool RevealDeposit(Vector3 point)
    {
        if (depositMap == null)
        {
            depositMap = new GameObject("Surveyed mineral deposits");
            depositMap.transform.SetParent(transform,false);
            depositMap.SetActive(false);
        }
        if (depositMaterial == null)
        {
            depositMaterial = new Material(previewMaterial);
            depositMaterial.SetColor("_Tint",new Color(.26f,.91f,.78f,.93f));
        }
        point.y=0f;
        if(deposits.Exists(p=>(p-point).sqrMagnitude<144f)) return false;
        deposits.Add(point);
        foreach (BuildingInstance item in placed)
            if (item != null) ShowDepositsForMining(item);
        var ring=CreateOutline($"Месторождение {deposits.Count}",depositMap.transform,depositMaterial);
        PlaceRing(ring,point,18f,72,.52f);
        return true;
    }

    float MiningEfficiency(Vector3 position) => ColonyIndustry.MiningEfficiency(position,deposits);

    void ShowDepositsForMining(BuildingInstance item)
    {
        if(item.Kind==BuildingKind.MaterialsStation)
            item.ProductionMultiplier=MiningEfficiency(item.transform.position);
    }

    void BeginPipe(bool conveyor,bool water=false,BuildingInstance source=null)
    {
        if(!RequireConstructionCrew()) return;
        Cancel();
        CloseInspection();
        SetCatalogOpen(false);
        selectionFrame=Time.frameCount;
        pipeMode=true;
        conveyorMode=conveyor;
        waterMode=water;
        pipeStart=source;
        quotedPipeTarget=null;
        quotedPipePath=null;
        feedback.transform.parent.gameObject.SetActive(true);
        feedback.text=conveyor?"Конвейер · Выберите добывающую станцию или перерабатывающий цех":
            water?"Водопровод · Выберите цех производства топлива":"Трубопровод · Выберите цех производства топлива";
    }

    void UpdatePipes()
    {
        if(selectionFrame==Time.frameCount) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
        {
            Cancel();
            return;
        }
        Vector3 pointer=Input.mousePosition;
        if (!Input.GetMouseButtonDown(0) || !mapCamera.pixelRect.Contains(pointer) || IsOverInterface(pointer)) return;
        var sourceRay=mapCamera.ScreenPointToRay(pointer);
        BuildingInstance hit=Physics.Raycast(sourceRay,out RaycastHit result,mapCamera.farClipPlane,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ?
            result.collider.GetComponentInParent<BuildingInstance>() : null;
        if (pipeStart == null)
        {
            if (hit == null || (conveyorMode ? hit.Kind!=BuildingKind.MaterialsStation && hit.Kind!=BuildingKind.Refinery :
                (waterMode?hit.Kind!=BuildingKind.WaterStation:hit.Kind is not (BuildingKind.FuelWorks or BuildingKind.FuelStorage))))
            {
                feedback.text=conveyorMode?"Выберите добывающую станцию или перерабатывающий цех":"Выберите источник трубы";
                return;
            }
            pipeStart=hit;
            feedback.text=$"Выберите получателя для «{hit.Definition.title}»";
            return;
        }
        if (hit == null || !ColonyIndustry.TryCargo(pipeStart.Kind,hit.Kind,out var cargo) ||
            conveyorMode != ColonyIndustry.IsSolid(cargo) || waterMode!=(cargo==ColonyIndustry.Resource.Water))
        {
            feedback.text=conveyorMode?"Цепочка конвейера: добыча → переработка → топливный цех":
                waterMode?"Выберите топливный цех":"Выберите хранилище ракетного топлива";
            return;
        }
        if (!industry.Free(pipeStart,hit,cargo))
        {
            feedback.text="Промышленный разъём уже занят";
            return;
        }
        Vector3[] route=hit==quotedPipeTarget?quotedPipePath:IndustrialPipeRoute.Plan(terrain,pipeStart,hit,cargo,placed);
        if (route == null)
        {
            feedback.text="Маршрут не проходит между сооружениями";
            return;
        }
        long price=RouteCost(route,LunarEconomy.ConstructionRate(conveyorMode?LunarEconomy.ConveyorPerMeter:LunarEconomy.PipePerMeter));
        if(hit!=quotedPipeTarget)
        {
            quotedPipeTarget=hit;
            quotedPipePath=route;
            feedback.text=$"{Cash(price)} · повторите нажатие по получателю для строительства";
            return;
        }
        if(!CanPay(price)) return;
        string title=conveyorMode ? "Герметичный конвейер" : "Промышленная труба";
        var root=new GameObject($"{title} · {pipeStart.Definition.title} → {hit.Definition.title}");
        root.transform.SetParent(transform,false);
        ConfigureLinkVisual(root,cargo);
        industry.Add(pipeStart,hit,cargo,root,route);
        industry.Pipes[industry.Pipes.Count-1].PaidCost=price;
        RecordMoney(title,LunarEconomy.Category.Construction,-price);
        quotedPipeTarget=null;
        quotedPipePath=null;
        RefreshCableCrossings();
        Cancel();
    }

    IndustrialPipeVisual ConfigureLinkVisual(GameObject root,ColonyIndustry.Resource cargo)
    {
        bool conveyor=ColonyIndustry.IsSolid(cargo);
        Material material=conveyor?OperationsMaterial("Belt rubber",new Color(.18f,.19f,.20f)):PipeMaterial(cargo);
        if(conveyor && conveyorGlass==null)
        {
            conveyorGlass=new Material(Shader.Find("MOON RUSH/Pressure Glass")) { name="Conveyor glazing" };
            conveyorGlass.SetColor("_BaseColor",new Color(.37f,.53f,.58f,.095f));
        }
        Material warningLight=null;
        if(conveyor)
        {
            warningLight=OperationsMaterial("Belt service lighting",new Color(.84f,.63f,.36f));
            warningLight.EnableKeyword("_EMISSION");
            warningLight.SetColor("_EmissionColor",new Color(.54f,.37f,.15f));
        }
        var visual=root.AddComponent<IndustrialPipeVisual>();
        visual.Initialize(material,OperationsMaterial("Pipe collar",new Color(.19f,.23f,.27f)),
            OperationsMaterial("Pipe safety stripe",new Color(.96f,.36f,.08f)),conveyor?conveyorGlass:null,
            conveyor?(cargo==ColonyIndustry.Resource.Refined?
                OperationsMaterial("Concentrate granules",new Color(.66f,.73f,.80f)):
                OperationsMaterial("Conveyor basalt",new Color(.29f,.29f,.30f))):null,warningLight,
            cargo==ColonyIndustry.Resource.Refined,cargo==ColonyIndustry.Resource.Fuel);
        return visual;
    }

    void AddIndustrySockets(BuildingInstance item)
    {
        BuildingKind kind = item.Kind;
        if (ColonyIndustry.HasOutput(kind))
        {
            var type = kind == BuildingKind.WaterStation ? ColonyIndustry.Resource.Water : kind == BuildingKind.Refinery ?
                ColonyIndustry.Resource.Refined : kind is BuildingKind.FuelWorks or BuildingKind.FuelStorage?ColonyIndustry.Resource.Fuel:ColonyIndustry.Resource.Ore;
            Socket(true,type,1f);
        }
        if (kind == BuildingKind.Refinery) Socket(false,ColonyIndustry.Resource.Ore,-1f);
        if(kind==BuildingKind.FuelStorage)
        {
            Socket(false,ColonyIndustry.Resource.Fuel,-1f);
        }
        if(kind==BuildingKind.LandingPad) Socket(false,ColonyIndustry.Resource.Fuel,-1f);
        if (kind == BuildingKind.FuelWorks)
        {
            Socket(false,ColonyIndustry.Resource.Refined,-1f);
            Socket(false,ColonyIndustry.Resource.Water,1f);
        }

        void Socket(bool output,ColonyIndustry.Resource type,float side)
        {
            Vector3 at=item.transform.TransformPoint(ColonyIndustry.Socket(kind,output,type));
            if(ColonyIndustry.IsSolid(type))
            {
                var frame=GameObject.CreatePrimitive(PrimitiveType.Cube);
                frame.name="Стыковочный кожух конвейера";
                frame.transform.SetParent(item.transform,false);
                frame.transform.SetPositionAndRotation(at-item.transform.right*side*.14f+Vector3.up*.36f,
                    Quaternion.LookRotation(item.transform.right*side));
                frame.transform.localScale=new Vector3(1.84f,.98f,.39f);
                frame.GetComponent<Renderer>().sharedMaterial=OperationsMaterial("Pipe collar",new Color(.19f,.23f,.27f));
                var collider=frame.GetComponent<Collider>();
                collider.enabled=false;
                Destroy(collider);
            }
            else Coupling(item.transform,at,at+item.transform.right*side,PipeMaterial(type));
        }
    }

    Material PipeMaterial(ColonyIndustry.Resource cargo)
    {
        if (pipeMaterials.TryGetValue(cargo,out Material result)) return result;
        result=OperationsMaterial(cargo.ToString(),cargo==ColonyIndustry.Resource.Water?new Color(.20f,.63f,.91f,1f):
            cargo==ColonyIndustry.Resource.Refined?new Color(.73f,.72f,.66f,1f):new Color(.53f,.57f,.63f,1f));
        pipeMaterials.Add(cargo,result);
        return result;
    }

    static void Coupling(Transform root,Vector3 endpoint,Vector3 along,Material material)
    {
        var fitting=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        fitting.name="Промышленная муфта";
        fitting.transform.SetParent(root,false);
        fitting.transform.SetPositionAndRotation(endpoint,Quaternion.FromToRotation(Vector3.up,along-endpoint));
        fitting.transform.localScale=new Vector3(.84f,.19f,.84f);
        fitting.GetComponent<Renderer>().sharedMaterial=material;
        fitting.GetComponent<Collider>().enabled=false;
        Destroy(fitting.GetComponent<Collider>());
    }

    void QueueSolarWiring()
    {
        if (wiringJob != null) StopCoroutine(wiringJob);
        wiringJob = StartCoroutine(WireSolar());
    }

    IEnumerator WireSolar()
    {
        yield return null;
        var obsolete = new List<(BuildingInstance,BuildingInstance)>();
        foreach (var entry in solarPeers)
            if (entry.Key.a == null || entry.Key.b == null || !placed.Contains(entry.Key.a) || !placed.Contains(entry.Key.b))
            {
                if (entry.Value != null) Destroy(entry.Value.gameObject);
                obsolete.Add(entry.Key);
            }
        foreach (var key in obsolete) solarPeers.Remove(key);
        var stations = new List<BuildingInstance>();
        foreach (BuildingInstance item in placed)
            if (item != null && item.Kind == BuildingKind.SolarStation) stations.Add(item);
        BuildingInstance command=CommandPost();
        for (int a=0;a<stations.Count;a++)
        {
            BuildingInstance station=stations[a];
            if(station==null || !station.isActiveAndEnabled) continue;
            if (command != null && WithinSolarRange(station,command) && !powerCables.ContainsKey(station))
            {
                Vector3[] direct = SolarPowerCable.Plan(terrain,station.transform.position,station.transform.rotation,
                    station.Definition.footprintRadius,command,placed,powerCables.Values,station,searchLimit: 500);
                if (direct != null)
                {
                    QuoteCable(station,command,direct);
                }
                yield return null;
            }
            for(int b=a+1;b<stations.Count;b++)
            {
                BuildingInstance neighbor=stations[b];
                if(station==null || !station.isActiveAndEnabled) break;
                if(neighbor==null || !neighbor.isActiveAndEnabled) continue;
                if (!WithinSolarRange(station,neighbor) || solarPeers.ContainsKey((station,neighbor))) continue;
                Vector3[] route = SolarPowerCable.Plan(terrain,station.transform.position,station.transform.rotation,
                    station.Definition.footprintRadius,neighbor,placed,solarPeers.Values,station,searchLimit: 500);
                BuildingInstance emitter = station, receiver = neighbor;
                if (route == null)
                {
                    yield return null;
                    if(station==null || neighbor==null || !station.isActiveAndEnabled || !neighbor.isActiveAndEnabled) continue;
                    emitter = neighbor;
                    receiver = station;
                    route = SolarPowerCable.Plan(terrain,neighbor.transform.position,neighbor.transform.rotation,
                        neighbor.Definition.footprintRadius,station,placed,solarPeers.Values,neighbor,searchLimit: 500);
                }
                if (route != null)
                {
                    QuoteCable(emitter,receiver,route,station,neighbor);
                }
                yield return null;
            }
        }
        wiringJob=null;
        RefreshPower();
    }

    bool WithinSolarRange(BuildingInstance a,BuildingInstance b)
    {
        Vector3 delta=a.transform.position-b.transform.position;
        return delta.x*delta.x+delta.z*delta.z <= solarConnectionRadius*solarConnectionRadius;
    }

    IEnumerable<(BuildingInstance a,BuildingInstance b)> LiveSolarPeers()
    {
        foreach (var entry in solarPeers)
            if (entry.Value != null && entry.Value.IsTransmitting) yield return entry.Key;
    }

    float DirectSunlight(BuildingInstance station)
    {
        Light sun=RenderSettings.sun;
        if (sun == null || !sun.isActiveAndEnabled || sun.type != LightType.Directional || sun.intensity <= 0f)
            return 0f;
        Vector3 direction=-sun.transform.forward;
        Vector3 face=station.transform.rotation*SolarArrayLayout.Tilt*Vector3.up;
        float incidence=direction.y > .001f ? Mathf.Max(0f,Vector3.Dot(direction,face)) : 0f;
        if (incidence <= 0f) return 0f;
        int exposed=0;
        for(int row=0;row<SolarArrayLayout.Rows;row++)
        for(int column=0;column<SolarArrayLayout.Columns;column++)
        for(int sample=0;sample<4;sample++)
        {
            Vector3 point=station.transform.TransformPoint(SolarArrayLayout.Sample(column,row,sample));
            int hits=Physics.RaycastNonAlloc(point+direction*.12f,direction,sunlightHits,
                12000f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bool shaded=hits==sunlightHits.Length;
            for(int i=0;i<hits;i++)
            {
                Collider collider=sunlightHits[i].collider;
                if(collider==null) continue;
                bool panel=SolarArrayLayout.IsPanel(collider);
                if(!panel)
                {
                    if(collider.transform.IsChildOf(station.transform)) continue;
                    var module=collider.GetComponentInParent<LunarBaseModule>();
                    // A solid selection box would shade the empty lanes between other stations' arrays.
                    if(module!=null && module.IsSolar && collider.transform==module.transform) continue;
                }
                shaded=true;
                break;
            }
            if(!shaded) exposed++;
        }
        return incidence*exposed/(SolarArrayLayout.Rows*SolarArrayLayout.Columns*4f);
    }

    void PlaceRing(LineRenderer ring,Vector3 center,float radius,int samples,float width)
    {
        ring.useWorldSpace=true;
        ring.widthMultiplier=width;
        var locations=new Vector3[samples];
        for (int i=0;i<samples;i++)
        {
            float angle=i*Mathf.PI*2f/samples;
            Vector3 point=center+new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle))*radius;
            point.y=terrain.transform.position.y+terrain.SampleHeight(point)+.31f;
            locations[i]=point;
        }
        ring.positionCount=samples;
        ring.SetPositions(locations);
    }
}
