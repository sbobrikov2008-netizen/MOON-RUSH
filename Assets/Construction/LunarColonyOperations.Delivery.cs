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
    Transform automaticCrate;
    LunarDelivery.Container automaticBox;
    float freightReadyAt;
    const float BayFloor=2.79f;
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
        if(constructionBot==null ||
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
        PrepareArrivalCrew(unloading);
        if(unloading && freightStart<0f) freightStart=delivery.Elapsed;
        float freight=freightStart>=0f?Mathf.Max(0f,delivery.Elapsed-freightStart):0f;
        float open=unloading?Mathf.SmoothStep(0,1,freight/.95f):
            delivery.State==LunarDelivery.Stage.Departure?1f-Mathf.SmoothStep(0,1,(delivery.Elapsed-.45f)/.92f):0f;
        cargoDoor.localPosition=Vector3.up*(1.72f*open);
        float extend=unloading?Mathf.SmoothStep(0,1,(freight-.95f)/.70f):
            delivery.State==LunarDelivery.Stage.Departure?1f-Mathf.SmoothStep(0,1,delivery.Elapsed/.45f):0f;
        cargoRamp.localPosition=new Vector3(0,BayFloor,1.27f+extend*1.23f);
        cargoRamp.localScale=new Vector3(1,1,Mathf.Max(.01f,extend));
        cargoRamp.gameObject.SetActive(extend>.01f);
        if(!unloading || extend<.999f) return;
        TickAutomaticFreight();
        if(delivery.Delivered>=delivery.Containers && delivery.Elapsed>=3f && ArrivalCrewClear())
            delivery.Depart();
    }

    void TickAutomaticFreight()
    {
        if(Time.time<freightReadyAt) return;
        if(automaticCrate!=null)
        {
            var box=automaticBox;
            var item=box.Contents;
            if(item.Supply>=0)
            {
                automaticCrate.gameObject.SetActive(false);
                Destroy(automaticCrate.gameObject);
            }
            else
            {
                deliveredCargo.Add(new DeliveredCargo
                {
                    Root=automaticCrate, Name=item.Name, Description=item.Description, Flight=delivery.Flight,
                    Type=item.Module.HasValue?"Модульный комплект":"Оборудование",
                    Quantity=box.Quantity, Mass=box.Mass, Number=box.Number, Image=item.Image, Module=item.Module
                });
            }
            delivery.Deposit(box);
            if(item.Robot && constructionBot==null)
            {
                constructionBot=new Agent { Model=models.Rover(transform) };
                constructionBot.Model.Root.gameObject.name="Луноход-монтажник";
                constructionBot.Model.Root.position=Grounded(Local(launchPad,-10,0,10));
            }
            automaticCrate=null;
            automaticBox=null;
        }

        var next=delivery.NextCargo();
        if(next==null) return;
        if(!TryFreightPosition(out Vector3 spot))
        {
            freightReadyAt=Time.time+1f;
            return;
        }
        automaticBox=next;
        automaticCrate=CreateShippingCrate(transform,next.Contents);
        automaticCrate.SetPositionAndRotation(spot,launchPad.transform.rotation);
        freightReadyAt=Time.time+.7f;
    }

    bool TryFreightPosition(out Vector3 spot)
    {
        float start=delivery.Small?13f:23f;
        const int slots=48;
        for(int attempt=0;attempt<slots;attempt++)
        {
            int slot=(delivery.Delivered+attempt)%slots;
            int side=slot%2==0?-1:1, column=slot/2%2, row=slot/4;
            float pitch=2.5f;
            float z=((row+1)/2)*(row%2==0?-pitch:pitch);
            spot=Grounded(Local(launchPad,side*(start+column*pitch),0,z));
            int hits=Physics.OverlapCapsuleNonAlloc(spot+Vector3.up*.6f,spot+Vector3.up*.8f,1f,
                movementHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bool blocked=hits>=movementHits.Length;
            for(int i=0;i<hits && !blocked;i++)
                blocked=movementHits[i]!=null && !(movementHits[i] is TerrainCollider);
            if(blocked || !IsOutsideClear(spot,Vector3.forward,false,null)) continue;
            if(constructionBot!=null && Vector3.Distance(spot,constructionBot.Model.Root.position)<4.5f) continue;
            foreach(var cargo in deliveredCargo)
            {
                if(cargo.Root==null) continue;
                Vector3 offset=Vector3.ProjectOnPlane(cargo.Root.position-spot,Vector3.up);
                if(offset.sqrMagnitude<4f) { blocked=true; break; }
            }
            if(blocked) continue;
            foreach(var parked in parkedExpeditions)
            {
                if(parked.root==null) continue;
                Vector3 offset=Vector3.ProjectOnPlane(parked.root.position-spot,Vector3.up);
                if(offset.sqrMagnitude<144f) {blocked=true;break;}
            }
            if(!blocked) return true;
        }
        spot=default;
        return false;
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

    void AbortCargoTransfer()
    {
        if(automaticCrate!=null) Destroy(automaticCrate.gameObject);
        automaticCrate=null;
        automaticBox=null;
        freightReadyAt=0f;
        ResetPassengerAccess();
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
