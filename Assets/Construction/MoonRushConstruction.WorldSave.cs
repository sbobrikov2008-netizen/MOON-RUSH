using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class MoonRushConstruction
{
    const string LatestWorldKey="moon-rush.latest-world", WorldListKey="moon-rush.world-list";
    readonly List<(string id,long utcTicks)> worldChoices=new();
    int worldChoice;
    TMPro.TextMeshProUGUI worldLoadLabel,worldSaveDate;
    string worldId;
    float nextWorldSave;

    [Serializable] sealed class SavedWorld
    {
        public double day, expeditionStart;
        public LunarEconomy.Save economy;
        public SavedCable[] cables;
        public long savedUtcTicks;
        public long budget;
        public float battery;
        public int unread;
        public bool flag, expeditionComplete, rocketSelected, journalCategorized;
        public double[] reserves;
        public SavedWorker[] workers;
        public SavedBuilding[] buildings;
        public SavedCorridor[] corridors;
        public SavedPipe[] pipes;
        public ColonyIndustry.Save industry;
        public SavedMessage[] messages;
        public string[] guidance;
        public int[] modules, reserveAlerts;
        public LunarDelivery.FlightSave draft;
        public SavedFlight[] flights;
        public SavedRover[] rovers;
        public SavedWreck[] wrecks;
        public SavedRocket[] rockets;
        public SavedShuttle[] shuttles;
    }

    [Serializable] sealed class SavedWorker
    {
        public bool lost, indoor, hasPosition;
        public double arrival, bodyUntil=-1;
        public double[] supplies, shortages;
        public string date, flight, cause, arrivalFlight;
        public Vector3 position;
        public int room=-1;
    }

    [Serializable] sealed class SavedBuilding
    {
        public BuildingKind kind;
        public string airportId;
        public long paid;
        public Vector3 position;
        public Quaternion rotation;
        public float battery;
    }

    [Serializable] sealed class SavedCorridor
    {
        public int first, second, start, end;
        public Vector3[] route;
        public long paid;
    }

    [Serializable] sealed class SavedPipe
    {
        public int first, second;
        public ColonyIndustry.Resource cargo;
        public Vector3[] route;
        public long paid;
    }

    [Serializable] sealed class SavedCable
    {
        public int source,target,first,second;
        public bool peer;
        public Vector3[] route;
        public long paid;
    }

    [Serializable] sealed class SavedFlight
    {
        public LunarDelivery.FlightSave mission;
        public Vector2 rendezvous;
        public bool runwayReserved;
        public string airportId;
        public Vector3 runway,impactStart;
        public Quaternion runwayRotation;
        public float runwayTime,impactTime;
    }

    [Serializable] sealed class SavedMessage
    {
        public NoticeKind kind;
        public JournalCategory category;
        public string sender, body, title;
        public long utcTicks, arrivalUtcTicks;
        public bool unread;
    }

    [Serializable] internal sealed class SavedRover
    {
        public Vector3 position;
        public Quaternion rotation;
        public int hangar,slot;
        public bool parked,commissioned;
        public string flight;
        public double day=-1;
    }

    [Serializable] internal sealed class SavedWreck
    {
        public string report;
        public Vector3 origin;
        public Vector3[] positions, scales;
        public Quaternion[] rotations;
    }

    [Serializable] internal sealed class SavedRocket
    {
        public bool small;
        public Vector3 position;
        public Quaternion rotation;
        public int pad;
        public string manifest;
    }

    static string WorldKey(string id) => "moon-rush.world."+id;

    void StartNewWorld()
    {
        if(countryChosen) return;
        // This screen is created by a fresh scene. Legacy global memorial entries
        // are never read by world slots.
        worldId=Guid.NewGuid().ToString("N");
        string previous=PlayerPrefs.GetString(WorldListKey,"");
        PlayerPrefs.SetString(WorldListKey,string.IsNullOrEmpty(previous)?worldId:worldId+"|"+previous);
        countryChosen=true;
        countryPanel.gameObject.SetActive(false);
        SaveWorld();
    }

    void TickWorldSave()
    {
        if(Time.unscaledTime<nextWorldSave) return;
        nextWorldSave=Time.unscaledTime+5f;
        SaveWorld();
    }

    void OnApplicationPause(bool paused)
    {
        performancePaused=paused;
        ApplyFrameLimit();
        if(paused) SaveWorld();
    }

    void OnApplicationQuit() => SaveWorld();

    void SaveWorld()
    {
        if(string.IsNullOrEmpty(worldId) || !countryChosen || operations?.HasActiveLunarArrival==true) return;
        var modules=(BuildingKind[])Enum.GetValues(typeof(BuildingKind));
        var buildings=new List<BuildingInstance>();
        foreach(var site in placed)
            if(site!=null && site.Kind!=BuildingKind.PressureCorridor) buildings.Add(site);
        SaveEconomy();
        var save=new SavedWorld
        {
            economy=economy,day=colonyDay,savedUtcTicks=DateTime.UtcNow.Ticks,expeditionStart=expeditionStarted,budget=flightBudget,flag=flagUnlocked,
            expeditionComplete=expeditionComplete,journalCategorized=true,unread=unreadMessages,battery=delivery.BootstrapBattery,
            reserves=(double[])reserves.Clone(),reserveAlerts=(int[])reserveAlertLevels.Clone(),rocketSelected=rocketSelected,
            guidance=new List<string>(sentGuidance).ToArray(),
            modules=Array.ConvertAll(modules,delivery.ModuleStock),
            draft=delivery.CaptureFlight(delivery.Items),
            shuttles=parkedShuttles.FindAll(shuttle=>shuttle.Airport!=null && placed.Contains(shuttle.Airport)).ConvertAll(shuttle=>shuttle.Save).ToArray(),
            flights=orbitalFlights.ConvertAll(flight=>new SavedFlight
                {mission=flight.Mission.CaptureFlight(delivery.Items),rendezvous=flight.Rendezvous,runwayReserved=flight.RunwayReserved,runway=flight.Runway,airportId=flight.AirportId,
                    runwayRotation=flight.RunwayRotation,runwayTime=flight.RunwayTime,impactStart=flight.ImpactStart,impactTime=flight.ImpactTime}).ToArray(),
            industry=industry.Capture(buildings),
            buildings=buildings.ConvertAll(site=>new SavedBuilding
                {kind=site.Kind,airportId=site.AirportId,position=site.transform.position,rotation=site.transform.rotation,battery=site.AssemblyEnergySpent,paid=site.PaidCost}).ToArray(),
            workers=Array.ConvertAll(personnel.Members,member=>
            {
                var worker=new SavedWorker
                {
                    lost=member.Lost,arrival=member.Arrival,supplies=(double[])member.Supplies.Clone(),
                    shortages=(double[])member.DaysWithoutSupply.Clone(),
                    date=member.DeathDate,flight=member.DeathFlight,cause=member.DeathCause,
                    arrivalFlight=member.ArrivalFlight,bodyUntil=member.BodyUntil
                };
                if(operations!=null && operations.TryGetWorkerLocation(member,out var position,out var room))
                {
                    worker.hasPosition=true;
                    worker.position=position;
                    worker.room=buildings.IndexOf(room);
                    worker.indoor=worker.room>=0;
                }
                return worker;
            }),
            messages=messageArchive.ConvertAll(entry=>new SavedMessage{kind=entry.kind,category=entry.category,sender=entry.sender,body=entry.message,title=entry.title,utcTicks=entry.utcTicks,arrivalUtcTicks=entry.arrivalUtcTicks,unread=entry.unread}).ToArray(),
            rovers=operations?.SaveRovers(buildings)??Array.Empty<SavedRover>(),
            wrecks=operations?.SaveWrecks()??Array.Empty<SavedWreck>(),
            rockets=operations?.SaveParkedRockets(buildings)??Array.Empty<SavedRocket>()
        };
        var connections=new List<SavedCorridor>();
        foreach(var corridor in corridors)
        {
            if(corridor==null) continue;
            int first=buildings.IndexOf(corridor.First),second=buildings.IndexOf(corridor.Second);
            if(first<0 || second<0) continue;
            int start=PortIndex(corridor.First,corridor.StartPort),end=PortIndex(corridor.Second,corridor.EndPort);
            if(start<0 || end<0) continue;
            connections.Add(new SavedCorridor{first=first,second=second,start=start,end=end,paid=corridor.GetComponent<BuildingInstance>().PaidCost,route=new List<Vector3>(corridor.Route).ToArray()});
        }
        save.corridors=connections.ToArray();
        var pipes=new List<SavedPipe>();
        foreach(var pipe in industry.Pipes)
        {
            int first=buildings.IndexOf(pipe.Source),second=buildings.IndexOf(pipe.Target);
            if(first>=0 && second>=0 && pipe.Path!=null)
                pipes.Add(new SavedPipe{first=first,second=second,cargo=pipe.Cargo,route=pipe.Path,paid=pipe.PaidCost});
        }
        save.pipes=pipes.ToArray();
        var cables=new List<SavedCable>();
        foreach(var entry in powerCables) CaptureCable(entry.Key,entry.Value,entry.Key,entry.Value!=null?entry.Value.Command:null,false);
        foreach(var entry in solarPeers)
            if(entry.Value!=null)
                CaptureCable(entry.Value.Command==entry.Key.a?entry.Key.b:entry.Key.a,entry.Value,entry.Key.a,entry.Key.b,true);
        save.cables=cables.ToArray();
        PlayerPrefs.SetString(WorldKey(worldId),JsonUtility.ToJson(save));
        PlayerPrefs.SetString(LatestWorldKey,worldId);
        PlayerPrefs.Save();

        void CaptureCable(BuildingInstance source,SolarPowerCable cable,BuildingInstance first,BuildingInstance second,bool peer)
        {
            if(cable==null || cable.Path==null) return;
            int a=buildings.IndexOf(source), b=buildings.IndexOf(cable.Command);
            int keyA=buildings.IndexOf(first), keyB=buildings.IndexOf(second);
            if(a<0 || b<0 || keyA<0 || keyB<0) return;
            cables.Add(new SavedCable{source=a,target=b,first=keyA,second=keyB,peer=peer,
                route=new List<Vector3>(cable.Path).ToArray(),paid=cable.PaidCost});
        }
    }

    static int PortIndex(BuildingInstance building,Transform port)
    {
        var ports=building.GetComponent<LunarBaseModule>()?.ConnectionPorts;
        if(ports==null || port==null) return -1;
        for(int i=0;i<ports.Count;i++) if(ports[i]==port) return i;
        return -1;
    }

    bool TryReadWorld(string id,out SavedWorld save)
    {
        save=null;
        if(string.IsNullOrEmpty(id)) return false;
        string data=PlayerPrefs.GetString(WorldKey(id),"");
        if(string.IsNullOrEmpty(data)) return false;
        try
        {
            save=JsonUtility.FromJson<SavedWorld>(data);
        }
        catch(ArgumentException error)
        {
            Debug.LogWarning($"MOON RUSH: не удалось прочитать сохранение {id}: {error.Message}",this);
        }
        return save?.draft!=null;
    }

    void CollectWorldChoices()
    {
        worldChoices.Clear();
        var seen=new HashSet<string>();
        string latest=PlayerPrefs.GetString(LatestWorldKey,"");
        string index=PlayerPrefs.GetString(WorldListKey,"");
        foreach(string id in (latest+"|"+index).Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries))
            if(seen.Add(id) && TryReadWorld(id,out var save)) worldChoices.Add((id,save.savedUtcTicks));
        worldChoice=0;
    }

    void UpdateWorldChoiceLabel()
    {
        if(worldChoice<0 || worldChoice>=worldChoices.Count)
        {
            worldSaveDate.text=string.Empty;
            return;
        }
        worldLoadLabel.text=worldChoices.Count>1?$"Загрузить мир {worldChoice+1}":"Загрузить сохранение";
        worldSaveDate.text=FormatLocalTimestamp(worldChoices[worldChoice].utcTicks);
    }

    void CycleWorldChoice()
    {
        if(worldChoices.Count<2) return;
        worldChoice=(worldChoice+1)%worldChoices.Count;
        UpdateWorldChoiceLabel();
    }

    internal static BuildingInstance SavedBuildingAt(List<BuildingInstance> buildings,int index) =>
        index>=0 && index<buildings.Count?buildings[index]:null;

    static void CopySavedValues(double[] source,double[] target)
    {
        if(source!=null) Array.Copy(source,target,Math.Min(source.Length,target.Length));
    }

    void LoadLatestWorld()
    {
        if(countryChosen || worldChoice<0 || worldChoice>=worldChoices.Count) return;
        string id=worldChoices[worldChoice].id;
        if(!TryReadWorld(id,out var save)) return;
        worldId=id;
        colonyDay=delivery.ColonyDay=save.day;
        expeditionStarted=save.expeditionStart;
        expeditionComplete=save.expeditionComplete;
        flagUnlocked=save.flag;
        RestoreEconomy(save.economy,save.budget);
        if(save.guidance!=null) sentGuidance.UnionWith(save.guidance);
        CopySavedValues(save.reserves,reserves);
        if(save.reserveAlerts!=null) Array.Copy(save.reserveAlerts,reserveAlertLevels,Math.Min(save.reserveAlerts.Length,reserveAlertLevels.Length));
        for(int i=0;i<(save.workers?.Length??0) && i<personnel.Members.Length;i++)
        {
            var member=personnel.Members[i];
            var worker=save.workers[i];
            if(worker==null) continue;
            member.Lost=worker.lost; member.Arrival=worker.arrival;
            member.BodyUntil=worker.bodyUntil; member.ArrivalFlight=worker.arrivalFlight;
            member.DeathDate=worker.date; member.DeathFlight=worker.flight; member.DeathCause=worker.cause;
            CopySavedValues(worker.supplies,member.Supplies);
            CopySavedValues(worker.shortages,member.DaysWithoutSupply);
        }
        var modules=(BuildingKind[])Enum.GetValues(typeof(BuildingKind));
        for(int i=0;i<(save.modules?.Length??0) && i<modules.Length;i++) delivery.RestoreStock(modules[i],save.modules[i]);
        delivery.RestoreRoverStock((save.rovers?.Length??0),save.battery);
        delivery.RestoreFlight(save.draft,false);
        if(delivery.SeatLimit<=0)
            delivery.SeatLimit=delivery.Small?colonyBalance.smallSeats:colonyBalance.largeSeats;
        if(delivery.State==LunarDelivery.Stage.Planning)
            foreach(var cargo in delivery.Items)
                if(cargo.Module.HasValue) cargo.Count=0;
        rocketSelected=save.rocketSelected;
        selectedForFlight=delivery.Number;
        foreach(var flight in save.flights??Array.Empty<SavedFlight>())
            if(flight?.mission!=null)
            {
                var restoredFlight=TrackOrbitalFlight(delivery.RestoreFlight(flight.mission,true),flight.rendezvous);
                restoredFlight.RunwayReserved=flight.runwayReserved;
                restoredFlight.Runway=flight.runway;
                restoredFlight.AirportId=flight.airportId;
                restoredFlight.RunwayRotation=flight.runwayReserved?flight.runwayRotation:Quaternion.identity;
                restoredFlight.RunwayTime=flight.runwayTime;
                restoredFlight.ImpactStart=flight.impactStart;
                restoredFlight.ImpactTime=flight.impactTime;
            }
        for(int i=0;i<(save.messages?.Length??0);i++)
        {
            var message=save.messages[i];
            if(message==null) continue;
            messageArchive.Add(new JournalMessage{kind=message.kind,sender=message.sender,message=message.body,
                title=message.title,utcTicks=message.utcTicks,arrivalUtcTicks=message.arrivalUtcTicks,
                category=!save.journalCategorized && IsLegacyGuidance(message.sender,message.body)?
                    JournalCategory.Guidance:message.category,
                unread=message.unread || save.reserveAlerts==null && i>=(save.messages?.Length??0)-save.unread});
        }
        SyncMessageBadge();

        var restored=new List<BuildingInstance>();
        foreach(var building in save.buildings??Array.Empty<SavedBuilding>())
        {
            if(building==null || !catalogBuildings.TryGetValue(building.kind,out var def) || def.prefab==null)
            {
                restored.Add(null); // Preserve saved indices for every other object.
                continue;
            }
            var root=Instantiate(def.prefab,building.position,building.rotation,transform);
            if(root.TryGetComponent(out LunarLandingPad pad)) pad.FitRamp(terrain,building.position,building.rotation,true);
            if(root.GetComponentInChildren<CargoHangarRamp>() is CargoHangarRamp ramp)
                ramp.Fit(terrain,building.position,building.rotation,true);
            if(building.kind is not (BuildingKind.LandingPad or BuildingKind.UnitedStatesFlag))
                TerrainFoundation.Add(root,root.GetComponent<MeshRenderer>().sharedMaterials[2]).Fit(terrain,building.kind);
            root.name=def.title;
            root.SetActive(true);
            var site=root.AddComponent<BuildingInstance>();
            site.Initialize(def,BuildingStatus.Built);
            if(site.Kind==BuildingKind.LunarAirport) site.AirportId=building.airportId??Guid.NewGuid().ToString("N");
            site.AssemblyEnergySpent=building.battery;
            site.PaidCost=building.paid;
            placed.Add(site);
            restored.Add(site);
            AddPortCaps(site);
            AddIndustrySockets(site);
            ShowDepositsForMining(site);
        }
        foreach(var shuttle in save.shuttles??Array.Empty<SavedShuttle>()) RestoreParkedShuttle(shuttle);
        foreach(var corridor in save.corridors??Array.Empty<SavedCorridor>())
        {
            if(corridor==null) continue;
            var first=SavedBuildingAt(restored,corridor.first);
            var second=SavedBuildingAt(restored,corridor.second);
            var firstPorts=first!=null?first.GetComponent<LunarBaseModule>()?.ConnectionPorts:null;
            var secondPorts=second!=null?second.GetComponent<LunarBaseModule>()?.ConnectionPorts:null;
            if(firstPorts==null || secondPorts==null || corridor.start<0 || corridor.start>=firstPorts.Count ||
                corridor.end<0 || corridor.end>=secondPorts.Count || corridor.route==null || corridor.route.Length<2 ||
                !catalogBuildings.TryGetValue(BuildingKind.PressureCorridor,out var corridorDefinition)) continue;
            var start=firstPorts[corridor.start];
            var end=secondPorts[corridor.end];
            if(start!=null && end!=null)
                InstallCorridor(corridorDefinition,first,second,start,end,corridor.route).PaidCost=corridor.paid;
        }
        foreach(var pipe in save.pipes??Array.Empty<SavedPipe>())
        {
            if(pipe==null) continue;
            var first=SavedBuildingAt(restored,pipe.first);
            var second=SavedBuildingAt(restored,pipe.second);
            if(first==null || second==null || pipe.route==null || pipe.route.Length<2) continue;
            var root=new GameObject("Восстановленное промышленное соединение");
            root.transform.SetParent(transform,false);
            ConfigureLinkVisual(root,pipe.cargo);
            industry.Add(first,second,pipe.cargo,root,pipe.route);
            industry.Pipes[industry.Pipes.Count-1].PaidCost=pipe.paid;
        }
        foreach(var cable in save.cables??Array.Empty<SavedCable>())
        {
            if(cable==null || cable.route==null || cable.route.Length<2) continue;
            var source=SavedBuildingAt(restored,cable.source);
            var target=SavedBuildingAt(restored,cable.target);
            var first=SavedBuildingAt(restored,cable.first);
            var second=SavedBuildingAt(restored,cable.second);
            if(source==null || target==null || first==null || second==null) continue;
            var restoredCable=SolarPowerCable.Install(source,target,cable.route);
            restoredCable.PaidCost=cable.paid;
            if(cable.peer) solarPeers[(first,second)]=restoredCable;
            else powerCables[source]=restoredCable;
        }
        industry.Restore(save.industry,restored);
        if(save.industry?.surveyed!=null)
            foreach(var deposit in save.industry.surveyed) RevealDeposit(deposit);
        TickOperations();
        foreach(var rover in save.rovers??Array.Empty<SavedRover>()) if(rover!=null) operations.RestoreRover(rover,restored);
        foreach(var wreck in save.wrecks??Array.Empty<SavedWreck>()) if(wreck!=null) operations.RestoreWreck(wreck);
        foreach(var rocket in save.rockets??Array.Empty<SavedRocket>()) if(rocket!=null) operations.RestoreParkedRocket(rocket,restored);
        for(int i=0;i<(save.workers?.Length??0) && i<personnel.Members.Length;i++)
        {
            var worker=save.workers[i];
            if(worker==null || worker.arrival<0 || worker.lost && (!worker.hasPosition || worker.bodyUntil<=colonyDay)) continue;
            operations.RestoreWorker(personnel.Members[i],i,worker.position,
                worker.indoor?SavedBuildingAt(restored,worker.room):null);
        }
        countryChosen=true;
        countryPanel.gameObject.SetActive(false);
        QueueSolarWiring();
        EnsureHangarCables();
        RefreshCableCrossings();
        RefreshPower();
        RefreshButtons();
    }
}

