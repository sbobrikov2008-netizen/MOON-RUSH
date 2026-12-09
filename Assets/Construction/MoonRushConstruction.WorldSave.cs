using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class MoonRushConstruction
{
    const string LatestWorldKey="moon-rush.latest-world", WorldListKey="moon-rush.world-list";
    string[] worldChoices=Array.Empty<string>();
    int worldChoice;
    TMPro.TextMeshProUGUI worldLoadLabel;
    string worldId;
    float nextWorldSave;

    [Serializable] sealed class SavedWorld
    {
        public double day, expeditionStart;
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
        public Vector3 position;
        public Quaternion rotation;
        public float battery;
    }

    [Serializable] sealed class SavedCorridor
    {
        public int first, second, start, end;
        public Vector3[] route;
    }

    [Serializable] sealed class SavedPipe
    {
        public int first, second;
        public ColonyIndustry.Resource cargo;
        public Vector3[] route;
    }

    [Serializable] sealed class SavedFlight
    {
        public LunarDelivery.FlightSave mission;
        public Vector2 rendezvous;
    }

    [Serializable] sealed class SavedMessage
    {
        public NoticeKind kind;
        public JournalCategory category;
        public string sender, body, title;
        public double day;
        public bool stamped, unread;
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
        var save=new SavedWorld
        {
            day=colonyDay,expeditionStart=expeditionStarted,budget=flightBudget,flag=flagUnlocked,
            expeditionComplete=expeditionComplete,journalCategorized=true,unread=unreadMessages,battery=delivery.BootstrapBattery,
            reserves=(double[])reserves.Clone(),reserveAlerts=(int[])reserveAlertLevels.Clone(),rocketSelected=rocketSelected,
            guidance=new List<string>(sentGuidance).ToArray(),
            modules=Array.ConvertAll(modules,delivery.ModuleStock),
            draft=delivery.CaptureFlight(delivery.Items),
            flights=orbitalFlights.ConvertAll(flight=>new SavedFlight
                {mission=flight.Mission.CaptureFlight(delivery.Items),rendezvous=flight.Rendezvous}).ToArray(),
            industry=industry.Capture(buildings),
            buildings=buildings.ConvertAll(site=>new SavedBuilding
                {kind=site.Kind,position=site.transform.position,rotation=site.transform.rotation,battery=site.AssemblyEnergySpent}).ToArray(),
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
            messages=messageArchive.ConvertAll(entry=>new SavedMessage{kind=entry.kind,category=entry.category,sender=entry.sender,body=entry.message,title=entry.title,day=entry.day,stamped=entry.day>=0d,unread=entry.unread}).ToArray(),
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
            connections.Add(new SavedCorridor{first=first,second=second,start=start,end=end,route=new List<Vector3>(corridor.Route).ToArray()});
        }
        save.corridors=connections.ToArray();
        var pipes=new List<SavedPipe>();
        foreach(var pipe in industry.Pipes)
        {
            int first=buildings.IndexOf(pipe.Source),second=buildings.IndexOf(pipe.Target);
            if(first>=0 && second>=0 && pipe.Path!=null)
                pipes.Add(new SavedPipe{first=first,second=second,cargo=pipe.Cargo,route=pipe.Path});
        }
        save.pipes=pipes.ToArray();
        PlayerPrefs.SetString(WorldKey(worldId),JsonUtility.ToJson(save));
        PlayerPrefs.SetString(LatestWorldKey,worldId);
        PlayerPrefs.Save();
    }

    static int PortIndex(BuildingInstance building,Transform port)
    {
        var ports=building.GetComponent<LunarBaseModule>().ConnectionPorts;
        for(int i=0;i<ports.Count;i++) if(ports[i]==port) return i;
        return -1;
    }

    void CycleWorldChoice()
    {
        if(worldChoices.Length<2) return;
        worldChoice=(worldChoice+1)%worldChoices.Length;
        worldLoadLabel.text=$"Загрузить мир {worldChoice+1}";
    }

    void LoadLatestWorld()
    {
        string id=worldChoices.Length>0?worldChoices[worldChoice]:PlayerPrefs.GetString(LatestWorldKey,"");
        string data=PlayerPrefs.GetString(WorldKey(id),"");
        if(string.IsNullOrEmpty(data)) return;
        var save=JsonUtility.FromJson<SavedWorld>(data);
        if(save==null || save.draft==null) return;
        worldId=id;
        colonyDay=delivery.ColonyDay=save.day;
        expeditionStarted=save.expeditionStart;
        expeditionComplete=save.expeditionComplete;
        flagUnlocked=save.flag;
        flightBudget=save.budget;
        sentGuidance.UnionWith(save.guidance);
        Array.Copy(save.reserves,reserves,3);
        if(save.reserveAlerts!=null) Array.Copy(save.reserveAlerts,reserveAlertLevels,Math.Min(save.reserveAlerts.Length,reserveAlertLevels.Length));
        for(int i=0;i<save.workers.Length && i<personnel.Members.Length;i++)
        {
            var member=personnel.Members[i];
            var worker=save.workers[i];
            member.Lost=worker.lost; member.Arrival=worker.arrival;
            member.BodyUntil=worker.bodyUntil; member.ArrivalFlight=worker.arrivalFlight;
            member.DeathDate=worker.date; member.DeathFlight=worker.flight; member.DeathCause=worker.cause;
            Array.Copy(worker.supplies,member.Supplies,3);
            Array.Copy(worker.shortages,member.DaysWithoutSupply,3);
        }
        var modules=(BuildingKind[])Enum.GetValues(typeof(BuildingKind));
        for(int i=0;i<save.modules.Length && i<modules.Length;i++) delivery.RestoreStock(modules[i],save.modules[i]);
        delivery.RestoreRoverStock(save.rovers.Length,save.battery);
        delivery.RestoreFlight(save.draft,false);
        if(delivery.SeatLimit<=0)
            delivery.SeatLimit=delivery.Small?colonyBalance.smallSeats:colonyBalance.largeSeats;
        if(delivery.State==LunarDelivery.Stage.Planning)
            foreach(var cargo in delivery.Items)
                if(cargo.Module.HasValue) cargo.Count=0;
        rocketSelected=save.rocketSelected;
        selectedForFlight=delivery.Number;
        foreach(var flight in save.flights)
            TrackOrbitalFlight(delivery.RestoreFlight(flight.mission,true),flight.rendezvous);
        for(int i=0;i<save.messages.Length;i++)
        {
            var message=save.messages[i];
            messageArchive.Add(new JournalMessage{kind=message.kind,sender=message.sender,message=message.body,
                title=message.title,day=message.stamped?message.day:-1d,
                category=!save.journalCategorized && IsLegacyGuidance(message.sender,message.body)?
                    JournalCategory.Guidance:message.category,
                unread=message.unread || save.reserveAlerts==null && i>=save.messages.Length-save.unread});
        }
        SyncMessageBadge();

        var restored=new List<BuildingInstance>();
        foreach(var building in save.buildings)
        {
            var def=catalogBuildings[building.kind];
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
            site.AssemblyEnergySpent=building.battery;
            placed.Add(site);
            restored.Add(site);
            AddPortCaps(site);
            AddIndustrySockets(site);
            ShowDepositsForMining(site);
        }
        foreach(var corridor in save.corridors)
        {
            var first=restored[corridor.first];
            var second=restored[corridor.second];
            InstallCorridor(catalogBuildings[BuildingKind.PressureCorridor],first,second,
                first.GetComponent<LunarBaseModule>().ConnectionPorts[corridor.start],
                second.GetComponent<LunarBaseModule>().ConnectionPorts[corridor.end],corridor.route);
        }
        foreach(var pipe in save.pipes??Array.Empty<SavedPipe>())
        {
            var root=new GameObject("Восстановленное промышленное соединение");
            root.transform.SetParent(transform,false);
            ConfigureLinkVisual(root,pipe.cargo);
            industry.Add(restored[pipe.first],restored[pipe.second],pipe.cargo,root,pipe.route);
        }
        industry.Restore(save.industry,restored);
        if(save.industry?.surveyed!=null)
            foreach(var deposit in save.industry.surveyed) RevealDeposit(deposit);
        TickOperations();
        foreach(var rover in save.rovers) operations.RestoreRover(rover,restored);
        foreach(var wreck in save.wrecks??Array.Empty<SavedWreck>()) operations.RestoreWreck(wreck);
        foreach(var rocket in save.rockets) operations.RestoreParkedRocket(rocket,restored);
        for(int i=0;i<save.workers.Length && i<personnel.Members.Length;i++)
        {
            var worker=save.workers[i];
            if(worker.arrival<0 || worker.lost && (!worker.hasPosition || worker.bodyUntil<=colonyDay)) continue;
            operations.RestoreWorker(personnel.Members[i],i,worker.position,
                worker.indoor && worker.room>=0 && worker.room<restored.Count?restored[worker.room]:null);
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
        for(int i=0;i<saved.positions.Length;i++)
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
        parkedExpeditions.Add((rocket.root,saved.manifest,saved.small,saved.pad>=0?buildings[saved.pad]:null));
    }
}
