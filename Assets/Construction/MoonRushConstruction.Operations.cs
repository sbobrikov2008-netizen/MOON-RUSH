using System.Collections.Generic;
using TMPro;
using UnityEngine;

public sealed partial class MoonRushConstruction
{
    readonly Dictionary<string, Material> operationsMaterials = new Dictionary<string, Material>();
    ColonyIndustry.Pipe inspectedPipe;
    bool removalPending;
    LunarColonyOperations operations;

    readonly Dictionary<BuildingInstance,float> irradiance = new Dictionary<BuildingInstance,float>();
    readonly List<(float distance, Vector3 location, Quaternion facing)> corridorLights = new List<(float,Vector3,Quaternion)>();
    readonly List<(float distance,LunarBaseModule module)> nearbyInteriors=new();
    readonly Light[] lampPool = new Light[18];
    bool gridDirty = true, crossingDirty, hangarWiringDirty;
    int solarCursor, solarScanRemaining;
    float nextSolarScan, solarBalanceDeadline;
    bool solarBalanceDirty;
    float nextLightUpdate;
    System.Collections.IEnumerator crossingWork, hangarWork;

    float CachedSunlight(BuildingInstance station) => irradiance.TryGetValue(station,out float value) ? value : 0f;

    void UpdateGridAndLights()
    {
        if (crossingDirty && crossingWork == null)
        {
            crossingDirty = false;
            crossingWork = RefitConnections();
        }
        if (crossingWork != null && !crossingWork.MoveNext()) crossingWork = null;
        if (hangarWiringDirty && hangarWork == null)
        {
            hangarWiringDirty = false;
            hangarWork = WireHangars();
        }
        if (hangarWork != null && !hangarWork.MoveNext()) hangarWork = null;
        // Spread a shadow refresh across frames; a settled grid needs no rebuild.
        if (solarScanRemaining==0 && Time.unscaledTime>=nextSolarScan)
        {
            solarScanRemaining=placed.Count;
            nextSolarScan=Time.unscaledTime+.60f;
        }
        if(placed.Count==0) solarScanRemaining=0;
        for(int checkedStations=0;solarScanRemaining>0 && checkedStations<2;solarScanRemaining--)
        {
            if(solarCursor>=placed.Count) solarCursor=0;
            BuildingInstance candidate=placed[solarCursor++];
            if(candidate==null || candidate.Kind!=BuildingKind.SolarStation) continue;
            checkedStations++;
            float value=DirectSunlight(candidate);
            if(irradiance.TryGetValue(candidate,out float previous) && Mathf.Abs(value-previous)<.005f) continue;
            irradiance[candidate]=value;
            if(!solarBalanceDirty) solarBalanceDeadline=Time.unscaledTime+.25f;
            solarBalanceDirty=true;
        }
        if (gridDirty || solarBalanceDirty && (solarScanRemaining==0 || Time.unscaledTime>=solarBalanceDeadline))
        {
            gridDirty=false;
            solarBalanceDirty=false;
            ApplyPowerBalance();
            nextLightUpdate=0f;
        }
        if (Time.unscaledTime < nextLightUpdate || mapCamera==null) return;
        if(travelScreen!=0) return;
        nextLightUpdate=Time.unscaledTime+.3f;
        corridorLights.Clear();
        // Rank lights around the map focus. Emissive fixtures remain visible throughout the base.
        var viewRay=mapCamera.ViewportPointToRay(new Vector3(.5f,.5f,0f));
        Vector3 focus=surface.Raycast(viewRay,out RaycastHit hit,mapCamera.farClipPlane) ?
            hit.point : mapCamera.transform.position;
        nearbyInteriors.Clear();
        foreach(var building in placed)
            if(building!=null && building.TryGetComponent(out LunarBaseModule module) && module.HasInteriorLighting)
            {
                float distance=(building.transform.position-focus).sqrMagnitude;
                if(distance<150f*150f && building.HasPower) nearbyInteriors.Add((distance,module));
                else module.SetInteriorLighting(0);
            }
        nearbyInteriors.Sort((a,b)=>a.distance.CompareTo(b.distance));
        int lightBudget=PerformanceProfiles[performanceMode].lamps*2;
        foreach(var interior in nearbyInteriors)
            lightBudget-=interior.module.SetInteriorLighting(Mathf.Clamp(lightBudget,0,3));

        foreach (PressureCorridor corridor in corridors)
            if (corridor!=null && corridor.IsPowered)
                foreach (var fixture in corridor.Fixtures)
                {
                    float distance=(fixture.position-focus).sqrMagnitude;
                    if(distance<150f*150f) corridorLights.Add((distance,fixture.position,fixture.facing));
                }
        corridorLights.Sort((a,b)=>a.distance.CompareTo(b.distance));
        for (int i=0;i<lampPool.Length;i++)
        {
            if (i>=corridorLights.Count || i>=PerformanceProfiles[performanceMode].lamps)
            {
                if (lampPool[i]!=null) lampPool[i].enabled=false;
                continue;
            }
            Light lamp=lampPool[i];
            if (lamp==null)
            {
                var source=new GameObject("Pooled white corridor lamp",typeof(Light));
                source.transform.SetParent(transform,false);
                lamp=lampPool[i]=source.GetComponent<Light>();
                lamp.type=LightType.Spot;
                lamp.spotAngle=119f;
                lamp.innerSpotAngle=72f;
                lamp.color=new Color(1f,.94f,.86f);
                lamp.range=5.4f;
                lamp.intensity=5.6f;
                lamp.shadows=LightShadows.None;
            }
            var fitting=corridorLights[i];
            lamp.transform.SetPositionAndRotation(fitting.location,fitting.facing);
            lamp.enabled=true;
        }
    }