internal sealed partial class LunarColonyOperations
{
    internal bool HasActiveLunarArrival=>delivery!=null &&
        delivery.State is LunarDelivery.Stage.Landing or LunarDelivery.Stage.Unloading or LunarDelivery.Stage.Departure or LunarDelivery.Stage.Crashing;

    internal bool TryGetWorkerLocation(ColonyPersonnel.Member member,out Vector3 position,out BuildingInstance room)
    {
        var agent=arrivedCrew.Find(worker=>worker.Passenger?.Person==member);
        position=agent!=null?agent.Model.Root.position:Vector3.zero;
        room=agent!=null && agent.IndoorArrival?agent.Room:null;
        return agent!=null;
    }

    internal void RestoreWorker(ColonyPersonnel.Member member,int index,Vector3 position,BuildingInstance room)
    {
        var agent=new Agent
        {
            Model=models.Person(transform,room==null,index%3),Room=room,IndoorArrival=room!=null,
            Passenger=new LunarDelivery.Passenger(member.Name,member.Role,member.ArrivalFlight??"",index+1){Person=member},
            Arrival=new ArrivalDuty{Anchor=position,HasVisitedTerrain=true}
        };
        agent.Model.Root.position=room!=null?position:Grounded(position);
        arrivedCrew.Add(agent);
    }

