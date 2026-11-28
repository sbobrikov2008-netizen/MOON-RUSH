using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed partial class LunarColonyOperations
{
    internal sealed class DeliveredCargo
    {
        internal string Name, Description, Type, Flight;
        internal int Quantity, Mass;
        internal Texture Image;
        internal Transform Root;
    }

    LunarDelivery delivery;
    Func<string,Color,Material> deliveryMaterials;
    readonly List<DeliveredCargo> deliveredCargo=new List<DeliveredCargo>();
    Transform cargoDoor, cargoRamp;
    sealed class Transfer
    {
        internal Agent Worker;
        internal LunarDelivery.Cargo Cargo;
        internal Transform Crate;
        internal int Leg;
        internal float Retry;
        internal void Reset()
        {
            Worker=null; Cargo=null; Crate=null; Leg=0;
        }
    }
    readonly Transfer[] transfers={new Transfer(),new Transfer()};
    bool WorkingCargo(Agent agent) => agent!=null && (transfers[0].Worker==agent || transfers[1].Worker==agent);
    Mesh shippingMesh;
    Material[] shippingMaterials;

    bool LandingZoneFree(BuildingInstance pad)
    {
        Vector3 center=pad.transform.position;
        foreach(var rover in rovers)
            if(rover!=null && Vector3.Distance(rover.Model.Root.position,center)<12f) return false;
        foreach(var walker in suited)
            if(walker!=null && Vector3.Distance(walker.Model.Root.position,center)<8f) return false;
        foreach(var item in buildings)
        {
            if(item==null || item==pad) continue;
            if(item.TryGetComponent(out PressureCorridor corridor))
            {
                var route=corridor.Route;
                for(int i=1;i<route.Count;i++)
                    if(PressureCorridor.DistanceToSegment(center,route[i-1],route[i])<7f) return false;
                continue;
            }
            Vector3 delta=item.transform.position-center;
            delta.y=0f;
            if(delta.magnitude<item.Definition.footprintRadius+7f) return false;
        }
        return true;
    }

    void TickCargoTransfer()
    {
        if(cargoDoor==null)
        {
            cargoDoor=LunarVehicleModels.Root(rocket.root,"Cargo hatch hinge");
            AddShippingBox(cargoDoor,new Vector3(0,0,.055f),new Vector3(1.5f,1.45f,.12f),0);
            cargoDoor.localPosition=new Vector3(0,2.4f,2.29f);
            cargoRamp=LunarVehicleModels.Root(rocket.root,"Cargo lift");
            AddShippingBox(cargoRamp,new Vector3(0,.05f,.5f),new Vector3(1.7f,.15f,1.12f),1);
            cargoRamp.localPosition=new Vector3(0,.11f,2.6f);
        }
        bool unloading=delivery.State==LunarDelivery.Stage.Unloading;
        float open=unloading?Mathf.SmoothStep(0,1,delivery.Elapsed/1.6f):
            delivery.State==LunarDelivery.Stage.Departure?Mathf.SmoothStep(1,0,delivery.Elapsed/HatchCloseSeconds):0f;
        cargoDoor.localRotation=Quaternion.Euler(-100f*open,0,0);
        cargoRamp.localScale=Vector3.one*Mathf.Max(.01f,open);
        cargoRamp.gameObject.SetActive(open>.03f);
        if(!unloading || open<.99f) return;

        for(int lane=0;lane<transfers.Length;lane++) TickCargoWorker(lane);
        if(delivery.Delivered>=delivery.Containers && transfers[0].Worker==null && transfers[1].Worker==null &&
            delivery.Elapsed>=3f)
            delivery.Depart();
    }

    void TickCargoWorker(int lane)
    {
        Transfer transfer=transfers[lane];
        float x=lane==0?-1.02f:1.02f;
        Vector3 apron=Grounded(Local(launchPad,x,0,LunarLandingPad.RampFootprint.yMax+2f));

        if(transfer.Worker==null)
        {
            if(Time.time<transfer.Retry) return;
            transfer.Retry=Time.time+.55f;
            var item=delivery.NextCargo(transfers[0].Cargo,transfers[1].Cargo);
            if(item==null) return;
            Agent nearest=null;
            float distance=float.PositiveInfinity;
            foreach(var agent in suited)
            {
                if(agent==null || agent.OnRamp || WorkingCargo(agent)) continue;
                float score=(agent.Model.Root.position-apron).sqrMagnitude;
                if(score>=distance) continue;
                distance=score; nearest=agent;
            }
            if(nearest==null) return;
            transfer.Worker=nearest;
            transfer.Cargo=item;
            nearest.Route.Clear();
            nearest.HasDestination=false;
            nearest.HasWork=false;
            nearest.Speed=0f;
        }
        Agent worker=transfer.Worker;
        Vector3 spot=ShippingPosition(lane);
        switch(transfer.Leg)
        {
            case 0:
                if(Vector3.Distance(worker.Model.Root.position,apron)<1.15f)
                {
                    worker.Route.Clear();
                    transfer.Leg=1;
                    worker.Route.Enqueue(apron);
                    QueuePadRamp(worker,x,false);
                    worker.Route.Enqueue(Local(launchPad,x,.52f,5.2f));
                }
                else
                {
                    if(worker.Route.Count==0 && Time.time>=transfer.Retry && planFrame!=Time.frameCount)
                    {
                        transfer.Retry=Time.time+.33f;
                        planFrame=Time.frameCount;
                        FindStep(worker,apron,false);
                    }
                    if(worker.Route.Count>0) Step(worker,.89f,true,false);
                }
                return;
            case 1:
                if(WalkCargoDeck(transfer)) return;
                transfer.Crate=CreateShippingCrate(worker.Model.Root,transfer.Cargo);
                transfer.Crate.localPosition=new Vector3(0,.82f,.48f);
                transfer.Crate.localScale*=.68f;
                worker.Route.Enqueue(Local(launchPad,x,.52f,8f));
                worker.Route.Enqueue(new Vector3(spot.x,launchPad.transform.position.y+.54f,spot.z));
                transfer.Leg=2;
                return;
            case 2:
                if(WalkCargoDeck(transfer)) return;
                var item=transfer.Cargo;
                transfer.Crate.SetParent(transform,false);
                transfer.Crate.SetPositionAndRotation(spot,launchPad.transform.rotation);
                transfer.Crate.localScale=ShippingScale(item);
                deliveredCargo.Add(new DeliveredCargo
                {
                    Root=transfer.Crate, Name=item.Name, Description=item.Description, Flight=delivery.Flight,
                    Type=item.Kind==LunarDelivery.Category.Modules?"Модульный комплект":"Ресурсы и оборудование",
                    Quantity=item.Count, Mass=item.Count*item.Kilograms, Image=item.Image
                });
                transfer.Crate=null;
                delivery.Deposit(item);
                transfer.Cargo=delivery.NextCargo(transfers[0].Cargo,transfers[1].Cargo);
                if(transfer.Cargo!=null)
                {
                    worker.Route.Enqueue(Local(launchPad,x,.52f,8f));
                    worker.Route.Enqueue(Local(launchPad,x,.52f,5.2f));
                    transfer.Leg=1;
                }
                else
                {
                    transfer.Leg=3;
                    worker.Route.Enqueue(Local(launchPad,x,.63f,17.8f));
                    QueuePadRamp(worker,x,true);
                    worker.Route.Enqueue(apron);
                }
                return;
            default:
                if(WalkCargoDeck(transfer)) return;
                transfer.Reset();
                return;
        }
    }

    void QueuePadRamp(Agent worker,float x,bool leaving)
    {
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
        Step(worker,transfer.Crate!=null?.74f:1.02f,true,false);
        worker.OnRamp=false;
        if(transfer.Crate!=null)
            for(int i=2;i<4;i++)
            {
                worker.Model.Joints[i].localRotation=Quaternion.Euler(-35,0,0);
                worker.Model.Secondary[i].localRotation=Quaternion.Euler(-64,0,0);
            }
        return true;
    }

    Vector3 ShippingPosition(int lane)
    {
        int slot=0;
        foreach(var cargo in deliveredCargo)
        {
            if(cargo.Root==null) continue;
            Vector3 local=launchPad.transform.InverseTransformPoint(cargo.Root.position);
            if(Mathf.Abs(local.x)>=9f && Mathf.Abs(local.x)<14f && local.z>=3f && local.z<11f &&
                (local.x<0f)==(lane==0)) slot++;
        }
        int bay=slot%10;
        float x=(lane==0?-1f:1f)*(9.6f+bay%2*1.85f);
        float z=3.2f+(bay/2)*1.78f;
        return Local(launchPad,x,.54f+(slot/10)*1.20f,z);
    }

    void AbortCargoTransfer()
    {
        foreach(var transfer in transfers)
        {
            if(transfer.Worker!=null)
            {
                transfer.Worker.Route.Clear();
                transfer.Worker.OnRamp=false;
            }
            if(transfer.Crate!=null) Destroy(transfer.Crate.gameObject);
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
            shape.Box(2,new Vector3(.21f,.27f,-.436f),new Vector3(.27f,.085f,.025f),Quaternion.identity);
            shippingMesh=shape.Build("Reusable freight container");
        }
        var root=new GameObject(cargo.Name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
        root.SetParent(parent,false);
        root.GetComponent<MeshFilter>().sharedMesh=shippingMesh;
        root.GetComponent<MeshRenderer>().sharedMaterials=shippingMaterials;
        root.localScale=ShippingScale(cargo);
        return root;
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
        if(shippingMesh!=null) Destroy(shippingMesh);
        if(dustMaterial!=null) Destroy(dustMaterial);
    }
}