    void SuspendLunarLighting()
    {
        foreach(var lamp in lampPool) if(lamp!=null) lamp.enabled=false;
        foreach(var building in placed)
            if(building!=null && building.TryGetComponent(out LunarBaseModule module)) module.SetInteriorLighting(0);
        nextLightUpdate=0f;
    }

    Material OperationsMaterial(string name, Color color)
    {
        if (!operationsMaterials.TryGetValue(name, out Material material))
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
            material.SetFloat("_Smoothness", .37f);
            material.enableInstancing = true;
            operationsMaterials.Add(name, material);
        }
        return material;
    }

    void TickOperations()
    {
        if (operations == null)
        {
            operations = gameObject.AddComponent<LunarColonyOperations>();
            operations.Initialize(terrain, placed, corridors, OperationsMaterial, industry.CollectSample, delivery, industry.CollectSample);
            operations.CrashRecorded=ReportLunarImpact;
            operations.PadCollisionImpact=DestroyCollisionArea;
            operations.CommercialPadInUse=CommercialPadInUse;
            operations.StaffingEnabled=true;
            operations.CurrentColonyDay=()=>colonyDay;
            operations.CrewLanded=()=>TickColony(0);
            operations.SuitRefillAvailable=member=>CanAccessOxygen(member);
            operations.OverlapEarthPreparation=true;
            operations.RoverLimit=0;
            operations.SurveyStopSeconds=Mathf.Max(1f,colonyBalance.surveyStopSeconds);
            operations.FindRoverFreight=()=>industry.RoverFreight(placed);
            operations.LoadRoverFreight=industry.LoadRover;
            operations.UnloadRoverFreight=industry.UnloadRover;
        }
        operations.UseIndustrialObstacles=industry.Pipes.Count>0;
    }

    bool CanAccessOxygen(ColonyPersonnel.Member member)
    {
        if(member.Supplies[2]>0d || dailyOutput[2]>0d && dailyOutput[2]>=dailyDemand[2]) return true;
        if(reserves[2]<=0d) return false;
        AllocateSupplies(2,DailyRation(2));
        return member.Supplies[2]>0d;
    }

    void ClearRemovalSelection()
    {
        inspectedPipe = null;
        removalPending = false;
        if (removeBuildingLabel != null) removeBuildingLabel.text = "Удалить";
    }

    void FitIndustryLink(ColonyIndustry.Pipe link,IReadOnlyList<(Vector3 from, Vector3 to)> spans,
        IReadOnlyList<(Vector3 center, float radius)> modules)
    {
        link.Visual.GetComponent<IndustrialPipeVisual>().SetRoute(
            SolarPowerCable.FitCrossings(terrain,link.Path,spans,modules,ColonyIndustry.IsSolid(link.Cargo)?1.15f:.49f));
    }

    readonly Texture[] linkThumbnails=new Texture[2];

    static string LinkTitle(bool conveyor) => conveyor?"Герметичный промышленный конвейер":"Промышленный трубопровод";
    static string LinkPurpose(bool conveyor) => conveyor?"Везёт реголит с добычи на переработку, а концентрат — в топливный цех.":
        "Транспортирует готовое ракетное топливо из производственного цеха в топливное хранилище.";
    static string LinkTechnology(bool conveyor) => conveyor?
        "Ролики ведут ленту внутри прозрачного кожуха, который удерживает минеральную пыль. Стыковочные секции закрывают зоны подачи и разгрузки.":"Фланцевые соединения удерживают давление в металлической магистрали. Опоры привязывают линию к грунту, а отсекающие клапаны изолируют участки для обслуживания.";

    Transform BuildLinkStudio(Transform parent,bool conveyor)
    {
        Transform model=LunarVehicleModels.Root(parent,LinkTitle(conveyor));
        var visual=ConfigureLinkVisual(model.gameObject,conveyor?ColonyIndustry.Resource.Ore:ColonyIndustry.Resource.Fuel);
        visual.SetRoute(new[]{
            new Vector3(-5f,.55f,-1.35f),new Vector3(-.5f,.55f,-1.35f),
            new Vector3(1.5f,.55f,-.7f),new Vector3(4.5f,.55f,1.35f)
        },true);
        return model;
    }

    void RefreshPipeCard()
    {
        if(inspectedPipe==null) return;
        if(inspectedPipe.Visual==null || inspectedPipe.Source==null || inspectedPipe.Target==null)
        {
            CloseInspection();
            return;
        }
        string status=inspectedPipe.Source.HasPower && inspectedPipe.Target.HasPower?
            "Оба сооружения получают питание":"Подача остановлена: один из концов обесточен";
        if(inspectionPower.text!=status) inspectionPower.text=status;
    }

    void InspectPipe(ColonyIndustry.Pipe pipe)
    {
        if(pipe.Visual==null || pipe.Source==null || pipe.Target==null) return;
        CloseInspection();
        inspectedPipe = pipe;
        SetCatalogOpen(false);
        bool belt=ColonyIndustry.IsSolid(pipe.Cargo);
        inspectionTitle.text=LinkTitle(belt);
        string purpose=pipe.Cargo==ColonyIndustry.Resource.Water?
            "Подаёт воду со станции добычи в топливный цех.":LinkPurpose(belt);
        inspectionDescription.text=purpose+"\n\n"+LinkTechnology(belt);
        string cargo=pipe.Cargo switch
        {
            ColonyIndustry.Resource.Ore=>"Реголит",
            ColonyIndustry.Resource.Refined=>"Минеральный концентрат",
            ColonyIndustry.Resource.Water=>"Вода",
            _=>"Ракетное топливо"
        };
        inspectionCharacteristics.text="Транспортируемый материал: "+cargo+"\n"+
            pipe.Source.Definition.title+" → "+pipe.Target.Definition.title;
        inspectionImage.enabled=true;
        ShowThumbnail(inspectionImage,linkThumbnails[belt?1:0] ??
            Resources.Load<Texture2D>(belt?"ConveyorCatalog":"PipelineCatalog"));
        RefreshPipeCard();
        inspectionStock.gameObject.SetActive(false);
        removeBuildingButton.gameObject.SetActive(true);
        inspectionPanel.gameObject.SetActive(true);
        UpdateInspectionScale();
        ResetInspectionScroll();
        inspectionOutline.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        inspectionOutline.loop = false;
        inspectionOutline.positionCount = pipe.Path.Length;
        for (int i = 0; i < pipe.Path.Length; i++)
            inspectionOutline.SetPosition(i,pipe.Path[i]+Vector3.up*.42f);
        inspectionOutline.gameObject.SetActive(true);
    }
}