    internal MoonRushConstruction.SavedRover[] SaveRovers(List<BuildingInstance> buildings)
    {
        var result=new MoonRushConstruction.SavedRover[deliveredRovers];
        for(int i=0;i<result.Length;i++)
        {
            var rover=rovers[i];
            result[i]=new MoonRushConstruction.SavedRover{position=rover.Model.Root.position,
                rotation=rover.Model.Root.rotation,hangar=buildings.IndexOf(rover.Hangar),slot=rover.ParkingSlot,parked=rover.RoverParked,
                commissioned=rover.RoverCommissioned,flight=rover.DeliveryFlight,day=rover.DeliveredDay};
        }
        return result;
    }

    internal void RestoreRover(MoonRushConstruction.SavedRover saved,List<BuildingInstance> buildings)
    {
        RegisterDeliveredRover(saved.position,saved.rotation,saved.flight,saved.flight!=null?saved.day:-1);
        var rover=rovers[deliveredRovers-1];
        rover.RoverCommissioned=saved.commissioned || saved.parked;
        if(saved.hangar<0 || saved.hangar>=buildings.Count || saved.slot<0 || saved.slot>=HangarCapacity) return;
        rover.Hangar=buildings[saved.hangar];
        if(rover.Hangar==null) return;
        rover.ParkingSlot=saved.slot;
        rover.RoverParked=saved.parked;
        rover.NeedsFirstDock=!rover.RoverCommissioned;
        rover.EmergencyReturn=rover.RoverCommissioned && !saved.parked;
    }

