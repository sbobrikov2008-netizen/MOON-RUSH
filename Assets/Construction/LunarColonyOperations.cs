using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed partial class LunarColonyOperations : MonoBehaviour
{
    sealed class Agent
    {
        public LunarVehicleModels.Model Model;
        public BuildingInstance FreightSource, FreightTarget;
        public float NextAirlockCheck;
        public bool RoverCommissioned, EmergencyReturn, HangarFull, HangarUnpowered;
        public float RoverProgressAt;
        public Vector3 RoverProgressPosition;
        public string DeliveryFlight;
        public double DeliveredDay=-1;
        public bool IndoorArrival, EnteringBase, LeavingBase, ExteriorDuty, RoverWorking, NeedsFirstDock, RoverParked;
        public int DockedAfterTrip, DockApproachRetries;
        public ColonyIndustry.Resource FreightKind;
        public double FreightAmount;
        public int FreightRetries;
        public BuildingInstance Room, Hangar, Airlock, WaitingHangar;
        public int ParkingSlot;
        public readonly Queue<Vector3> Route = new Queue<Vector3>();
        public float Next, Cycle, NextClearanceCheck;
        public int Trips;
        public bool HasWork, Docking, OnRamp, HasDestination, LeavingHangar;
        public Vector3 Destination;
        public float Speed, Turn, WorkTime, BestDistance, Gait, StepClock;
        public readonly Vector3[] FootPlant = new Vector3[2];
        public readonly bool[] FootPlanted = new bool[2];
        public int Task, Attempts, StalledLegs;
        public Transform Sample;
        public LunarDelivery.Passenger Passenger;
        public bool Disembarking;
        public ArrivalDuty Arrival;
        public bool CarryingSample;
        public Vector3 SampleSite;
        public int SampleApproach;
    }

    Terrain terrain;
    List<BuildingInstance> buildings;
    List<PressureCorridor> corridors;
    LunarVehicleModels models;
    Action collect;
    Action<Vector3> deliverSample;
    readonly Agent[] people=new Agent[3], suited=new Agent[3];
    Agent[] rovers=new Agent[8];
    int deliveredRovers;
    internal const int HangarCapacity=4;
    readonly Dictionary<BuildingInstance,List<PressureCorridor>> walkLinks=new();
    readonly Dictionary<BuildingInstance,(BuildingInstance previous,PressureCorridor corridor,bool forward)> walkParents=new();
    readonly Queue<BuildingInstance> walkQueue=new();
    readonly Vector3[] apronPoints=new Vector3[14];
    readonly List<Vector3> stepPoints=new(24);
    readonly List<Vector3> bestStepPoints=new(24);
    readonly List<PressureCorridor> knownCorridors=new List<PressureCorridor>();
    BuildingInstance home, launchPad, openedAirlock, fieldLanding;
    BuildingDefinition fieldDefinition;
    BuildingInstance removedPadAnchor;
    Transform transportDoor,transportRamp,transportStairs;
    internal bool StaffingEnabled, UseIndustrialObstacles;
    internal float SurveyStopSeconds=6f;
    internal Func<(BuildingInstance source,BuildingInstance target,ColonyIndustry.Resource cargo)> FindRoverFreight;
    internal Func<BuildingInstance,ColonyIndustry.Resource,double> LoadRoverFreight;
    internal Action<BuildingInstance,ColonyIndustry.Resource,double> UnloadRoverFreight;
    float closeAirlockAt;
    (Transform root, Transform exhaust, Light glow, Transform[] legs, Transform cabinHatch) rocket;
    internal int RoverLimit=2;
    internal int ActiveRovers { get; private set; }
    internal int ReadyRovers
    {
        get
        {
            int count=0;
            for(int i=0;i<deliveredRovers;i++)
                if(rovers[i].RoverWorking && !rovers[i].NeedsFirstDock) count++;
            return count;
        }
    }
    readonly List<(Transform root,string manifest,bool small,BuildingInstance pad)> parkedExpeditions=new List<(Transform,string,bool,BuildingInstance)>();
    (Transform root, Transform exhaust, Light glow, Transform[] legs, Transform cabinHatch) transportRocket;
    internal const float FieldFootprint=12f;
    internal bool OccupiesExpeditionSite(Vector3 point,float radius)
    {
        if(OccupiesWreck(point,radius)) return true;
        foreach(var parked in parkedExpeditions)
            if(parked.root!=null && Vector3.ProjectOnPlane(parked.root.position-point,Vector3.up).sqrMagnitude<
                (FieldFootprint+radius)*(FieldFootprint+radius)) return true;
        return launchPad!=null && (launchPad==fieldLanding || launchPad==removedPadAnchor) &&
            Vector3.ProjectOnPlane(launchPad.transform.position-point,Vector3.up).sqrMagnitude<(FieldFootprint+radius)*(FieldFootprint+radius);
    }
    internal BuildingInstance ReturnLaunchPad(Transform root)
    {
        var parked=parkedExpeditions.Find(entry=>entry.root==root);
        if(parked.root==null || parked.small || parked.pad==null || !parked.pad.HasPower ||
            !parked.pad.isActiveAndEnabled || !buildings.Contains(parked.pad) ||
            parked.manifest?.StartsWith("Starship",StringComparison.Ordinal)!=true) return null;
        return parked.pad;
    }

    internal bool IsParkedExpedition(Transform root)=>parkedExpeditions.Exists(entry=>entry.root==root);
    internal string ParkedExpeditionManifest(Transform root)=>parkedExpeditions.Find(entry=>entry.root==root).manifest;
    internal bool RemoveParkedExpedition(Transform root)
    {
        int index=parkedExpeditions.FindIndex(entry=>entry.root==root);
        if(index<0) return false;
        parkedExpeditions.RemoveAt(index);
        root.gameObject.SetActive(false);
        Destroy(root.gameObject);
        return true;
    }

    int planFrame=-1;
    const float RoverClearance=3.79f, PersonClearance=.39f;
    const float EvaCautiousSpeed=.57f, EvaTraverseSpeed=1.21f;
    static float RoverRampExit => CargoHangarRamp.Footprint.yMax+7f;
    readonly Collider[] movementHits=new Collider[48];
    static readonly float[] AlternativeTurns={0f,-24f,24f,-48f,48f,-72f,72f,-108f,108f};
    const float Descent=12f, HatchCloseSeconds=1.4f;

    internal void Initialize(Terrain surface,List<BuildingInstance> structures,List<PressureCorridor> connections,
        Func<string,Color,Material> materials,Action sample,LunarDelivery mission=null,Action<Vector3> depositSample=null)
    {
        terrain=surface;
        buildings=structures;
        corridors=connections;
        models=new LunarVehicleModels(materials);
        collect=sample;
        deliverSample=depositSample;
        earthMission=delivery=mission;
        deliveryMaterials=materials;
        if(delivery!=null) PrepareFlightEffects();
    }

    void Update()
    {
        if (terrain==null) return;
        TickRocket();
        TickCrashEffects();
        BuildingInstance habitat=Find(BuildingKind.Habitat);
        if (home!=habitat || TopologyChanged())
        {
            home=habitat;
            knownCorridors.Clear();
            knownCorridors.AddRange(corridors);
            RebuildWalkLinks();
            if(!StaffingEnabled)
                for(int i=0;i<people.Length;i++) ResetCrew(i);
        }
        // Surface searches share a frame budget. Alternate access between crew and rovers.
        bool roversFirst=StaffingEnabled && (Time.frameCount&1)==0;
        if(roversFirst) TickDeliveredRovers(true);
        TickArrivalDuties(!roversFirst);
        if (home!=null && !StaffingEnabled)
            for(int i=0;i<people.Length;i++) TickCrew(i);
        if(!StaffingEnabled)
        {
            BuildingInstance anchor=home??Find(BuildingKind.LandingPad)??Find(BuildingKind.CommandPost)??
                Find(BuildingKind.AirlockCapsule)??Find(BuildingKind.ScienceLab);
            if(anchor!=null)
                for(int i=0;i<suited.Length;i++) TickSurface(suited,i,anchor,false);
        }
        if(!roversFirst) TickDeliveredRovers(!StaffingEnabled);
        if(openedAirlock!=null && Time.time>=closeAirlockAt && CrewAirlockAvailable(openedAirlock,null))
        {
            if(openedAirlock.TryGetComponent(out LunarBaseModule module) && module.SurfaceDoorOpen)
                module.ToggleSurfaceDoor();
            openedAirlock=null;
        }
    }

    BuildingInstance Find(BuildingKind kind)
    {
        foreach(BuildingInstance building in buildings)
            if(building!=null && building.Kind==kind) return building;
        return null;
    }

    bool TopologyChanged()
    {
        if(knownCorridors.Count!=corridors.Count) return true;
        for(int i=0;i<corridors.Count;i++)
            if(knownCorridors[i]!=corridors[i]) return true;
        foreach(Agent person in people)
            if(person!=null && !buildings.Contains(person.Room)) return true;
        return false;
    }

    void RegisterDeliveredRover(Vector3 point,Quaternion rotation,string flight=null,double day=-1)
    {
        if(deliveredRovers==rovers.Length) Array.Resize(ref rovers,rovers.Length*2);
        var rover=new Agent { Model=models.Rover(transform), ParkingSlot=-1, DeliveryFlight=flight, DeliveredDay=day };
        rover.Model.Root.SetPositionAndRotation(point,rotation);
        rover.Model.Root.gameObject.name=$"VIPER-{deliveredRovers+1:00}";
        rover.Sample=models.Sample(rover.Model.Tool);
        rover.Sample.gameObject.SetActive(false);
        rovers[deliveredRovers++]=rover;
    }

    float nextHangarAssignment;
    int roverMovementCursor;
    readonly List<BuildingInstance> hangarCandidates=new();
    readonly Dictionary<BuildingInstance,int> hangarOccupancy=new();

    void TickDeliveredRovers(bool advanceCursor)
    {
        if(Time.time>=nextHangarAssignment)
        {
            nextHangarAssignment=Time.time+.5f;
            hangarCandidates.Clear();
            hangarOccupancy.Clear();
            foreach(var building in buildings)
                if(building!=null && building.Kind==BuildingKind.CargoHangar)
                {
                    hangarCandidates.Add(building);
                    hangarOccupancy[building]=0;
                }
            for(int i=0;i<deliveredRovers;i++)
            {
                var rover=rovers[i];
                if(rover.Hangar!=null && rover.ParkingSlot>=0 && hangarOccupancy.TryGetValue(rover.Hangar,out int used))
                    hangarOccupancy[rover.Hangar]=used | 1<<rover.ParkingSlot;
            }
            for(int i=0;i<deliveredRovers;i++)
            {
                var rover=rovers[i];
                if(rover.Hangar!=null && hangarOccupancy.ContainsKey(rover.Hangar)) continue;
                if(rover.ParkingSlot>=0)
                {
                    CancelRoverFreight(rover);
                    rover.Hangar=null;
                    rover.ParkingSlot=-1;
                    rover.Route.Clear();
                    rover.HasDestination=rover.Docking=rover.OnRamp=rover.LeavingHangar=rover.HasWork=rover.RoverParked=false;
                    rover.EmergencyReturn=false;
                    rover.HangarFull=false;
                }
                BuildingInstance selected=null;
                float closest=float.PositiveInfinity;
                int selectedSlot=-1;
                rover.HangarFull=false;
                rover.HangarUnpowered=false;
                rover.WaitingHangar=null;
                float fullDistance=float.PositiveInfinity;
                foreach(var hangar in hangarCandidates)
                {
                    if(!hangar.HasPower && !rover.RoverCommissioned)
                    {
                        rover.HangarUnpowered=true;
                        continue;
                    }
                    int used=hangarOccupancy[hangar];
                    int slot=0;
                    while(slot<HangarCapacity && (used&(1<<slot))!=0) slot++;
                    if(slot==HangarCapacity)
                    {
                        rover.HangarFull=true;
                        float waitDistance=(hangar.transform.position-rover.Model.Root.position).sqrMagnitude;
                        if(waitDistance<fullDistance)
                        {
                            fullDistance=waitDistance;
                            rover.WaitingHangar=hangar;
                        }
                        continue;
                    }
                    float distance=(hangar.transform.position-rover.Model.Root.position).sqrMagnitude;
                    if(distance>=closest) continue;
                    selected=hangar;
                    selectedSlot=slot;
                    closest=distance;
                }
                if(selected!=null)
                {
                    rover.Hangar=selected;
                    rover.ParkingSlot=selectedSlot;
                    hangarOccupancy[selected]|=1<<selectedSlot;
                    rover.NeedsFirstDock=!rover.RoverCommissioned;
                    rover.EmergencyReturn=rover.RoverCommissioned;
                    rover.Route.Clear();
                    rover.HasDestination=false;
                    rover.HangarFull=false;
                    rover.WaitingHangar=null;
                }
            }
        }
        ActiveRovers=0;
        for(int i=0;i<deliveredRovers;i++)
        {
            var rover=rovers[i];
            bool powered=rover.Hangar!=null && rover.Hangar.HasPower;
            bool available=powered && ActiveRovers<RoverLimit;
            rover.RoverWorking=available;
            if(available) ActiveRovers++;
        }
        if(deliveredRovers==0) return;
        if(advanceCursor) roverMovementCursor=(roverMovementCursor+1)%deliveredRovers;
        for(int visited=0;visited<deliveredRovers;visited++)
        {
            int i=(roverMovementCursor+visited)%deliveredRovers;
            var rover=rovers[i];
            bool powered=rover.Hangar!=null && rover.Hangar.HasPower;
            bool available=rover.RoverWorking;
            if(rover.Hangar!=null && rover.RoverCommissioned && !available && !rover.RoverParked && !rover.EmergencyReturn)
            {
                CancelRoverFreight(rover);
                rover.EmergencyReturn=true;
                rover.CarryingSample=false;
                rover.HasWork=false;
                rover.HasDestination=false;
                if(!rover.OnRamp) rover.Route.Clear();
                rover.Next=Time.time;
            }
            bool docking=rover.NeedsFirstDock || rover.Docking || !rover.RoverParked &&
                (rover.Task==4 || rover.Trips>rover.DockedAfterTrip);
            if(rover.Hangar!=null && (powered && (rover.RoverWorking || docking) ||
                rover.EmergencyReturn && !rover.RoverParked))
            {
                TickSurface(rovers,i,rover.Hangar,true);
            }
            else if(rover.RoverCommissioned && rover.WaitingHangar!=null)
                ApproachHangarWaitingArea(rover,i);
            else
            {
                rover.Speed=0;
                Animate(rover,0f,true,true);
            }
        }
    }

    void ApproachHangarWaitingArea(Agent rover,int index)
    {
        if(rover.Route.Count>0)
        {
            Step(rover,3.8f,true,true);
            return;
        }
        rover.Speed=0;
        Animate(rover,0f,true,true);
        if(Time.time<rover.Next || planFrame==Time.frameCount) return;
        float side=index%2==0?-1f:1f;
        Vector3 target=Grounded(Local(rover.WaitingHangar,side*(36f+index%4*4f),0f,RoverRampExit+14f));
        if((target-rover.Model.Root.position).sqrMagnitude<16f) return;
        planFrame=Time.frameCount;
        rover.Next=Time.time+(FindStep(rover,target,true)?.3f:4f);
    }

    void ResetCrew(int index)
    {
        Agent person=people[index];
        if(home==null)
        {
            if(person!=null) person.Model.Root.gameObject.SetActive(false);
            return;
        }
        if(person==null) people[index]=person=new Agent{Model=models.Person(transform,false,index)};
        person.Model.Root.gameObject.SetActive(true);
        person.Room=home;
        person.Route.Clear();
        person.HasWork=false;
        person.Next=Time.time+index*2.5f;
        person.Model.Root.position=Local(home,2.28f+index*1.02f,1.47f,7.72f);
    }

    void TickCrew(int index)
    {
        Agent agent=people[index];
        if(agent.Route.Count>0)
        {
            Step(agent,1.35f,false,false);
            if (agent.Route.Count==0) agent.Next=Time.time+9f;
            return;
        }
        agent.HasWork=agent.HasWork && agent.Room!=null && agent.Room.HasPower;
        Animate(agent,0f,false,false);
        if(Time.time<agent.Next) return;
        agent.HasWork=false;
        agent.Trips++;
        BuildingKind workplace=index==0?BuildingKind.ScienceLab:index==1?BuildingKind.Greenhouse:BuildingKind.DockingNode;
        var path=FindWorkRoute(agent.Room,agent.Trips%4==0?BuildingKind.Habitat:workplace);
        if(path.Count==0 && agent.Room==home) path=FindWorkRoute(agent.Room,BuildingKind.DockingNode);
        if(path.Count==0 && agent.Room!=home) path=FindWorkRoute(agent.Room,BuildingKind.Habitat);
        if(path.Count==0)
        {
            if(agent.Room!=home || !PatrolConnectedCorridor(agent,index))
                agent.Route.Enqueue(Local(agent.Room,2.28f+index*1.02f,1.47f,agent.Trips%2==0?6.2f:8.1f));
            agent.Next=Time.time+3.5f;
            return;
        }
        FollowInteriorRoute(agent,path,index);
        agent.HasWork=agent.Room.Kind==BuildingKind.ScienceLab || agent.Room.Kind==BuildingKind.Greenhouse;
        agent.Task=agent.Room.Kind==BuildingKind.Greenhouse?2:1;
        agent.Next=Time.time+agent.Route.Count*.35f+15f;
    }

    void FollowInteriorRoute(Agent agent,List<(PressureCorridor corridor,bool forward)> path,int index)
    {
        foreach(var leg in path)
        {
            Transform start=leg.forward?leg.corridor.StartPort:leg.corridor.EndPort;
            Transform end=leg.forward?leg.corridor.EndPort:leg.corridor.StartPort;
            BuildingInstance target=leg.forward?leg.corridor.Second:leg.corridor.First;
            AddInterior(agent,agent.Room,start,true,index);
            var line=leg.corridor.Centerline;
            for(int i=0;i<line.Count;i++)
            {
                int j=leg.forward?i:line.Count-i-1;
                int lane=agent.Passenger?.Person!=null?(leg.forward?2:0):index;
                agent.Route.Enqueue(CorridorLane(line[j],lane));
            }
            AddInterior(agent,target,end,false,index);
            agent.Room=target;
        }

    }

    bool PatrolConnectedCorridor(Agent agent, int index)
    {
        foreach(PressureCorridor corridor in corridors)
        {
            bool forward=corridor.First==home;
            if(!forward && corridor.Second!=home) continue;
            Transform port=forward?corridor.StartPort:corridor.EndPort;
            if(!Walkable(home,port)) continue;
            var line=corridor.Centerline;
            if (line.Count < 2) continue;
            AddInterior(agent,home,port,true,index);
            int last=0;
            float distance=0f;
            for(int i=0;i<line.Count;i++)
            {
                Vector3 point=At(i);
                if(i>0) distance+=Vector3.Distance(point,At(i-1));
                if(distance>7f && i>1) break;
                agent.Route.Enqueue(point);
                last=i;
            }
            for(int i=last-1;i>=0;i--) agent.Route.Enqueue(At(i));
            AddInterior(agent,home,port,false,index);
            return true;
            Vector3 At(int i) => CorridorLane(line[forward?i:line.Count-1-i],index);
        }
        return false;
    }

    void RebuildWalkLinks()
    {
        walkLinks.Clear();
        foreach(var corridor in corridors)
        {
            if(corridor==null) continue;
            Add(corridor.First,corridor);
            Add(corridor.Second,corridor);
        }

        void Add(BuildingInstance room,PressureCorridor corridor)
        {
            if(room==null) return;
            if(!walkLinks.TryGetValue(room,out var links)) walkLinks.Add(room,links=new List<PressureCorridor>());
            links.Add(corridor);
        }
    }

    List<(PressureCorridor corridor,bool forward)> FindWorkRoute(BuildingInstance start,BuildingKind goal,BuildingInstance destination=null)
    {
        var result=new List<(PressureCorridor corridor,bool forward)>();
        if(start==null || start.Kind==goal && (destination==null || start==destination)) return result;
        walkParents.Clear();
        walkQueue.Clear();
        walkParents.Add(start,default);
        walkQueue.Enqueue(start);
        while(walkQueue.Count>0)
        {
            BuildingInstance room=walkQueue.Dequeue();
            if(room.Kind==goal && (destination==null || room==destination) && ((goal!=BuildingKind.ScienceLab && goal!=BuildingKind.Greenhouse) || room.HasPower))
            {
                while(room!=start)
                {
                    var link=walkParents[room];
                    result.Add((link.corridor,link.forward));
                    room=link.previous;
                }
                result.Reverse();
                return result;
            }
            if(!walkLinks.TryGetValue(room,out var neighbors)) continue;
            foreach(PressureCorridor corridor in neighbors)
            {
                if(corridor==null || !PressureNetwork.IsConnected(corridor)) continue;
                bool forward=corridor.First==room;
                if(!forward && corridor.Second!=room) continue;
                BuildingInstance other=forward?corridor.Second:corridor.First;
                Transform entrance=forward?corridor.StartPort:corridor.EndPort;
                Transform exit=forward?corridor.EndPort:corridor.StartPort;
                if(!Walkable(room,entrance) || !Walkable(other,exit) || walkParents.ContainsKey(other)) continue;
                walkParents.Add(other,(room,corridor,forward));
                walkQueue.Enqueue(other);
            }
        }
        return result;
    }

    static bool Walkable(BuildingInstance room,Transform port)
    {
        if(room==null || port==null) return false;
        switch(room.Kind)
        {
            case BuildingKind.DockingNode:
            case BuildingKind.AirlockCapsule:
            case BuildingKind.ScienceLab:
            case BuildingKind.CommandPost:
            case BuildingKind.WaterStation:
            case BuildingKind.OxygenStation:
            case BuildingKind.MaterialsStation:
            case BuildingKind.Refinery:
            case BuildingKind.FuelWorks: return true;
            case BuildingKind.Habitat:
            case BuildingKind.Greenhouse: return true;
            default: return false;
        }
    }

    void AddInterior(Agent agent,BuildingInstance room,Transform port,bool leaving,int index)
    {
        var points=new List<Vector3>();
        bool rear=room.transform.InverseTransformPoint(port.position).z<0f;
        switch(room.Kind)
        {
            case BuildingKind.Habitat:
                points.Add(Local(room,2.28f+index*1.02f,1.47f,7.72f));
                if(rear)
                {
                    points.Add(Local(room,-3.38f,1.47f,7.2f));
                    points.Add(Local(room,-3.38f,1.47f,-7.07f));
                    points.Add(Local(room,0f,1.47f,-8.59f));
                }
                else
                {
                    points.Add(Local(room,0f,1.47f,9.1f));
                    points.Add(Local(room,0f,.83f,11.3f));
                }
                break;
            case BuildingKind.ScienceLab:
                points.Add(Local(room,index==0?-4.42f:4.42f,.65f,-1.38f));
                points.Add(Local(room,0f,.65f,0f));
                break;
            case BuildingKind.Greenhouse:
                points.Add(Local(room,index==0?-.75f:.75f,.73f,4.3f));
                points.Add(Local(room,0f,.73f,rear?-8.7f:8.7f));
                break;
            default:
                points.Add(Local(room,index==0?-.48f:.48f,.62f,0f));
                break;
        }
        if(!leaving) points.Reverse();
        foreach(Vector3 point in points) agent.Route.Enqueue(point);
    }

    static Vector3 CorridorLane((Vector3 point,Vector3 axis) section,int index) =>
        section.point+Vector3.up*PressureCorridor.Floor+
        Vector3.Cross(Vector3.up,section.axis)*((index-1)*.80f);

    void TickSurface(Agent[] group,int index,BuildingInstance anchor,bool rover)
    {
        Agent agent=group[index];
        if(agent==null)
        {
            if(rover) return;
            BuildingInstance airlock=Find(BuildingKind.AirlockCapsule);
            if(airlock!=null && TryExitAirlock(airlock,index,out Vector3 spawn))
            {
                agent=group[index]=new Agent{Model=models.Person(transform,true,index),Airlock=airlock};
                agent.Model.Root.position=spawn;
                for(int i=1;i<=8;i++) agent.Route.Enqueue(AirlockStep(airlock,index,i));
                agent.OnRamp=true;
                return;
            }
            for(int i=0;i<12;i++)
            {
                Quaternion turn=Quaternion.Euler(0f,index*91f+i*30f,0);
                Vector3 candidate=Grounded(anchor.transform.position+turn*Vector3.forward*(anchor.Definition.footprintRadius+7f));
                if(!IsOutsideClear(candidate,turn*Vector3.forward,false,null) || OccupiedSpawn(candidate)) continue;
                agent=group[index]=new Agent{Model=models.Person(transform,true,index)};
                agent.Model.Root.position=candidate;
                break;
            }
            if(agent==null) return;
        }
        if(agent.OnRamp && !rover && agent.Airlock==null)
        {
            agent.OnRamp=false;
            agent.Route.Clear();
            agent.Model.Root.position=Grounded(agent.Model.Root.position);
        }
        if(agent.Route.Count>0)
        {
            if (Time.time >= agent.NextClearanceCheck)
            {
                agent.NextClearanceCheck = Time.time + .14f;
                Vector3 next=agent.Route.Peek();
                Vector3 heading=PressureCorridor.Horizontal(next-agent.Model.Root.position);
                BuildingInstance rampOwner=agent.OnRamp?(rover?agent.Hangar:agent.Airlock):null;
                if(rover && !agent.OnRamp && agent.Hangar!=null && InHangarApron(agent.Hangar,next))
                    rampOwner=agent.Hangar;
                if (!IsOutsideClear(next,heading,rover,rampOwner))
                {
                    if(!agent.OnRamp)
                    {
                        if(rover && agent.Hangar!=null && InHangarApron(agent.Hangar,agent.Model.Root.position))
                            agent.LeavingHangar=true;
                        agent.Route.Clear();
                    }
                    agent.Speed=0f;
                    agent.Next=Time.time+.58f+index*.34f;
                    return;
                }
            }
            Step(agent,rover?4.65f:agent.OnRamp?.74f:agent.Task==1?EvaCautiousSpeed:EvaTraverseSpeed,true,rover);
            if(rover && !agent.OnRamp)
            {
                if((agent.Model.Root.position-agent.RoverProgressPosition).sqrMagnitude>.16f || agent.RoverProgressAt<=0f)
                {
                    agent.RoverProgressPosition=agent.Model.Root.position;
                    agent.RoverProgressAt=Time.time;
                }
                else if(Time.time-agent.RoverProgressAt>4f && agent.Route.Count>0)
                {
                    agent.Route.Clear();
                    agent.HasDestination=false;
                    if(agent.Task==4) agent.DockApproachRetries++; else agent.Trips++;
                    agent.RoverProgressAt=0f;
                    agent.Next=Time.time+.35f;
                    return;
                }
            }
            if(agent.Route.Count==0)
            {
                agent.OnRamp=false;
                if(rover && agent.Docking)
                {
                    Vector2 bay=ParkingPoint(agent.ParkingSlot);
                    Vector3 stall=Local(agent.Hangar,bay.x,CargoHangarRamp.Deck,bay.y);
                    if((agent.Model.Root.position-stall).sqrMagnitude>.16f)
                    {
                        BuildRampRoute(agent,agent.Hangar,true);
                        return;
                    }
                    agent.Docking=false;
                    agent.NeedsFirstDock=false;
                    agent.RoverCommissioned=true;
                    agent.EmergencyReturn=false;
                    agent.RoverParked=true;
                    agent.DockedAfterTrip=agent.Trips;
                    agent.DockApproachRetries=0;
                    agent.Next=Time.time+7f;
                }
                else agent.Next=Time.time+.14f;
            }
            return;
        }

        agent.Speed=Mathf.MoveTowards(agent.Speed,0f,Time.deltaTime*3.8f);
        Animate(agent,0f,true,rover);
        if(Time.time<agent.Next || planFrame==Time.frameCount) return;
        if(agent.HasWork)
        {
            if(agent.Task==0)
            {
                agent.SampleSite=agent.Model.Root.position;
                if(deliverSample==null) collect?.Invoke();
                agent.CarryingSample=deliverSample!=null;
                agent.SampleApproach=0;
                agent.HasDestination=false;
            }
            agent.HasWork=false;
        }
        if(agent.LeavingHangar)
        {
            planFrame=Time.frameCount;
            if(TryClearHangarApron(agent,index)) agent.LeavingHangar=false;
            else agent.Next=Time.time+.55f;
            return;
        }
        if(rover && agent.RoverParked)
        {
            if(!agent.RoverWorking || !RampAvailable(agent.Hangar,agent)) return;
            planFrame=Time.frameCount;
            agent.Task=(agent.Trips+index)%3;
            Vector3 destination=SurveyDestination(agent,anchor,index,true);
            Vector3 approach=Grounded(Local(anchor,0f,0f,RoverRampExit+5f));
            var job=agent.Trips%3==2 && FindRoverFreight!=null?FindRoverFreight():default;
            if(job.target!=null)
                (agent.FreightSource,agent.FreightTarget,agent.FreightKind)=job;
            else if((destination-approach).sqrMagnitude<100f ||
                !IsOutsideClear(destination,PressureCorridor.Horizontal(destination-approach),true,null))
            {
                agent.Next=Time.time+5f;
                agent.Attempts++;
                return;
            }
            else
            {
                agent.Destination=destination;
                agent.HasDestination=true;
                agent.Attempts=agent.StalledLegs=0;
                agent.BestDistance=Vector3.Distance(approach,destination);
            }
            agent.RoverParked=false;
            agent.LeavingHangar=true;
            BuildRampRoute(agent,agent.Hangar,false);
            return;
        }

        Vector3 current=agent.Model.Root.position;
        if(agent.CarryingSample && RouteSampleDelivery(agent,index,rover)) return;
        if(rover && !agent.EmergencyReturn && !agent.NeedsFirstDock && agent.Trips==agent.DockedAfterTrip && RouteRoverFreight(agent)) return;
        if(!rover && agent.Trips>=2 && !agent.CarryingSample)
        {
            BuildingInstance airlock=Find(BuildingKind.AirlockCapsule);
            if(airlock!=null && airlock!=agent.Airlock && !agent.HasDestination)
            {
                Vector3 entrance=Grounded(Local(airlock,(index-1)*.83f,0f,8.5f));
                agent.Destination=entrance;
                agent.BestDistance=Vector3.Distance(current,entrance);
                agent.StalledLegs=0;
                agent.HasDestination=true;
                agent.Task=3;
            }
            if(airlock!=null && agent.Task==3 && Vector3.Distance(current,agent.Destination)<1.4f &&
                TryExitAirlock(airlock,index,out Vector3 inside))
            {
                agent.Airlock=airlock;
                agent.HasDestination=false;
                agent.OnRamp=true;
                for(int i=8;i>=0;i--) agent.Route.Enqueue(AirlockStep(airlock,index,i));
                agent.Route.Enqueue(inside);
                for(int i=1;i<=8;i++) agent.Route.Enqueue(AirlockStep(airlock,index,i));
                agent.Route.Enqueue(agent.Destination);
                closeAirlockAt=Time.time+15f;
                return;
            }
        }
        if(rover && agent.Task==4 && agent.HasDestination && Vector3.Distance(current,agent.Destination)<1.65f)
        {
            if(!RampAvailable(agent.Hangar,agent))
            {
                agent.Next=Time.time+.5f+index*.15f;
                return;
            }
            agent.HasDestination=false;
            agent.Docking=true;
            BuildRampRoute(agent,agent.Hangar,true);
            return;
        }
        if(agent.HasDestination && Vector3.Distance(current,agent.Destination)<(rover?3.4f:1.45f) && agent.Task<3)
        {
            agent.HasDestination=false;
            agent.Trips++;
            agent.HasWork=true;
            agent.WorkTime=Time.time;
            agent.Next=Time.time+(rover?SurveyStopSeconds:4.1f);
            return;
        }
        if(!agent.HasDestination)
        {
            if(rover && (agent.EmergencyReturn || agent.NeedsFirstDock || agent.Trips>agent.DockedAfterTrip))
            {
                agent.Task=4;
                float approachSide=(agent.ParkingSlot+agent.DockApproachRetries)%2==0?-12f:12f;
                float approachDepth=RoverRampExit+5f+agent.ParkingSlot/2*12f+agent.DockApproachRetries%3*3f;
                agent.Destination=Grounded(Local(agent.Hangar,approachSide,0f,approachDepth));
            }
            else
            {
                agent.Task=agent.Trips==0?0:(agent.Trips+index)%(!rover && index==1?2:3);
                agent.Destination=SurveyDestination(agent,anchor,index,rover);
            }
            agent.HasDestination=true;
            agent.Attempts=0;
            agent.StalledLegs=0;
            agent.BestDistance=Vector3.Distance(current,agent.Destination);
        }
        float remaining=Vector3.Distance(current,agent.Destination);
        if(remaining<agent.BestDistance-1.1f)
        {
            agent.BestDistance=remaining;
            agent.StalledLegs=0;
        }
        else if(++agent.StalledLegs>8)
        {
            agent.HasDestination=false;
            if(rover && agent.Task==4) agent.DockApproachRetries++;
            else agent.Trips++;
            agent.Next=Time.time+.45f;
            return;
        }
        planFrame=Time.frameCount;
        if(FindStep(agent,agent.Destination,rover))
        {
            agent.Attempts=0;
            return;
        }
        agent.Next=Time.time+.45f+index*.21f;
        if(++agent.Attempts>=5)
        {
            agent.HasDestination=false;
            if(rover && agent.Task==4) agent.DockApproachRetries++;
            else agent.Trips++;
        }
    }

    bool OccupiedSpawn(Vector3 point)
    {
        return Near(suited,PersonClearance*2f) || Near(rovers,RoverClearance+PersonClearance+2f);

        bool Near(Agent[] group,float clearance)
        {
            foreach(var actor in group)
                if(actor!=null && (actor.Model.Root.position-point).sqrMagnitude<clearance*clearance)
                    return true;
            return false;
        }
    }

    Vector3 SurveyDestination(Agent agent, BuildingInstance anchor,int index,bool rover)
    {
        Vector3 current=agent.Model.Root.position;
        if(agent.Task==1)
        {
            // Approach rotating choices of equipment from its service side.
            int available=0;
            foreach(BuildingInstance building in buildings)
                if(building!=null && building!=anchor && building.Kind!=BuildingKind.PressureCorridor) available++;
            int skip=available>0?(agent.Trips/3+index)%available:0;
            foreach(BuildingInstance building in buildings)
            {
                if(building==null || building==anchor || building.Kind==BuildingKind.PressureCorridor) continue;
                if(skip-->0) continue;
                Vector3 direction=PressureCorridor.Horizontal(current-building.transform.position);
                return Grounded(building.transform.position+direction*(building.Definition.footprintRadius+(rover?4f:2f)));
            }
        }
        Vector3 origin=terrain.transform.position, size=terrain.terrainData.size;
        int sector=agent.Trips*7+index*13+(rover?9+agent.Attempts*7:3);
        // Low-discrepancy sampling gives different sectors and distances, including crater floors.
        float x=Mathf.Repeat(.23f+sector*.61803399f,1f);
        float z=Mathf.Repeat(.61f+sector*.41421356f,1f);
        Vector3 region=origin+new Vector3(Mathf.Lerp(25f,size.x-25f,x),0f,Mathf.Lerp(25f,size.z-25f,z));
        if(agent.Task==0)
        {
            Vector3 preferred=FindSamplePatch(agent,index,rover);
            if((preferred-current).sqrMagnitude>.2f) return preferred;
            agent.Task=2;
        }
        return Grounded(region);
    }

    Vector3 FindSamplePatch(Agent agent,int index,bool rover)
    {
        Vector3 start=agent.Model.Root.position;
        Vector3 origin=terrain.transform.position, size=terrain.terrainData.size;
        Vector3 fallback=start;
        for(int i=0;i<14;i++)
        {
            float yaw=index*117f+agent.Trips*137.5f+i*51.4f;
            Vector3 axis=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            Vector3 point=Grounded(start+axis*(9f+(i%5)*3.5f));
            float u=(point.x-origin.x)/size.x, v=(point.z-origin.z)/size.z;
            if(u<.025f || v<.025f || u>.975f || v>.975f || terrain.terrainData.GetSteepness(u,v)>15f ||
                !IsOutsideClear(point,axis,rover,null)) continue;
            fallback=point;
            if(IsOutsideClear(Grounded(Vector3.Lerp(start,point,.55f)),axis,rover,null)) return point;
        }
        return fallback;
    }

    bool RouteSampleDelivery(Agent agent,int index,bool rover)
    {
        BuildingInstance station=Find(BuildingKind.ScienceLab) ?? Find(BuildingKind.ResearchModule);
        if(station==null) station=Find(BuildingKind.LandingPad);
        if(station==null)
        {
            agent.Next=Time.time+1f;
            return true;
        }
        Vector3 at=agent.Model.Root.position;
        if(!agent.HasDestination || agent.Task!=5)
        {
            Vector3 direction=PressureCorridor.Horizontal(at-station.transform.position);
            if(direction==Vector3.zero) direction=station.transform.forward;
            for(int i=0;i<8;i++)
            {
                float side=(i+agent.SampleApproach)*45f;
                Vector3 axis=Quaternion.Euler(0,side,0)*direction;
                Vector3 intake=Grounded(station.transform.position+axis*(station.Definition.footprintRadius+(rover?7f:3f)));
                if(!IsOutsideClear(intake,-axis,rover,null)) continue;
                agent.Task=5;
                agent.Destination=intake;
                agent.HasDestination=true;
                agent.Attempts=0;
                break;
            }
        }
        if(agent.Task!=5 || !agent.HasDestination)
        {
            agent.SampleApproach++;
            agent.Next=Time.time+.75f;
            return true;
        }
        if(Vector3.Distance(at,agent.Destination)<(rover?2.7f:1.35f))
        {
            if(deliverSample!=null) deliverSample(agent.SampleSite);
            else collect?.Invoke();
            agent.CarryingSample=false;
            agent.HasDestination=false;
            agent.Next=Time.time+1.15f;
            return true;
        }
        planFrame=Time.frameCount;
        if(!FindStep(agent,agent.Destination,rover) || ++agent.Attempts>35)
        {
            agent.SampleApproach++;
            agent.HasDestination=false;
            agent.Next=Time.time+.45f+index*.12f;
        }
        return true;
    }

    bool RouteRoverFreight(Agent agent)
    {
        if(agent.FreightTarget==null && agent.FreightSource==null && !agent.HasDestination && agent.Trips%3==2)
        {
            if(FindRoverFreight==null) return false;
            var job=FindRoverFreight();
            if(job.target==null) return false;
            (agent.FreightSource,agent.FreightTarget,agent.FreightKind)=job;
        }
        if(agent.FreightTarget==null || agent.FreightSource==null)
        {
            CancelRoverFreight(agent);
            return false;
        }

        var stop=agent.FreightAmount>0?agent.FreightTarget:agent.FreightSource;
        Vector3 point=agent.Model.Root.position;
        if(!agent.HasDestination)
        {
            Vector3 entry=PressureCorridor.Horizontal(point-stop.transform.position);
            if(entry==Vector3.zero) entry=stop.transform.forward;
            for(int side=0;side<8;side++)
            {
                Vector3 axis=Quaternion.Euler(0,side*45f,0)*entry;
                Vector3 position=Grounded(stop.transform.position+axis*(stop.Definition.footprintRadius+5f));
                if(!IsOutsideClear(position,-axis,true,null)) continue;
                agent.Destination=position;
                agent.HasDestination=true;
                break;
            }
        }
        if(agent.HasDestination && Vector3.Distance(point,agent.Destination)<2.2f)
        {
            agent.HasDestination=false;
            agent.FreightRetries=0;
            if(agent.FreightAmount>0)
            {
                UnloadRoverFreight?.Invoke(agent.FreightTarget,agent.FreightKind,agent.FreightAmount);
                agent.FreightAmount=0;
                CancelRoverFreight(agent);
                agent.Trips++;
            }
            else if((agent.FreightAmount=LoadRoverFreight?.Invoke(agent.FreightSource,agent.FreightKind)??0)<=0)
            {
                CancelRoverFreight(agent);
                agent.Trips++;
            }
            agent.Next=Time.time+1.4f;
            return true;
        }
        planFrame=Time.frameCount;
        if(++agent.FreightRetries>32 || !agent.HasDestination)
        {
            CancelRoverFreight(agent);
            agent.Trips++;
            return false;
        }
        if(!FindStep(agent,agent.Destination,true)) agent.Next=Time.time+.55f;
        return true;
    }

    void CancelRoverFreight(Agent agent)
    {
        if(agent.FreightSource==null && agent.FreightTarget==null && agent.FreightAmount<=0) return;
        if(agent.FreightAmount>0)
        {
            var terminal=agent.FreightSource!=null?agent.FreightSource:agent.FreightTarget;
            if(terminal!=null) UnloadRoverFreight?.Invoke(terminal,agent.FreightKind,agent.FreightAmount);
        }
        agent.FreightAmount=0;
        agent.FreightSource=agent.FreightTarget=null;
        agent.FreightRetries=0;
        agent.HasDestination=false;
    }

    Vector3 AirlockStep(BuildingInstance airlock,int index,int step)
    {
        float z=4.1f+step*.53f;
        Vector3 point=Local(airlock,(index-1)*.83f,Mathf.Max(.02f,.62f-(z-5.5f)*.25f),z);
        point.y=Mathf.Max(point.y,Ground(point));
        return point;
    }

    bool TryExitAirlock(BuildingInstance airlock,int index,out Vector3 inside)
    {
        inside=Local(airlock,(index-1)*.83f,.62f,4.1f);
        if(!airlock.TryGetComponent(out LunarBaseModule module) || module.SurfaceDoor==null) return false;
        if(!module.SurfaceDoorOpen)
        {
            module.ToggleSurfaceDoor();
            openedAirlock=airlock;
        }
        if(openedAirlock==airlock) closeAirlockAt=Time.time+9f;
        return true;
    }

    bool RampAvailable(BuildingInstance hangar,Agent applicant)
    {
        foreach(Agent rover in rovers)
            if(rover!=null && rover!=applicant && rover.Hangar==hangar &&
                (rover.OnRamp || rover.Docking || rover.LeavingHangar ||
                    !rover.RoverParked && rover.Route.Count>0 && InHangarApron(hangar,rover.Model.Root.position))) return false;
        return true;
    }

    void BuildRampRoute(Agent agent,BuildingInstance hangar,bool entering)
    {
        agent.OnRamp=true;
        var ramp=hangar.GetComponentInChildren<CargoHangarRamp>();
        float deck=ParkingPoint(agent.ParkingSlot).y;
        float mouth=CargoHangarRamp.Footprint.yMax;
        if(entering)
        {
            Vector3 local=hangar.transform.InverseTransformPoint(agent.Model.Root.position);
            agent.Route.Enqueue(Grounded(Local(hangar,local.x*.5f,0f,RoverRampExit)));
        }
        if(!entering) agent.Route.Enqueue(Local(hangar,0,CargoHangarRamp.Deck,ParkingPoint(agent.ParkingSlot).y));
        for(int i=0;i<=32;i++)
        {
            float z=Mathf.Lerp(deck,mouth,(entering?32-i:i)/32f);
            float y=ramp!=null && z>=CargoHangarRamp.Footprint.yMin?ramp.CenterHeight(z):CargoHangarRamp.Deck;
            agent.Route.Enqueue(Local(hangar,0f,y,z));
        }
        if(entering)
        {
            Vector2 bay=ParkingPoint(agent.ParkingSlot);
            agent.Route.Enqueue(Local(hangar,bay.x,CargoHangarRamp.Deck,bay.y));
        }
    }

    internal static Vector2 ParkingPoint(int slot) =>
        new Vector2(slot%2==0?-14.4f:14.4f,slot/2==0?-8f:9f);

    bool TryClearHangarApron(Agent agent,int index)
    {
        BuildingInstance hangar=agent.Hangar;
        Vector3 start=agent.Model.Root.position;
        // Stay near the ramp centre first, then try either side of the apron.
        for(int attempt=0;attempt<5;attempt++)
        {
            float offset=attempt==0?0f:((attempt+1)/2)*4f*(attempt%2==0?-1f:1f)*(index%2==0?1f:-1f);
            Vector3 end=Grounded(Local(hangar,offset,0f,RoverRampExit+5f));
            const int steps=14;
            var path=apronPoints;
            Vector3 previous=start;
            bool clear=true;
            for(int step=0;step<steps;step++)
            {
                float t=(step+1f)/steps;
                Vector3 point=Grounded(Vector3.Lerp(start,end,t)+hangar.transform.right*(offset*(t*t-t)));
                Vector3 axis=PressureCorridor.Horizontal(point-previous);
                if(Mathf.Abs(point.y-previous.y)>.52f || !IsOutsideClear(point,axis,true,hangar) ||
                    !CanAdvance(agent,previous,point,true,true))
                {
                    clear=false;
                    break;
                }
                path[step]=point;
                previous=point;
            }
            if(!clear) continue;
            foreach(var point in path) agent.Route.Enqueue(point);
            return true;
        }
        return false;
    }

    static bool InHangarApron(BuildingInstance hangar,Vector3 point)
    {
        Vector3 local=hangar.transform.InverseTransformPoint(point);
        return Mathf.Abs(local.x)<CargoHangarRamp.Footprint.xMax+4f &&
            local.z>=CargoHangarRamp.Footprint.yMax-.12f && local.z<RoverRampExit+4f;
    }

    bool FindStep(Agent agent,Vector3 target,bool rover)
    {
        Vector3 start=agent.Model.Root.position;
        Vector3 direction=target-start;
        direction.y=0f;
        if(direction.sqrMagnitude<.3f) return false;
        var points=stepPoints;
        var bestIncomplete=bestStepPoints;
        bestIncomplete.Clear();
        float bestRemaining=float.PositiveInfinity;
        Vector3 facing=PressureCorridor.Horizontal(agent.Model.Root.forward);
        float beforeDistance=direction.magnitude;
        int checks=0;
        foreach(float turn in AlternativeTurns)
        {
            Vector3 aim=Quaternion.Euler(0f,turn,0f)*Vector3.ClampMagnitude(direction,rover?15f:12f);
            int sections=Mathf.CeilToInt(aim.magnitude/(rover?.91f:.68f));
            points.Clear();
            Vector3 before=start;
            for(int i=1;i<=sections;i++)
            {
                if(++checks>108) break;
                float t=i/(float)sections;
                Vector3 step=aim*t;
                if(rover && Vector3.Dot(facing,aim)>0f)
                    step+=facing*(Mathf.Sin(t*Mathf.PI)*Mathf.Min(2.8f,aim.magnitude*.27f));
                Vector3 next=Grounded(start+step);
                Vector3 axis=PressureCorridor.Horizontal(next-before);
                if(Mathf.Abs(next.y-before.y)>(rover?.34f:.40f) || !IsOutsideClear(next,axis,rover,null) ||
                    !CanAdvance(agent,before,next,rover,true)) break;
                points.Add(next);
                before=next;
            }
            float remaining=Vector3.Distance(before,target);
            if(turn!=0f && remaining>beforeDistance+2.2f) continue;
            if(points.Count==sections)
            {
                foreach(Vector3 point in points) agent.Route.Enqueue(point);
                return true;
            }
            if(points.Count<3 || remaining>=bestRemaining) continue;
            bestRemaining=remaining;
            bestIncomplete.Clear();
            bestIncomplete.AddRange(points);
        }
        if(bestIncomplete.Count==0) return false;
        foreach(Vector3 point in bestIncomplete) agent.Route.Enqueue(point);
        return true;
    }

    bool IsOutsideClear(Vector3 point,Vector3 axis,bool rover,BuildingInstance rampOwner)
    {
        Vector3 relative=point-terrain.transform.position;
        Vector3 size=terrain.terrainData.size;
        float border=rover?6f:1f;
        if(relative.x<border || relative.z<border || relative.x>size.x-border || relative.z>size.z-border)
            return false;
        // A short horizontal capsule represents a rover's wheels and stowed arm.
        // The Terrain itself is handled by the height/grade sampler.
        Vector3 center=point+Vector3.up*(rover?.94f:.56f);
        float radius=rover?RoverClearance:.44f;
        Vector3 extent=rover?axis*1.97f:Vector3.up*.40f;
        int count=Physics.OverlapCapsuleNonAlloc(center-extent,center+extent,radius,movementHits,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++)
        {
            Collider hit=movementHits[i];
            if(hit==null || hit is TerrainCollider) continue;
            if(rampOwner!=null && hit.transform.IsChildOf(rampOwner.transform)) continue;
            return false;
        }
        if(count>=movementHits.Length) return false;
        if(!UseIndustrialObstacles) return true;
        // Pipes expose lightweight pick volumes on Ignore Raycast. Only those
        // volumes participate in this extra query so other UI proxies stay harmless.
        count=Physics.OverlapCapsuleNonAlloc(center-extent,center+extent,radius,movementHits,
            1<<2,QueryTriggerInteraction.Collide);
        for(int i=0;i<count;i++)
            if(movementHits[i]!=null && movementHits[i].GetComponentInParent<IndustrialPipeVisual>()!=null)
                return false;
        return count<movementHits.Length;
    }

    bool CanAdvance(Agent agent,Vector3 from,Vector3 to,bool rover,bool outside)
    {
        if(!outside)
        {
            if(!ClearGroup(people,false)) return false;
            foreach(var other in arrivedCrew)
                if((other.IndoorArrival || other.EnteringBase || other.LeavingBase) && !ClearAgent(other,false)) return false;
            return true;
        }
        if(!ClearGroup(rovers,true) || !ClearGroup(suited,false)) return false;
        foreach(var other in arrivedCrew)
            if(!ClearAgent(other,false)) return false;
        if(agent.Arrival!=null && !agent.OnRamp && rocket.root!=null && rocket.root.gameObject.activeSelf &&
            Mathf.Abs(rocket.root.position.y-to.y)<3f)
        {
            Vector3 before=Vector3.ProjectOnPlane(from-rocket.root.position,Vector3.up);
            Vector3 after=Vector3.ProjectOnPlane(to-rocket.root.position,Vector3.up);
            if(after.sqrMagnitude<64f && after.sqrMagnitude<before.sqrMagnitude) return false;
        }
        foreach(var parked in parkedExpeditions)
        {
            if(parked.root==null) continue;
            float radius=9f+(rover?RoverClearance:PersonClearance);
            Vector3 before=Vector3.ProjectOnPlane(from-parked.root.position,Vector3.up);
            Vector3 after=Vector3.ProjectOnPlane(to-parked.root.position,Vector3.up);
            if(after.sqrMagnitude<radius*radius && after.sqrMagnitude<before.sqrMagnitude) return false;
        }
        foreach(var freight in deliveredCargo)
        {
            if(freight.Root==null) continue;
            Vector3 basePoint=freight.Root.position;
            if(Mathf.Abs(basePoint.y-to.y)>1.75f) continue;
            float margin=(rover?RoverClearance:PersonClearance)+.73f;
            Vector3 fromOffset=Vector3.ProjectOnPlane(from-basePoint,Vector3.up);
            Vector3 toOffset=Vector3.ProjectOnPlane(to-basePoint,Vector3.up);
            if(toOffset.sqrMagnitude<margin*margin && toOffset.sqrMagnitude<fromOffset.sqrMagnitude)
                return false;
        }
        return true;

        bool ClearGroup(Agent[] group,bool vehicles)
        {
            foreach(Agent other in group)
                if(!ClearAgent(other,vehicles)) return false;
            return true;
        }

        bool ClearAgent(Agent other,bool vehicles)
        {
            if(other==null || other==agent || !other.Model.Root.gameObject.activeSelf) return true;
            Vector3 offset=other.Model.Root.position-from;
            if(Mathf.Abs(offset.y)>2.20f) return true;
            float margin=(rover?RoverClearance:PersonClearance)+(vehicles?RoverClearance:PersonClearance);
            float reach=margin+(rover?1.97f:0f)+(vehicles?1.97f:0f)+(to-from).magnitude;
            if(offset.x*offset.x+offset.z*offset.z>reach*reach) return true;
            Vector3 heading=PressureCorridor.Horizontal(to-from);
            if(heading==Vector3.zero) heading=PressureCorridor.Horizontal(agent.Model.Root.forward);
            Vector3 lead=rover?heading*1.97f:Vector3.zero;
            Vector3 otherLead=vehicles?PressureCorridor.Horizontal(other.Model.Root.forward)*1.97f:Vector3.zero;
            Vector3 otherAt=other.Model.Root.position;
            float initial=Apart(from-lead,from+lead,otherAt-otherLead,otherAt+otherLead);
            float final=Apart(to-lead,to+lead,otherAt-otherLead,otherAt+otherLead);
            float centerSweep=PressureCorridor.DistanceToSegment(otherAt,from,to);
            if(Mathf.Min(final,centerSweep)<margin &&
                (initial>=margin || final<=initial+.0005f)) return false;
            return true;
        }
    }

    static float Apart(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {
        if(PressureNetwork.Intersection(a,b,c,d,out _,out _)) return 0f;
        return Mathf.Min(PressureCorridor.DistanceToSegment(a,c,d),PressureCorridor.DistanceToSegment(b,c,d),
            PressureCorridor.DistanceToSegment(c,a,b),PressureCorridor.DistanceToSegment(d,a,b));
    }

    void Step(Agent agent,float speed,bool outside,bool rover)
    {
        Vector3 position=agent.Model.Root.position, target=agent.Route.Peek();
        if(outside && !rover && !agent.OnRamp && Time.time>=agent.NextClearanceCheck)
        {
            agent.NextClearanceCheck=Time.time+.22f;
            Vector3 axis=PressureCorridor.Horizontal(target-position);
            Vector3 probe=Grounded(Vector3.MoveTowards(position,target,.65f));
            if(!IsOutsideClear(probe,axis,false,null) || Mathf.Abs(probe.y-position.y)>.44f)
            {
                agent.Route.Clear();
                agent.Speed=0f;
                agent.Next=Time.time+.45f;
                if(agent.Arrival!=null) agent.Arrival.NextPlan=Mathf.Max(agent.Arrival.NextPlan,agent.Next);
                Animate(agent,0f,true,false);
                return;
            }
        }
        Vector3 planar=Vector3.ProjectOnPlane(target-position,Vector3.up);
        if(planar.sqrMagnitude>.003f)
        {
            Quaternion facing=Quaternion.LookRotation(planar);
            float heading=Quaternion.Angle(agent.Model.Root.rotation,facing);
            float turn=Mathf.Sign(Vector3.Dot(agent.Model.Root.right,planar))*Mathf.Min(29f,heading);
            agent.Turn=Mathf.MoveTowards(agent.Turn,turn,Time.deltaTime*65f);
            agent.Model.Root.rotation=Quaternion.RotateTowards(agent.Model.Root.rotation,facing,Time.deltaTime*(rover?46f:165f));
            if(rover && heading>34f)
            {
                agent.Speed=Mathf.MoveTowards(agent.Speed,0f,Time.deltaTime*4.2f);
                Animate(agent,0f,true,true);
                return;
            }
        }
        if(rover)
        {
            float stopDistance=Vector3.Distance(position,target)+(agent.Route.Count-1)*.73f;
            float desired=Mathf.Min(speed,Mathf.Sqrt(2f*3.2f*stopDistance));
            agent.Speed=Mathf.MoveTowards(agent.Speed,desired,Time.deltaTime*2.75f);
            speed=agent.Speed;
        }
        if(outside && !rover)
        {
            float stopDistance=Vector3.Distance(position,target)+(agent.Route.Count-1)*.68f;
            float desired=Mathf.Min(speed,Mathf.Sqrt(2f*.72f*stopDistance));
            float acceleration=desired<agent.Speed?.92f:.78f;
            agent.Speed=Mathf.MoveTowards(agent.Speed,desired,Time.deltaTime*acceleration);
            speed=agent.Speed;
        }
        Vector3 arrived=Vector3.MoveTowards(position,target,speed*Time.deltaTime);
        // Complete waypoints in XZ: clamping above terrain can otherwise make a sampled waypoint unreachable.
        Vector3 remaining=arrived-target;
        if(outside && !agent.OnRamp)
        {
            remaining.y=0f;
            arrived.y=Ground(arrived);
        }
        bool reached=remaining.sqrMagnitude<.0016f;
        if(!CanAdvance(agent,position,arrived,rover,outside))
        {
            agent.Speed=Mathf.MoveTowards(agent.Speed,0f,Time.deltaTime*4.2f);
            if(outside && !agent.OnRamp)
            {
                agent.Route.Clear();
                agent.Next=Time.time+.42f;
            }
            Animate(agent,0f,outside,rover);
            return;
        }
        agent.Model.Root.position=arrived;
        if(reached) agent.Route.Dequeue();
        Animate(agent,Vector3.Distance(position,arrived),outside,rover);
    }

    void Animate(Agent agent,float travel,bool outside,bool rover)
    {
        if(!rover)
            agent.Gait=Mathf.MoveTowards(agent.Gait,travel>.00001f?1f:0f,Time.deltaTime*5.2f);
        agent.Cycle=Mathf.Repeat(agent.Cycle+travel*(rover?50.6f:(outside?4.05f:5.7f)),rover?360f:2f*Mathf.PI);
        if(rover)
        {
            for(int i=0;i<agent.Model.Joints.Length;i++)
            {
                agent.Model.Joints[i].localRotation=Quaternion.Euler(agent.Cycle,0,0);
                float steering=(i%2==1?1f:-.55f)*agent.Turn;
                agent.Model.TurnPivots[i].localRotation=Quaternion.Euler(0f,steering,0f);
            }
            float phase=agent.HasWork?Mathf.Clamp01((Time.time-agent.WorkTime)/Mathf.Max(1f,SurveyStopSeconds)):0f;
            float reach=agent.HasWork?Mathf.Sin(phase*Mathf.PI):0f;
            float lift=agent.HasWork?Mathf.Clamp01((phase-.51f)/.22f)*(1f-Mathf.Clamp01((phase-.83f)/.17f)):0f;
            float variant=agent.Task==0?1f:agent.Task==1?.54f:.76f;
            Pose(agent.Model.Secondary[0],Quaternion.Euler(0,(agent.Task==0?-15f:27f)*reach+31f*lift,0));
            Pose(agent.Model.Secondary[1],Quaternion.Euler(-52f+108f*reach*variant-36f*lift,0,0));
            Pose(agent.Model.Secondary[2],Quaternion.Euler(-46f+68f*reach-31f*lift,0,0));
            float opened=agent.HasWork?Mathf.Lerp(36f,1.8f,Mathf.Clamp01((phase-.37f)/.18f)):5f;
            Pose(agent.Model.JawLeft,Quaternion.Euler(0,-opened,0));
            Pose(agent.Model.JawRight,Quaternion.Euler(0,opened,0));
            Vector3 from=agent.Model.Root.InverseTransformPoint(agent.Model.HydraulicBase.position);
            Vector3 to=agent.Model.Root.InverseTransformPoint(agent.Model.HydraulicTip.position);
            Quaternion cylinderAxis=Quaternion.FromToRotation(Vector3.up,to-from);
            PlaceActuator(agent.Model.HydraulicCylinder,from,Vector3.Lerp(from,to,.68f),cylinderAxis);
            PlaceActuator(agent.Model.HydraulicRod,Vector3.Lerp(from,to,.53f),to,cylinderAxis);
            bool carrying=agent.CarryingSample || agent.HasWork && agent.Task==0 && phase>.51f && phase<.95f;
            if(agent.Sample!=null && agent.Sample.gameObject.activeSelf!=carrying)
                agent.Sample.gameObject.SetActive(carrying);
            return;
        }
        if(outside && !agent.OnRamp && (travel>.00001f || !agent.HasWork))
        {
            AnimateLunarGait(agent,travel);
            return;
        }
        for(int foot=0;foot<2;foot++) agent.FootPlanted[foot]=false;
        Vector3 offset=agent.Model.Steering.localPosition;
        offset.y=agent.Gait*(.5f-.5f*Mathf.Cos(2f*agent.Cycle))*(outside?.062f:.021f);
        agent.Model.Steering.localPosition=offset;
        for(int i=0;i<4;i++)
        {
            float stride=agent.Cycle+(i%2==0?0f:Mathf.PI);
            float swing=agent.Gait*Mathf.Sin(stride)*(i<2?1f:-.72f)*(outside?26f:33f);
            if(i>=2 && agent.HasWork && travel<=.00001f)
                swing=(agent.Task==0?-65f:agent.Task==1?-44f:-36f)+Mathf.Sin(Time.time*(agent.Task+2f)+i*.8f)*11f;
            Transform limb=agent.Model.Joints[i];
            Pose(limb,Quaternion.Euler(swing,0f,(i%2==0?-1f:1f)*3.5f));
            float bend=i<2 ? (travel>.00001f?Mathf.Max(0f,Mathf.Sin(stride-.47f))*38f*agent.Gait:agent.HasWork && outside && agent.Task==0?24f:4f) :
                (agent.HasWork?42f+Mathf.Sin(Time.time*3f+i)*12f:17f+Mathf.Abs(swing)*.42f);
            Pose(agent.Model.Secondary[i],Quaternion.Euler(i<2?bend:-bend,0,0));
        }
        Pose(agent.Model.Steering,Quaternion.Euler(agent.HasWork && outside && agent.Task==0?16f:0f,
            travel>.00001f?Mathf.Sin(agent.Cycle)*4.3f:0f,Mathf.Sin(agent.Cycle)*2.1f));
        Pose(agent.Model.Head,Quaternion.Euler(agent.HasWork?9f:0f,agent.HasWork?Mathf.Sin(Time.time*1.7f)*17f:0f,0f));

        static void PlaceActuator(Transform part,Vector3 a,Vector3 b,Quaternion axis)
        {
            part.localPosition=(a+b)*.5f;
            part.localRotation=axis;
            Vector3 scale=part.localScale;
            scale.y=Vector3.Distance(a,b)*.5f;
            part.localScale=scale;
        }

        static void Pose(Transform pivot,Quaternion target) =>
            pivot.localRotation=Quaternion.RotateTowards(pivot.localRotation,target,Time.deltaTime*190f);
    }

    internal static float LunarFlightHeight(float seconds,float flightDuration)
    {
        return .5f*1.62f*Mathf.Max(0f,seconds*(flightDuration-seconds));
    }

    void AnimateLunarGait(Agent agent,float travel)
    {
        const float leg=.417f;
        var model=agent.Model;
        float dt=Time.deltaTime;
        float speed=travel/Mathf.Max(dt,.001f);
        float run=Mathf.InverseLerp(EvaCautiousSpeed,EvaTraverseSpeed,speed);
        float stepPeriod=Mathf.Lerp(.78f,.98f,run);
        float flight=Mathf.Lerp(0f,.51f,run);
        if(travel>.00001f) agent.StepClock=Mathf.Repeat(agent.StepClock+dt/stepPeriod,2f);
        else if(agent.Gait<.02f) agent.StepClock=0f;
        float within=agent.StepClock%1f;
        float contact=1f-flight/stepPeriod;
        float hop=LunarFlightHeight(Mathf.Max(0f,within-contact)*stepPeriod,flight);
        float landing=within<contact?Mathf.Sin(Mathf.Clamp01(within/Mathf.Max(contact,.01f))*Mathf.PI):0f;
        float height=(hop-landing*.055f*run)*agent.Gait;
        Vector3 body=model.Steering.localPosition;
        body.y=Mathf.MoveTowards(body.y,height/LunarVehicleModels.PersonScale,dt*1.6f);
        model.Steering.localPosition=body;
        float sway=Mathf.Sin(agent.StepClock*Mathf.PI);
        model.Steering.localRotation=Quaternion.Euler(3f*run*agent.Gait,0f,2f*sway*agent.Gait);
        model.Head.localRotation=Quaternion.RotateTowards(model.Head.localRotation,Quaternion.identity,dt*150f);

        float stance=run<.05f?1.12f:contact;
        for(int side=0;side<2;side++)
        {
            float phase=Mathf.Repeat(agent.StepClock+side,2f);
            bool planted=phase<stance && travel>.00001f;
            float stride=Mathf.Min(.57f,speed*stepPeriod*.45f);
            if(planted && !agent.FootPlanted[side])
            {
                var foot=model.Root.TransformPoint(new Vector3((side==0?-.12f:.12f),0f,
                    stride*stance/LunarVehicleModels.PersonScale));
                agent.FootPlant[side]=Grounded(foot);
            }
            agent.FootPlanted[side]=planted;
            float swing=Mathf.InverseLerp(stance,2f,phase);
            float toeZ=Mathf.Lerp(-stride,stride*Mathf.Min(1f,stance),Mathf.SmoothStep(0f,1f,swing));
            float lift=Mathf.Sin(swing*Mathf.PI)*Mathf.Lerp(.09f,.16f,run)*agent.Gait;
            Vector3 target=planted?agent.FootPlant[side]:
                Grounded(model.Root.TransformPoint(new Vector3(side==0?-.12f:.12f,0f,toeZ/LunarVehicleModels.PersonScale)));
            Vector3 local=model.Steering.InverseTransformPoint(target+Vector3.up*(.11f+lift));
            float forward=(local.z-.055f)*agent.Gait;
            float down=Mathf.Lerp(.815f,.925f-local.y,agent.Gait);
            float reach=Mathf.Clamp(Mathf.Sqrt(forward*forward+down*down),.36f,2f*leg-.002f);
            float bend=2f*Mathf.Acos(reach/(2f*leg))*Mathf.Rad2Deg;
            float hip=Mathf.Atan2(-forward,down)*Mathf.Rad2Deg-bend*.5f;
            model.Joints[side].localRotation=Quaternion.Euler(hip,0f,0f);
            model.Secondary[side].localRotation=Quaternion.Euler(bend,0f,0f);
            float arm=(side==0?sway:-sway)*Mathf.Lerp(18f,29f,run)*agent.Gait;
            model.Joints[side+2].localRotation=Quaternion.Euler(arm-8f*run,0f,(side==0?-1f:1f)*(5f+10f*run));
            model.Secondary[side+2].localRotation=Quaternion.Euler(-22f-11f*run,0f,0f);
        }
    }

    Vector3 Grounded(Vector3 point) {point.y=Ground(point); return point;}
    float Ground(Vector3 point) => terrain.transform.position.y+terrain.SampleHeight(point);
    static Vector3 Local(BuildingInstance room,float x,float y,float z) => room.transform.TransformPoint(new Vector3(x,y,z));

    LunarDelivery earthMission;
    BuildingInstance pendingFreePad;
    internal bool OverlapEarthPreparation;
    internal string ActiveRocketManifest()=>delivery?.Manifest();

    bool lostFinalPad;

    internal bool TryAcceptArrival(LunarDelivery mission)
    {
        if(mission.State!=LunarDelivery.Stage.Holding || collisionRocket!=null ||
           delivery!=earthMission && delivery.State!=LunarDelivery.Stage.Planning) return false;
        // Hold above occupied pads; departure or a new pad will unblock the queue.
        if(!mission.Small && FindFreeLandingPad()==null &&
            (OccupiedLandingPad()!=null || AwaitingCommercialDeparture())) return false;
        delivery=mission;
        return true;
    }

    void TickRocket()
    {
        if(delivery==null) return;
        if(collisionRocket!=null)
        {
            TickPadCollision();
            return;
        }
        if(!earthMission.Small && !earthMission.HasTouchedDown && earthMission.State==LunarDelivery.Stage.Holding)
        {
            if(pendingFreePad==null || !buildings.Contains(pendingFreePad) || !LandingZoneFree(pendingFreePad))
                pendingFreePad=FindFreeLandingPad();
            if(pendingFreePad==null && OccupiedLandingPad() is BuildingInstance occupied)
            {
                BeginPadCollision(occupied);
                return;
            }
        }
        if(delivery!=earthMission)
        {
            if(delivery.State==LunarDelivery.Stage.Planning) delivery=earthMission;
            else
            {
                delivery.ColonyDay=earthMission.ColonyDay;
                delivery.Tick(Time.deltaTime);
            }
        }
        if(delivery.State==LunarDelivery.Stage.Loading && nextWreck[0]==null) PrepareWreck();
        if(delivery.State==LunarDelivery.Stage.Crashing)
        {
            TickCrashDescent();
            return;
        }
        bool usesPad=delivery.State==LunarDelivery.Stage.Landing || delivery.State==LunarDelivery.Stage.Unloading ||
            delivery.State==LunarDelivery.Stage.Departure;
        if(usesPad && (launchPad==null || launchPad!=fieldLanding && launchPad!=removedPadAnchor && !buildings.Contains(launchPad)))
        {
            AbortCargoTransfer();
            ClearRocket();
            delivery.LosePad();
            launchPad=null;
        }
        if(delivery.State==LunarDelivery.Stage.Holding)
        {
            var reserved=pendingFreePad;
            pendingFreePad=null;
            var pad=delivery.Small?PrepareFieldLanding():
                reserved!=null && buildings.Contains(reserved) && LandingZoneFree(reserved)?reserved:FindFreeLandingPad();
            if(pad==null)
            {
                if(!delivery.Small && !delivery.HasTouchedDown) StartEmergencyDescent();
                return;
            }
            launchPad=pad;
            if(delivery.Small && rocket.root==transportRocket.root)
            {
                transportDoor=cargoDoor; transportRamp=cargoRamp; transportStairs=passengerStairs;
                passengerStairs=cargoDoor=cargoRamp=null;
                rocket=models.Rocket(transform,true);
            }
            delivery.Land();
        }
        if(launchPad==null) return;
        bool descending=delivery.State==LunarDelivery.Stage.Landing;
        float height=DeliveryHeight(delivery.Elapsed,descending);
        bool firing=descending;
        if(descending && delivery.Elapsed>=Descent)
        {
            if(lostFinalPad)
            {
                lostFinalPad=false;
                impactPoint=Grounded(launchPad.transform.position);
                var loss=delivery.RecordPadImpactLosses();
                var report=new LunarDelivery.CrashReport(loss.Flight,
                    "Посадочная площадка уничтожена во время финального спуска.\n"+loss.Losses);
                ClearRocket();
                CreateCrashImpact(report);
                CrashRecorded?.Invoke(report);
                Destroy(removedPadAnchor.gameObject);
                launchPad=removedPadAnchor=null;
                delivery=earthMission;
                return;
            }
            delivery.Touchdown();
            CrewLanded?.Invoke();
            if(OverlapEarthPreparation && delivery==earthMission) delivery=delivery.DetachLandedMission() ?? delivery;
            firing=false;
        }
        if(delivery.State==LunarDelivery.Stage.Departure && delivery.Elapsed>=HatchCloseSeconds)
        {
            SetPassengerAccess(0,0);
            if(cargoDoor!=null) cargoDoor.localPosition=Vector3.zero;
            if(cargoRamp!=null) cargoRamp.gameObject.SetActive(false);
            rocket.exhaust.gameObject.SetActive(false);
            parkedExpeditions.Add((rocket.root,delivery.Manifest(),delivery.Small,launchPad));
            if(!delivery.Small)
            {
                transportRocket=models.Rocket(transform);
                transportRocket.root.gameObject.SetActive(false);
                transportDoor=transportRamp=transportStairs=null;
            }
            rocket=transportRocket;
            cargoDoor=transportDoor; cargoRamp=transportRamp; passengerStairs=transportStairs;
            ResetPassengerAccess();
            launchPad=null;
            if(fieldLanding!=null) fieldLanding.gameObject.SetActive(false);
            if(removedPadAnchor!=null)
            {
                Destroy(removedPadAnchor.gameObject);
                removedPadAnchor=null;
            }
            delivery.Complete();
            return;
        }
        Vector3 deck=Local(launchPad,0,delivery.Small?0f:.52f,0);
        TickTouchdownDust(deck,descending && firing,height);
        if(!rocket.root.gameObject.activeSelf) rocket.root.gameObject.SetActive(true);
        rocket.root.position=deck+Vector3.up*height;
        float airborne=Mathf.Clamp01(height/100f);
        rocket.root.rotation=launchPad.transform.rotation*Quaternion.Euler(airborne*2.8f,0f,-airborne*1.3f);
        foreach(Transform strut in rocket.legs) strut.localRotation=Quaternion.Euler(LandingGearAngle(height),0,0);
        rocket.exhaust.gameObject.SetActive(firing);
        if(firing)
        {
            float throttle=Mathf.Lerp(.68f,1.08f,Mathf.Sin(Mathf.Clamp01(delivery.Elapsed/Descent)*Mathf.PI));
            float pulse=1f+.065f*Mathf.Sin(Time.time*23f)+.022f*Mathf.Sin(Time.time*39f);
            float length=Mathf.Min(throttle*pulse,(height+.68f)/8.3f);
            float width=Mathf.Lerp(.54f,1.23f,Mathf.Clamp01(length));
            for(int i=0;i<rocket.exhaust.childCount;i++)
                rocket.exhaust.GetChild(i).localScale=new Vector3(width,length,width);
            rocket.glow.intensity=Mathf.Lerp(1.4f,7.1f,Mathf.Clamp01(throttle*.73f))*pulse;
        }
        TickCargoTransfer();
    }

    internal bool TryFieldSite(Vector3 point,out Vector3 ground)
    {
        Vector3 size=terrain.terrainData.size;
        Vector3 local=point-terrain.transform.position;
        ground=Grounded(point);
        if(local.x<FieldFootprint || local.z<FieldFootprint ||
            local.x>size.x-FieldFootprint || local.z>size.z-FieldFootprint) return false;
        if(OccupiesExpeditionSite(ground,FieldFootprint)) return false;
        foreach(var site in buildings)
        {
            if(site==null) continue;
            if(site.TryGetComponent(out PressureCorridor corridor))
            {
                for(int i=1;i<corridor.Route.Count;i++)
                    if(PressureCorridor.DistanceToSegment(ground,corridor.Route[i-1],corridor.Route[i])<FieldFootprint+2f) return false;
            }
            float buffer=site.Definition.footprintRadius+FieldFootprint;
            if(Vector3.ProjectOnPlane(ground-site.transform.position,Vector3.up).sqrMagnitude<buffer*buffer) return false;
        }
        foreach(var cargo in deliveredCargo)
            if(cargo.Root!=null && Vector3.ProjectOnPlane(ground-cargo.Root.position,Vector3.up).sqrMagnitude<
                (FieldFootprint+1f)*(FieldFootprint+1f)) return false;
        float low=ground.y,high=ground.y;
        // Check the deployed feet, the center and between feet for ridges and craters.
        for(int x=-1;x<=1;x++)
        for(int z=-1;z<=1;z++)
        {
            float height=Ground(ground+new Vector3(x*6.04f,0,z*6.04f));
            low=Mathf.Min(low,height);
            high=Mathf.Max(high,height);
        }
        if(high-low>.34f) return false;
        int count=Physics.OverlapCapsuleNonAlloc(ground+Vector3.up*.6f,ground+Vector3.up*5f,FieldFootprint,
            movementHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++)
            if(movementHits[i]!=null && !(movementHits[i] is TerrainCollider)) return false;
        ground.y=(high+low)*.5f;
        return count<movementHits.Length;
    }

    float nextFieldSearch;

    BuildingInstance PrepareFieldLanding()
    {
        if(fieldLanding!=null && fieldLanding.gameObject.activeSelf) return fieldLanding;
        if(Time.time<nextFieldSearch) return null;
        nextFieldSearch=Time.time+1f;
        Vector3 size=terrain.terrainData.size;
        Vector3 center=terrain.transform.position+new Vector3(size.x*.5f,0,size.z*.5f);
        for(int i=0;i<144;i++)
        {
            float angle=i*2.399963f, distance=35f+10f*Mathf.Sqrt(i)*Mathf.Sqrt(1f+i*.015f);
            Vector3 test=center+new Vector3(Mathf.Cos(angle)*distance,0,Mathf.Sin(angle)*distance);
            if(TryFieldSite(test,out Vector3 point) && FieldClearOfTraffic(point)) return MarkFieldSite(point);
        }
        return null;
    }

    bool FieldClearOfTraffic(Vector3 point) =>
        Array.TrueForAll(rovers,agent=>agent==null || Vector3.Distance(agent.Model.Root.position,point)>=FieldFootprint) &&
        Array.TrueForAll(suited,agent=>agent==null || Vector3.Distance(agent.Model.Root.position,point)>=FieldFootprint);

    internal void PreserveLandingDuringPadRemoval(BuildingInstance pad)
    {
        if(pad!=launchPad || delivery==null ||
            !delivery.HasTouchedDown && delivery.State!=LunarDelivery.Stage.Landing) return;
        lostFinalPad=!delivery.HasTouchedDown;
        removedPadAnchor=CreateLandingMarker("Temporary demolished-pad anchor");
        Vector3 terrainDeck=Grounded(pad.transform.position)-Vector3.up*.52f;
        removedPadAnchor.transform.SetPositionAndRotation(terrainDeck,pad.transform.rotation);
        launchPad=removedPadAnchor;
    }

    BuildingInstance CreateLandingMarker(string name)
    {
        if(fieldDefinition==null)
        {
            fieldDefinition=ScriptableObject.CreateInstance<BuildingDefinition>();
            fieldDefinition.kind=BuildingKind.LandingPad;
            fieldDefinition.title="Полевой участок";
        }
        var marker=new GameObject(name);
        marker.transform.SetParent(transform,false);
        var site=marker.AddComponent<BuildingInstance>();
        site.Initialize(fieldDefinition,BuildingStatus.Preview);
        return site;
    }

    BuildingInstance MarkFieldSite(Vector3 point)
    {
        if(fieldLanding==null) fieldLanding=CreateLandingMarker("Temporary field landing waypoint");
        fieldLanding.transform.position=point;
        fieldLanding.gameObject.SetActive(true);
        return fieldLanding;
    }

    internal static float LandingGearAngle(float height)
    {
        float phase=Mathf.Clamp01((height-3f)/35f);
        return 137f*phase*phase*(3f-2f*phase);
    }

    internal static float DeliveryHeight(float seconds,bool descending) =>
        descending?230f*Mathf.Pow(1f-Mathf.Clamp01(seconds/Descent),2.55f):0f;

    internal BuildingInstance WorkerInterior(ExpeditionSelection selection)
    {
        if(selection.Kind!=ExpeditionObject.Arrival || selection.Index<0 || selection.Index>=arrivedCrew.Count)
            return null;
        var worker=arrivedCrew[selection.Index];
        if(worker.Model.Root!=selection.Root || !worker.IndoorArrival && !worker.EnteringBase && !worker.LeavingBase)
            return null;
        if(worker.EnteringBase || worker.LeavingBase) return worker.Airlock;
        Vector3 position=worker.Model.Root.position;
        foreach(var corridor in worker.Arrival.IndoorLinks)
        {
            if(corridor==null || !corridors.Contains(corridor)) continue;
            var center=corridor.Centerline;
            for(int i=1;i<center.Count;i++)
            {
                Vector3 a=center[i-1].point+Vector3.up*PressureCorridor.Floor;
                Vector3 b=center[i].point+Vector3.up*PressureCorridor.Floor;
                Vector3 span=b-a;
                float t=Mathf.Clamp01(Vector3.Dot(position-a,span)/Mathf.Max(.001f,span.sqrMagnitude));
                if((position-a-span*t).sqrMagnitude<PressureCorridor.HalfWidth*PressureCorridor.HalfWidth)
                    return corridor.GetComponent<BuildingInstance>();
            }
        }
        var target=worker.Arrival.DestinationRoom;
        if(target!=null && target.TryGetComponent(out BoxCollider shell) &&
            new Bounds(shell.center,shell.size).Contains(target.transform.InverseTransformPoint(position+Vector3.up*.8f)))
            return target;
        return worker.Room;
    }

    internal ExpeditionSelection Pick(Ray ray, float limit, BuildingInstance foreground)
    {
        ExpeditionSelection result=default;
        float nearest=float.PositiveInfinity;
        Test(suited,ExpeditionObject.Astronaut);
        Test(rovers,ExpeditionObject.Rover);
        Test(people,ExpeditionObject.Crew);
        for(int i=0;i<arrivedCrew.Count;i++)
            Consider(arrivedCrew[i].Model.Root,ExpeditionObject.Arrival,i,Vector3.up*.95f,new Vector3(.70f,1.9f,.64f),arrivedCrew[i].Passenger);
        for(int i=0;i<parkedExpeditions.Count;i++)
            Consider(parkedExpeditions[i].root,ExpeditionObject.Rocket,parkedExpeditions[i].small?1:0,new Vector3(0,13,0),new Vector3(6,27,6));
        foreach(Transform wreck in wrecks.Keys)
            for(int i=0;i<wreck.childCount;i++)
                Consider(wreck.GetChild(i),ExpeditionObject.Wreck,0,Vector3.zero,new Vector3(1f,2f,1f),selectionRoot:wreck);
        Consider(rocket.root,ExpeditionObject.Rocket,delivery!=null && delivery.Small?1:0,new Vector3(0f,11f,0f),new Vector3(5f,22f,5f));
        return result;

        void Test(Agent[] group, ExpeditionObject kind)
        {
            for(int i=0;i<group.Length;i++)
            {
                bool rover=kind==ExpeditionObject.Rover;
                Consider(group[i]?.Model.Root,kind,i,Vector3.up*(rover?.65f:.95f),
                    rover?new Vector3(2.6f,1.7f,4.2f):new Vector3(.70f,1.9f,.64f));
            }
        }

        void Consider(Transform root, ExpeditionObject kind, int index, Vector3 center, Vector3 size,LunarDelivery.Passenger passenger=null,Transform selectionRoot=null)
        {
            if(root==null || !root.gameObject.activeInHierarchy) return;
            Vector3 direction=root.InverseTransformVector(ray.direction);
            var local=new Ray(root.InverseTransformPoint(ray.origin),direction);
            if(!new Bounds(center,size).IntersectRay(local,out float distance)) return;
            distance/=direction.magnitude;
            var candidate=new ExpeditionSelection(kind,index,selectionRoot??root,passenger);
            bool insideForeground=foreground!=null && distance>=limit && WorkerInterior(candidate)==foreground;
            if(distance>=nearest || distance>=limit && !insideForeground) return;
            nearest=distance;
            result=candidate;
        }
    }

    internal Transform CreatePortrait(ExpeditionSelection card, Transform parent)
    {
        switch(card.Kind)
        {
            case ExpeditionObject.Crew: return models.Person(parent,false,card.Index).Root;
            case ExpeditionObject.Astronaut: return models.Person(parent,true,card.Index).Root;
            case ExpeditionObject.Arrival: return models.Person(parent,true,card.Index%3).Root;
            case ExpeditionObject.Rover: return models.Rover(parent).Root;
            default:
                var flight=models.Rocket(parent,card.Index==1);
                flight.exhaust.gameObject.SetActive(false);
                return flight.root;
        }
    }

    internal string RoverPassport(ExpeditionSelection selection,double day)
    {
        if(selection.Index<0 || selection.Index>=deliveredRovers) return "";
        Agent rover=rovers[selection.Index];
        string activity=CurrentActivity(selection);
        string hangar=rover.Hangar!=null?rover.Hangar.Definition.title:"Не закреплён";
        string info=$"<b>Текущее задание</b>\n{activity}\n\n<b>Технические показатели</b>\n"+
            $"Скорость: {Mathf.Max(0f,rover.Speed):0.#} м/с\n\n<b>Доставка и обслуживание</b>\nАнгар: {hangar}";
        if(rover.DeliveryFlight!=null) info+=$"\nРейс: {rover.DeliveryFlight}";
        if(rover.DeliveredDay>=0) info+=$"\nНа Луне: {Math.Max(0,day-rover.DeliveredDay):0.#} сут.";
        return info;
    }

    internal string CurrentActivity(ExpeditionSelection card)
    {
        if(card.Kind==ExpeditionObject.Wreck) return string.Empty;
        if(card.Kind==ExpeditionObject.Rocket)
        {
            if(IsParkedExpedition(card.Root)) return "На поверхности · разгрузка завершена";
            return delivery==null?string.Empty:$"Рейс {delivery.Flight} · "+(delivery.State switch
            {
                LunarDelivery.Stage.Landing=>"Снижение и посадка",
                LunarDelivery.Stage.Crashing=>"Аварийное снижение",
                LunarDelivery.Stage.Unloading=>$"Разгрузка · {delivery.Delivered} из {delivery.Containers}",
                LunarDelivery.Stage.Departure=>"Разгрузка завершена",
                _=>"На посадочной площадке"
            });
        }
        bool rover=card.Kind==ExpeditionObject.Rover;
        bool inside=card.Kind==ExpeditionObject.Crew;
        Agent actor=card.Kind==ExpeditionObject.Arrival?arrivedCrew[card.Index]:(rover?rovers:inside?people:suited)[card.Index];
        if(card.Kind==ExpeditionObject.Arrival)
            return ArrivalActivity(actor);
        if(actor==null) return string.Empty;
        if(rover)
        {
            if(actor.Hangar==null) return actor.HangarFull?"Не подключён — нет места в ангаре":
                actor.HangarUnpowered?"Ожидает подключения ангара":"Не подключён — отсутствует ангар";
            if(actor.EmergencyReturn && !actor.RoverParked) return "Аварийно возвращается в ангар";
            if(!actor.Hangar.HasPower) return actor.RoverParked?"В ангаре · ожидает питания":"Ожидает подключения ангара";
            if(actor.RoverParked) return "В ангаре";
            if(actor.NeedsFirstDock) return "Направляется в ангар";
            if(actor.Docking || actor.Task==4) return "Возвращается в ангар";
            return actor.FreightTarget!=null?"Перевозит лунит":"Исследует поверхность";
        }
        string location;
        if(inside) location=InteriorLocation(actor);
        else if(rover && actor.Hangar!=null &&
            actor.Hangar.transform.InverseTransformPoint(actor.Model.Root.position).z<CargoHangarRamp.Footprint.yMin &&
            (actor.OnRamp || actor.Docking)) location=actor.Hangar.Definition.title;
        else if(actor.OnRamp) location=rover?"Пандус ангара":"Шлюзовая капсула";
        else location=actor.HasWork?"Район исследования":"Поверхность Луны";
        string task;
        if(inside)
            task=actor.Route.Count>0?"Идёт к рабочей зоне":actor.HasWork?
                (actor.Task==2?"Ухаживает за посадками":"Исследует образцы"):"Отдыхает или ожидает задания";
        else if(actor.OnRamp)
            task=rover?(actor.Docking?"Заезжает в ангар":"Выезжает из ангара"):"Проходит через шлюз";
        else if(actor.CarryingSample) task="Доставляет образец в исследовательский пункт";
        else if(actor.HasWork)
            task=actor.Task==0?"Собирает образцы":actor.Task==1?"Исследует грунт":"Осматривает оборудование";
        else if(actor.Docking) task="Остановился в ангаре";
        else if(actor.Task==4 && actor.HasDestination) task="Возвращается к ангару";
        else task=actor.Route.Count>0?"Следует к месту исследования":"Выбирает следующий участок";
        string baseName=rover?"Ангар приписки: "+(actor.Hangar!=null?actor.Hangar.Definition.title:"не назначен"):
            "Место проживания: "+(home!=null?home.Definition.title:"не назначено");
        return $"Текущее занятие: {task}\nМестоположение: {location}\n{baseName}";
    }

    string InteriorLocation(Agent agent)
    {
        foreach(var room in buildings)
        {
            if(room==null || room.Kind==BuildingKind.PressureCorridor || !room.TryGetComponent(out BoxCollider shell))
                continue;
            Vector3 point=room.transform.InverseTransformPoint(agent.Model.Root.position);
            if(new Bounds(shell.center,shell.size).Contains(point)) return room.Definition.title;
        }
        return agent.Route.Count>0?"Герметичный переход":agent.Room!=null?agent.Room.Definition.title:"Внутри базы";
    }

    void ClearRocket()
    {
        if(rocket.root==null || !rocket.root.gameObject.activeSelf) return;
        rocket.root.gameObject.SetActive(false);

    }
}
