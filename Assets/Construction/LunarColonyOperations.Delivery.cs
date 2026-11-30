using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed partial class LunarColonyOperations
{
    internal sealed class DeliveredCargo
    {
        internal string Name, Description, Type, Flight;
        internal int Quantity, Mass, Number;
        internal Texture Image;
        internal BuildingKind? Module;
        internal Transform Root;
    }

    LunarDelivery delivery;
    Func<string,Color,Material> deliveryMaterials;
    readonly List<DeliveredCargo> deliveredCargo=new List<DeliveredCargo>();
    Transform cargoDoor, cargoRamp;
    Transfer liftOwner;
    float liftClock;
    const float BayFloor=2.79f, LiftBottom=.14f;
    sealed class Transfer
    {
        internal Agent Worker;
        internal LunarDelivery.Container Cargo;
        internal Transform Crate, Cart;
        internal int Leg;
        internal float Retry, DropSince, LastWalk;
        internal Vector3 LastWalkPosition;
        internal Vector3 DropFrom, DropScale, Storage;
        internal void Reset()
        {
            Worker=null; Cargo=null; Crate=null; Leg=0; DropSince=0f; LastWalk=0f;
        }
    }
    readonly Transfer[] transfers={new Transfer(),new Transfer()};
    readonly Queue<BuildingInstance> bootstrapJobs=new Queue<BuildingInstance>();
    BuildingInstance assemblySite;
    Vector3 assemblyTarget;
    float nextAssemblyPlan,assemblyFinish,assemblyDeadline;
    int failedAssemblyPlans;

    internal void QueueBootstrapAssembly(BuildingInstance site)
    {
        if(constructionBot!=null) bootstrapJobs.Enqueue(site);
    }

    void TickBootstrapAssembly()
    {
        if(constructionBot==null || WorkingCargo(constructionBot) ||
            delivery.State==LunarDelivery.Stage.Unloading) return;
        var robot=constructionBot;
        if(assemblySite==null)
        {
            if(bootstrapJobs.Count==0) return;
            assemblySite=bootstrapJobs.Dequeue();
            if(assemblySite==null) return;
            var home=assemblySite.transform.position;
            var direction=PressureCorridor.Horizontal(robot.Model.Root.position-home);
            if(direction==Vector3.zero) direction=Vector3.forward;
            assemblyTarget=Grounded(home+direction*(assemblySite.Definition.footprintRadius+5f));
            robot.Route.Clear();
            assemblyFinish=0f;
            assemblyDeadline=Time.time+90f;
            failedAssemblyPlans=0;
        }
        if(Time.time>=assemblyDeadline)
        {
            robot.Route.Clear();
            robot.HasWork=false;
            assemblySite=null;
            return;
        }
        if(robot.Route.Count>0)
        {
            Step(robot,3f,true,true);
            return;
        }
        if(Vector3.Distance(robot.Model.Root.position,assemblyTarget)<2f)
        {
            if(assemblyFinish==0)
            {
                robot.WorkTime=Time.time;
                assemblyFinish=Time.time+6f;
            }
            robot.HasWork=Time.time<assemblyFinish;
            robot.Task=1;
            Animate(robot,0f,true,true);
            if(!robot.HasWork) assemblySite=null;
            return;
        }
        if(Time.time<nextAssemblyPlan || planFrame==Time.frameCount) return;
        planFrame=Time.frameCount;
        nextAssemblyPlan=Time.time+.65f;
        if(!FindStep(robot,assemblyTarget,true) && ++failedAssemblyPlans>=5) assemblySite=null;
    }

    bool WorkingCargo(Agent agent) => agent!=null && (transfers[0].Worker==agent || transfers[1].Worker==agent);
    Mesh shippingMesh;
    readonly Mesh[] supplyMeshes=new Mesh[3];
    readonly Material[] supplyLabels=new Material[3];
    Material[] shippingMaterials;
    readonly Material[][] resourceShippingMaterials=new Material[3][];

    BuildingInstance FindFreeLandingPad()
    {
        foreach(var building in buildings)
            if(building!=null && building.Kind==BuildingKind.LandingPad && LandingZoneFree(building))
                return building;
        return null;
    }

    bool LandingZoneFree(BuildingInstance pad)
    {
        Vector3 center=pad.transform.position;
        const float gearClearance=13f;
        foreach(var rover in rovers)
            if(rover!=null && Vector3.Distance(rover.Model.Root.position,center)<gearClearance) return false;
        foreach(var walker in suited)
            if(walker!=null && Vector3.Distance(walker.Model.Root.position,center)<gearClearance) return false;
        foreach(var item in buildings)
        {
            if(item==null || item==pad) continue;
            if(item.TryGetComponent(out PressureCorridor corridor))
            {
                var route=corridor.Route;
                for(int i=1;i<route.Count;i++)
                    if(PressureCorridor.DistanceToSegment(center,route[i-1],route[i])<gearClearance) return false;
                continue;
            }
            Vector3 delta=item.transform.position-center;
            delta.y=0f;
            if(delta.magnitude<item.Definition.footprintRadius+gearClearance) return false;
        }
        return true;
    }

    void TickCargoTransfer()
    {
        if(cargoDoor==null)
        {
            cargoDoor=LunarVehicleModels.Root(rocket.root,"Freight bay sliding hatch");
            var shell=new ExpeditionMesh(2);
            for(int sector=6;sector<10;sector++)
            {
                Vector3 Point(int i,float y)
                {
                    float angle=i*Mathf.PI/16f;
                    return new Vector3(Mathf.Cos(angle)*2.558f,y,Mathf.Sin(angle)*2.558f);
                }
                shell.Quad(0,Point(sector,2.77f),Point(sector,4.38f),Point(sector+1,4.38f),Point(sector+1,2.77f));
            }
            shell.Box(1,new Vector3(0f,3.48f,2.565f),new Vector3(.47f,.13f,.08f),Quaternion.identity);
            var hatch=cargoDoor.gameObject.AddComponent<MeshFilter>();
            hatch.sharedMesh=shell.Build("Curved cargo hatch");
            cargoDoor.gameObject.AddComponent<ExpeditionMeshLifetime>();
            cargoDoor.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{
                deliveryMaterials("Rocket hatch",new Color(.36f,.41f,.46f)),
                deliveryMaterials("Rocket hatch latch",new Color(.54f,.59f,.64f))};
            cargoRamp=LunarVehicleModels.Root(rocket.root,"Cargo lift");
            AddShippingBox(cargoRamp,new Vector3(0,-.07f,.63f),new Vector3(2.02f,.14f,1.28f),1);
            for(int side=-1;side<=1;side+=2)
            {
                AddShippingBox(cargoRamp,new Vector3(side*.97f,.28f,.65f),new Vector3(.082f,.65f,1.23f),1);
                AddShippingBox(cargoRamp,new Vector3(side*.97f,-1.34f,.12f),new Vector3(.075f,2.67f,.075f),1);
            }
        }
        bool unloading=delivery.State==LunarDelivery.Stage.Unloading;
        bool crewClear=PrepareArrivalCrew(unloading);
        if(unloading && crewClear && freightStart<0f) freightStart=delivery.Elapsed;
        float freight=freightStart>=0f?Mathf.Max(0f,delivery.Elapsed-freightStart):0f;
        float open=unloading?Mathf.SmoothStep(0,1,freight/.95f):
            delivery.State==LunarDelivery.Stage.Departure?1f-Mathf.SmoothStep(0,1,(delivery.Elapsed-.45f)/.92f):0f;
        cargoDoor.localPosition=Vector3.up*(1.72f*open);
        float extend=unloading?Mathf.SmoothStep(0,1,(freight-.95f)/.70f):
            delivery.State==LunarDelivery.Stage.Departure?1f-Mathf.SmoothStep(0,1,delivery.Elapsed/.45f):0f;
        cargoRamp.localPosition=new Vector3(0,BayFloor,1.27f+extend*1.23f);
        cargoRamp.localScale=new Vector3(1,1,Mathf.Max(.01f,extend));
        cargoRamp.gameObject.SetActive(extend>.01f);
        if(!unloading || !crewClear || extend<.999f) return;
        if(delivery.Robots>0 && constructionBot==null)
        {
            constructionBot=new Agent { Model=models.Rover(transform) };
            constructionBot.Model.Root.gameObject.name="Луноход-монтажник";
            constructionBot.Model.Root.position=Grounded(Local(launchPad,-8,0,12));
        }
        AnimateFreightLift();
        for(int lane=0;lane<transfers.Length;lane++) TickCargoWorker(lane);
        if(delivery.Delivered>=delivery.Containers && transfers[0].Worker==null && transfers[1].Worker==null &&
            delivery.Elapsed>=3f && ArrivalCrewClear())
            delivery.Depart();
    }

    Vector3 CargoDeckPoint(float x,float height,float z)
    {
        var point=Local(launchPad,x,height,z);
        return launchPad==fieldLanding?Grounded(point):point;
    }

    void TickCargoWorker(int lane)
    {
        Transfer transfer=transfers[lane];
        float x=lane==0?-1.02f:1.02f;
        float pickup=delivery.Small?7.2f:9.4f;
        Vector3 apron=Grounded(Local(launchPad,x,0,LunarLandingPad.RampFootprint.yMax+2f));

        if(transfer.Worker==null)
        {
            if(Time.time<transfer.Retry) return;
            transfer.Retry=Time.time+.55f;
            var item=delivery.NextCargo(transfers[0].Cargo,transfers[1].Cargo);
            if(item==null) return;
            Agent nearest=null;
            float distance=float.PositiveInfinity;
            if(delivery.CrewManifest.Count>0)
            {
                foreach(var agent in arrivedCrew) CheckCandidate(agent);
            }
            else
            {
                if(constructionBot!=null) CheckCandidate(constructionBot);
                foreach(var agent in arrivedCrew) CheckCandidate(agent);
                foreach(var agent in suited) CheckCandidate(agent);
            }
            void CheckCandidate(Agent agent)
            {
                if(!ChooseArrivalWorker(agent)) return;
                float score=(agent.Model.Root.position-apron).sqrMagnitude;
                if(score>=distance) return;
                distance=score;
                nearest=agent;
            }
            if(nearest==null) return;
            transfer.Worker=nearest;
            transfer.Cargo=item;
            if(nearest.Arrival!=null) FinishArrivalDuty(nearest,nearest.Arrival,Time.time);
            nearest.Route.Clear();
            nearest.HasDestination=false;
            nearest.HasWork=false;
            nearest.Speed=0f;
            transfer.LastWalk=Time.time;
            transfer.LastWalkPosition=nearest.Model.Root.position;
            if((nearest==constructionBot || nearest.Arrival!=null) && launchPad.transform.InverseTransformPoint(nearest.Model.Root.position).sqrMagnitude<18f*18f)
            {
                transfer.Leg=1;
                Vector3 start=launchPad.transform.InverseTransformPoint(nearest.Model.Root.position);
                nearest.Route.Enqueue(CargoDeckPoint(-16.4f,.54f,start.z));
                nearest.Route.Enqueue(CargoDeckPoint(-13.4f,.54f,10.8f+lane));
                nearest.Route.Enqueue(CargoDeckPoint(-7.5f,.52f,11.65f+lane*1.55f));
                nearest.Route.Enqueue(CargoDeckPoint(x,.52f,11.65f+lane*1.55f));
                nearest.Route.Enqueue(CargoDeckPoint(x,.52f,pickup));
            }
        }
        Agent worker=transfer.Worker;
        Vector3 spot=transfer.Storage;
        switch(transfer.Leg)
        {
            case 0:
                if(Vector3.Distance(worker.Model.Root.position,apron)<1.15f)
                {
                    worker.Route.Clear();
                    transfer.Leg=1;
                    worker.Route.Enqueue(apron);
                    QueuePadRamp(worker,x,false);
                    worker.Route.Enqueue(CargoDeckPoint(x,.52f,pickup));
                }
                else
                {
                    if(worker.Route.Count==0 && Time.time>=transfer.Retry && planFrame!=Time.frameCount)
                    {
                        transfer.Retry=Time.time+.33f;
                        planFrame=Time.frameCount;
                        FindStep(worker,apron,worker==constructionBot);
                    }
                    if(worker.Route.Count>0) Step(worker,.89f,true,worker==constructionBot);
                }
                return;
            case 1:
                if(WalkCargoDeck(transfer)) return;
                if(liftOwner!=null)
                {
                    if(liftOwner!=transfer || liftClock<4.55f)
                    {
                        if(liftOwner==transfer)
                        {
                            worker.HasWork=true;
                            worker.Task=1;
                            Animate(worker,0f,true,worker==constructionBot);
                        }
                        return;
                    }
                    worker.HasWork=false;
                    LoadWorkerHands(transfer);
                    liftOwner=null;
                }
                else
                {
                    liftOwner=transfer;
                    liftClock=0f;
                    transfer.Crate=CreateShippingCrate(rocket.root,transfer.Cargo.Contents);
                    transfer.Crate.localPosition=new Vector3(0,BayFloor,1.70f);
                    var ship=rocket.root.localScale;
                    transfer.Crate.localScale=Vector3.Scale(ShippingScale(transfer.Cargo.Contents),new Vector3(1f/ship.x,1f/ship.y,1f/ship.z));
                    return;
                }
                worker.Route.Enqueue(CargoDeckPoint(x,.52f,13f));
                worker.Route.Enqueue(CargoDeckPoint(x,.63f,17.8f));
                QueuePadRamp(worker,x,true);
                worker.Route.Enqueue(apron);
                transfer.Storage=ShippingPosition(lane);
                QueueStorageApproach(worker,transfer.Storage,apron,true);
                transfer.Leg=2;
                return;
            case 2:
                if(WalkCargoDeck(transfer)) return;
                var box=transfer.Cargo;
                var item=box.Contents;
                if(transfer.DropSince==0f)
                {
                    transfer.DropSince=Time.time;
                    transfer.Crate.SetParent(transform,true);
                    transfer.DropFrom=transfer.Crate.position;
                    transfer.DropScale=transfer.Crate.localScale;
                }
                float lower=Mathf.SmoothStep(0,1,(Time.time-transfer.DropSince)/1.25f);
                transfer.Crate.position=Vector3.Lerp(transfer.DropFrom,spot,lower);
                transfer.Crate.localScale=Vector3.Lerp(transfer.DropScale,ShippingScale(item),lower);
                if(lower<.999f) return;
                transfer.DropSince=0f;
                transfer.Crate.SetParent(transform,false);
                transfer.Crate.SetPositionAndRotation(spot,launchPad.transform.rotation);
                transfer.Crate.localScale=ShippingScale(item);
                if(item.Supply<0) deliveredCargo.Add(new DeliveredCargo
                {
                    Root=transfer.Crate, Name=item.Name, Description=item.Description, Flight=delivery.Flight,
                    Type=item.Kind==LunarDelivery.Category.Modules?"Модульный комплект":"Ресурсы и оборудование",
                    Quantity=box.Quantity, Mass=box.Mass, Number=box.Number, Image=item.Image, Module=item.Module
                });
                delivery.Deposit(box);
                if(item.Supply>=0)
                {
                    transfer.Crate.gameObject.SetActive(false);
                    Destroy(transfer.Crate.gameObject);
                }
                transfer.Crate=null;
                if(transfer.Cart!=null) transfer.Cart.gameObject.SetActive(false);
                if(worker.Arrival!=null)
                {
                    worker.Arrival.HasVisitedTerrain=true;
                    worker.Arrival.LeavingApron=false;
                }
                transfer.Cargo=delivery.NextCargo(transfers[0].Cargo,transfers[1].Cargo);
                if(transfer.Cargo!=null)
                {
                    QueueStorageApproach(worker,spot,apron,false);
                    QueuePadRamp(worker,x,false);
                    worker.Route.Enqueue(CargoDeckPoint(x,.52f,13f));
                    worker.Route.Enqueue(CargoDeckPoint(x,.52f,pickup));
                    transfer.Leg=1;
                }
                else transfer.Reset();
                return;
        }
    }

    void AnimateFreightLift()
    {
        if(liftOwner==null) return;
        liftClock+=Time.deltaTime;
        var transfer=liftOwner;
        float extension=Mathf.SmoothStep(0,1,liftClock/1.35f);
        float descent=Mathf.SmoothStep(0,1,(liftClock-1.35f)/1.45f);
        float height=Mathf.Lerp(BayFloor,LiftBottom,descent);
        cargoRamp.localPosition=new Vector3(0,height,2.5f);
        Vector3 onLift=new Vector3(0,height,Mathf.Lerp(1.70f,3.34f,extension));
        transfer.Crate.localPosition=onLift;
        float handoff=Mathf.SmoothStep(0,1,(liftClock-2.80f)/1.35f);
        var hand=transfer.Worker==constructionBot?transfer.Worker.Model.Tool.TransformPoint(new Vector3(0,-.145f,.24f)):
            transfer.Worker.Model.Root.TransformPoint(HeavyContainer(transfer.Cargo)?
                new Vector3(0,.21f,.74f):new Vector3(0,.82f,.48f));
        transfer.Crate.position=Vector3.Lerp(rocket.root.TransformPoint(onLift),hand,handoff);
        var ship=rocket.root.localScale;
        transfer.Crate.localScale=Vector3.Scale(ShippingScale(transfer.Cargo.Contents),new Vector3(1f/ship.x,1f/ship.y,1f/ship.z))*
            Mathf.Lerp(1f,.88f,handoff);
        cargoRamp.localPosition=new Vector3(0,Mathf.Lerp(height,BayFloor,Mathf.SmoothStep(0,1,(liftClock-4.15f)/.4f)),2.5f);
    }

    void LoadWorkerHands(Transfer transfer)
    {
        Vector3 handPosition=transfer.Crate.position;
        transfer.Crate.SetParent(transfer.Worker==constructionBot?transfer.Worker.Model.Tool:transfer.Worker.Model.Root,true);
        transfer.Crate.position=handPosition;
        if(transfer.Worker==constructionBot || !HeavyContainer(transfer.Cargo)) return;
        if(transfer.Cart==null) transfer.Cart=BuildCargoCart();
        transfer.Cart.SetParent(transfer.Worker.Model.Root,false);
        transfer.Cart.localPosition=new Vector3(0,.10f,.74f);
        transfer.Cart.localRotation=Quaternion.identity;
        transfer.Cart.gameObject.SetActive(true);
    }

    static bool HeavyContainer(LunarDelivery.Container box)=>box.Mass>=700;

    Transform BuildCargoCart()
    {
        var cart=LunarVehicleModels.Root(transform,"Cargo transfer trolley");
        AddShippingBox(cart,new Vector3(0,.06f,.05f),new Vector3(1.01f,.13f,.92f),1);
        for(int side=-1;side<=1;side+=2)
        for(int end=-1;end<=1;end+=2)
        {
            var wheel=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wheel.transform.SetParent(cart,false);
            wheel.transform.localPosition=new Vector3(side*.45f,-.025f,end*.39f);
            wheel.transform.localScale=new Vector3(.22f,.065f,.22f);
            wheel.transform.localRotation=Quaternion.Euler(0,0,90);
            var collider=wheel.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            wheel.GetComponent<Renderer>().sharedMaterial=deliveryMaterials("Freight corner castings",new Color(.17f,.22f,.28f));
        }
        AddShippingBox(cart,new Vector3(0,.33f,-.49f),new Vector3(.83f,.075f,.07f),1);
        return cart;
    }

    void QueuePadRamp(Agent worker,float x,bool leaving)
    {
        if(launchPad==fieldLanding)
        {
            for(int i=0;i<=6;i++)
            {
                float z=Mathf.Lerp(18f,31f,(leaving?i:6-i)/6f);
                worker.Route.Enqueue(Grounded(Local(launchPad,x,0,z)));
            }
            return;
        }
        bool fitted=launchPad.TryGetComponent(out LunarLandingPad pad);
        for(int i=0;i<=14;i++)
        {
            float t=(leaving?i:14-i)/14f;
            float z=Mathf.Lerp(18f,31f,t);
            Vector3 point=Local(launchPad,x,fitted?pad.RampHeightAt(x,z):.62f,z);
            point.y=Mathf.Max(point.y,Ground(point));
            worker.Route.Enqueue(point);
        }
    }

    bool WalkCargoDeck(Transfer transfer)
    {
        Agent worker=transfer.Worker;
        if(worker.Route.Count==0) return false;
        worker.OnRamp=true;
        bool rover=worker==constructionBot;
        Step(worker,rover?1.25f:transfer.Crate!=null?(HeavyContainer(transfer.Cargo)?.62f:.74f):1.02f,true,rover);
        worker.OnRamp=false;
        Vector3 current=worker.Model.Root.position;
        if((current-transfer.LastWalkPosition).sqrMagnitude>.09f)
        {
            transfer.LastWalkPosition=current;
            transfer.LastWalk=Time.time;
        }
        if(worker.Route.Count is >0 and <38 && Time.time-transfer.LastWalk>1.65f)
        {
            transfer.LastWalk=Time.time;
            Vector3 to=PressureCorridor.Horizontal(worker.Route.Peek()-current);
            Vector3 lateral=Vector3.Cross(Vector3.up,to);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 option=current+lateral*(side*1.35f)+to*.18f;
                var local=launchPad.transform.InverseTransformPoint(option);
                bool onDeck=local.x*local.x+local.z*local.z<18.5f*18.5f;
                option.y=onDeck?current.y:Ground(option);
                if(!CanAdvance(worker,current,option,false,true) ||
                    !IsOutsideClear(option,to,false,launchPad)) continue;
                Vector3[] pending=worker.Route.ToArray();
                worker.Route.Clear();
                worker.Route.Enqueue(option);
                foreach(Vector3 waypoint in pending) worker.Route.Enqueue(waypoint);
                break;
            }
        }
        if(transfer.Crate!=null && !rover)
            for(int i=2;i<4;i++)
            {
                worker.Model.Joints[i].localRotation=Quaternion.Euler(-35,0,0);
                worker.Model.Secondary[i].localRotation=Quaternion.Euler(-64,0,0);
            }
        return true;
    }

    void QueueStorageApproach(Agent worker,Vector3 spot,Vector3 apron,bool inbound)
    {
        Vector3 local=launchPad.transform.InverseTransformPoint(spot);
        float aisle=Mathf.Sign(local.x)*(Mathf.Abs(local.x)<10.5f?8.35f:12.70f);
        float apronZ=launchPad.transform.InverseTransformPoint(apron).z;
        Vector3 corner=Grounded(Local(launchPad,aisle,0,apronZ));
        Vector3 workingPoint=Grounded(Local(launchPad,aisle,0,local.z));
        if(inbound)
        {
            worker.Route.Enqueue(corner);
            worker.Route.Enqueue(workingPoint);
        }
        else
        {
            worker.Route.Enqueue(corner);
            worker.Route.Enqueue(apron);
        }
    }

    internal void ConsumeDeliveredModule(BuildingKind kind)
    {
        for(int i=0;i<deliveredCargo.Count;i++)
        {
            var cargo=deliveredCargo[i];
            if(cargo.Module!=kind || cargo.Root==null) continue;
            deliveredCargo.RemoveAt(i);
            cargo.Root.gameObject.SetActive(false);
            Destroy(cargo.Root.gameObject);
            return;
        }
    }

    readonly HashSet<int> occupiedFreightSlots=new HashSet<int>();

    Vector3 ShippingPosition(int lane)
    {
        int slot=0;
        occupiedFreightSlots.Clear();
        foreach(var cargo in deliveredCargo)
        {
            if(cargo.Root==null) continue;
            Vector3 local=launchPad.transform.InverseTransformPoint(cargo.Root.position);
            if(Mathf.Abs(local.x)>=9f && Mathf.Abs(local.x)<14f && local.z>=35f &&
                (local.x<0f)==(lane==0))
            {
                int row=Mathf.Max(0,Mathf.RoundToInt((local.z-35.7f)/1.78f));
                int column=Mathf.Abs(local.x)>10.5f?1:0;
                int index=row*2+column;
                occupiedFreightSlots.Add(index);
            }
        }
        while(occupiedFreightSlots.Contains(slot)) slot++;
        int bay=slot;
        float x=(lane==0?-1f:1f)*(9.6f+bay%2*1.85f);
        float z=35.7f+(bay/2)*1.78f;
        return Grounded(Local(launchPad,x,0,z));
    }

    void AbortCargoTransfer()
    {
        liftOwner=null;
        liftClock=0;
        ResetPassengerAccess();
        foreach(var transfer in transfers)
        {
            if(transfer.Worker!=null)
            {
                transfer.Worker.Route.Clear();
                transfer.Worker.OnRamp=false;
            }
            if(transfer.Crate!=null) Destroy(transfer.Crate.gameObject);
            if(transfer.Cart!=null) transfer.Cart.gameObject.SetActive(false);
            transfer.Reset();
        }
    }

    internal bool TryPickCargo(Ray ray,float limit,out DeliveredCargo result)
    {
        result=null;
        foreach(var crate in deliveredCargo)
        {
            if(crate.Root==null) continue;
            var bounds=new Bounds(crate.Root.position+Vector3.up*.45f,new Vector3(1.68f,1.35f,1.68f));
            if(!bounds.IntersectRay(ray,out float d) || d>=limit) continue;
            limit=d;
            result=crate;
        }
        return result!=null;
    }

    static Vector3 ShippingScale(LunarDelivery.Cargo item)=>
        item.Kind==LunarDelivery.Category.Modules?new Vector3(1.44f,1.12f,1.22f):new Vector3(1.1f,.82f,1f);

    Transform CreateShippingCrate(Transform parent,LunarDelivery.Cargo cargo)
    {
        if(shippingMesh==null)
        {
            shippingMaterials=new[]{
                deliveryMaterials("Freight alloy",new Color(.46f,.52f,.56f)),
                deliveryMaterials("Freight corner castings",new Color(.17f,.22f,.28f)),
                deliveryMaterials("Freight inventory band",new Color(.12f,.63f,.60f))};
            var shape=new ExpeditionMesh(3);
            shape.Box(0,new Vector3(0,.47f,0),new Vector3(1f,.94f,.85f),Quaternion.identity);
            for(int x=-1;x<=1;x+=2)
            for(int z=-1;z<=1;z+=2)
            {
                shape.Box(1,new Vector3(x*.45f,.47f,z*.37f),new Vector3(.13f,1f,.14f),Quaternion.identity);
                shape.Box(1,new Vector3(x*.42f,.94f,z*.36f),new Vector3(.21f,.11f,.19f),Quaternion.identity);
            }
            shape.Box(1,new Vector3(0,.55f,-.443f),new Vector3(.3f,.105f,.06f),Quaternion.identity);
            for(int face=-1;face<=1;face+=2)
            {
                shape.Box(2,new Vector3(0,.27f,face*.433f),new Vector3(.62f,.12f,.025f),Quaternion.identity);
                shape.Box(2,new Vector3(face*.507f,.27f,0),new Vector3(.025f,.12f,.57f),Quaternion.identity);
            }
            shippingMesh=shape.Build("Reusable freight container");
        }
        var root=new GameObject(cargo.Name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
        root.SetParent(parent,false);
        var palette=shippingMaterials;
        Mesh mesh=shippingMesh;
        if(cargo.Supply>=0 && cargo.Supply<supplyMeshes.Length)
        {
            int supply=cargo.Supply;
            palette=resourceShippingMaterials[supply] ??= new[]{
                shippingMaterials[0],shippingMaterials[1],
                deliveryMaterials("Resource freight band "+supply,LunarDelivery.ContainerTint(cargo))};
            mesh=supplyMeshes[supply] ??= BuildSupplyMesh(supply);
            if(supplyLabels[supply]==null)
            {
                var label=deliveryMaterials(LunarDelivery.SupplyArtwork(supply)+" marker",Color.white);
                label.SetTexture("_BaseMap",Resources.Load<Texture2D>("Sideport/"+LunarDelivery.SupplyArtwork(supply)+"Label"));
                supplyLabels[supply]=label;
            }
            var plate=GameObject.CreatePrimitive(PrimitiveType.Quad);
            plate.transform.SetParent(root,false);
            plate.transform.localPosition=new Vector3(0,.36f,-.455f);
            plate.transform.localScale=new Vector3(.68f,.19f,1);
            var collider=plate.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            plate.GetComponent<Renderer>().sharedMaterial=supplyLabels[supply];
        }
        root.GetComponent<MeshFilter>().sharedMesh=mesh;
        root.GetComponent<MeshRenderer>().sharedMaterials=palette;
        root.localScale=ShippingScale(cargo);
        return root;
    }

    static Mesh BuildSupplyMesh(int supply)
    {
        var shape=new ExpeditionMesh(3);
        if(supply==0)
        {
            shape.Box(0,new Vector3(0,.44f,0),new Vector3(1,.88f,.84f),Quaternion.identity);
            shape.Box(1,new Vector3(0,.88f,0),new Vector3(1.02f,.075f,.88f),Quaternion.identity);
            for(int side=-1;side<=1;side+=2)
                shape.Box(1,new Vector3(side*.36f,.46f,-.423f),new Vector3(.09f,.83f,.046f),Quaternion.identity);
        }
        else
        {
            int tanks=supply==1?2:3;
            float pitch=.84f/tanks, radius=pitch*.44f;
            for(int i=0;i<tanks;i++)
            {
                var foot=new Vector3((i-(tanks-1)*.5f)*pitch,.1f,0);
                shape.Tube(supply==1?2:0,foot,foot+Vector3.up*.62f,radius,radius,14);
                shape.Tube(supply==1?2:0,foot+Vector3.up*.62f,foot+Vector3.up*.78f,radius,radius*.43f,14);
                shape.Tube(1,foot+Vector3.up*.78f,foot+Vector3.up*.85f,radius*.36f,radius*.36f,8);
            }
            for(int side=-1;side<=1;side+=2)
            for(int end=-1;end<=1;end+=2)
                shape.Box(1,new Vector3(side*.47f,.47f,end*.40f),new Vector3(.07f,.94f,.075f),Quaternion.identity);
            for(int level=0;level<2;level++)
            for(int side=-1;side<=1;side+=2)
            {
                float y=.04f+level*.86f;
                shape.Box(1,new Vector3(0,y,side*.4f),new Vector3(1,.08f,.08f),Quaternion.identity);
                shape.Box(1,new Vector3(side*.47f,y,0),new Vector3(.07f,.08f,.84f),Quaternion.identity);
            }
        }
        return shape.Build("Resource freight "+supply);
    }

    void AddShippingBox(Transform parent,Vector3 position,Vector3 size,int shade)
    {
        var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.transform.SetParent(parent,false);
        part.transform.localPosition=position;
        part.transform.localScale=size;
        var collider=part.GetComponent<Collider>();
        collider.enabled=false;
        Destroy(collider);
        part.GetComponent<Renderer>().sharedMaterial=deliveryMaterials(shade==0?"Hatch ceramic":"Cargo lift alloy",
            shade==0?new Color(.66f,.70f,.74f):new Color(.26f,.34f,.38f));
    }

    void OnDestroy()
    {
        if(fieldDefinition!=null) Destroy(fieldDefinition);
        if(shippingMesh!=null) Destroy(shippingMesh);
        foreach(var supply in supplyMeshes) if(supply!=null) Destroy(supply);
        if(dustMaterial!=null) Destroy(dustMaterial);
    }
}