    internal MoonRushConstruction.SavedWreck[] SaveWrecks()
    {
        var result=new List<MoonRushConstruction.SavedWreck>();
        foreach(var pair in wrecks)
        {
            int count=pair.Key.childCount;
            var saved=new MoonRushConstruction.SavedWreck{report=pair.Value,origin=pair.Key.position,
                positions=new Vector3[count],scales=new Vector3[count],rotations=new Quaternion[count]};
            for(int i=0;i<count;i++)
            {
                var piece=pair.Key.GetChild(i);
                saved.positions[i]=piece.position;
                saved.rotations[i]=piece.rotation;
                saved.scales[i]=piece.localScale;
            }
            result.Add(saved);
        }
        return result.ToArray();
    }

    internal void RestoreWreck(MoonRushConstruction.SavedWreck saved)
    {
        var root=LunarVehicleModels.Root(transform,"Обломки ракеты");
        root.position=saved.origin;
        wrecks.Add(root,saved.report);
        int count=Math.Min(saved.positions?.Length??0,Math.Min(saved.scales?.Length??0,saved.rotations?.Length??0));
        for(int i=0;i<count;i++)
        {
            var piece=CrashPart("Обломок ракеты",i%2==0?PrimitiveType.Cylinder:PrimitiveType.Cube,
                i%3==0?heatShield:scorchedPlating);
            piece.SetParent(root,false);
            piece.SetPositionAndRotation(saved.positions[i],saved.rotations[i]);
            piece.localScale=saved.scales[i];
        }
    }

    internal MoonRushConstruction.SavedRocket[] SaveParkedRockets(List<BuildingInstance> buildings)
    {
        return parkedExpeditions.ConvertAll(rocket=>new MoonRushConstruction.SavedRocket
        {
            position=rocket.root.position,rotation=rocket.root.rotation,small=rocket.small,
            manifest=rocket.manifest,pad=buildings.IndexOf(rocket.pad)
        }).ToArray();
    }

    internal void RestoreParkedRocket(MoonRushConstruction.SavedRocket saved,List<BuildingInstance> buildings)
    {
        var rocket=models.Rocket(transform,saved.small);
        rocket.root.SetPositionAndRotation(saved.position,saved.rotation);
        rocket.exhaust.gameObject.SetActive(false);
        string manifest=saved.manifest;
        const string retiredVehicle="Falcon Heavy";
        if(!saved.small && manifest?.StartsWith(retiredVehicle,StringComparison.Ordinal)==true)
            manifest="Starship"+manifest.Substring(retiredVehicle.Length);
        parkedExpeditions.Add((rocket.root,manifest,saved.small,MoonRushConstruction.SavedBuildingAt(buildings,saved.pad)));
    }
}
