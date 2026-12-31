using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed partial class LunarColonyOperations
{
    const float CrashDescentSeconds=4.6f;
    readonly Transform[] impactShards=new Transform[24];
    readonly Vector3[] shardVelocity=new Vector3[24];
    readonly bool[] settledShards=new bool[24];
    readonly Transform[] nextWreck=new Transform[9];
    Material scorchedPlating, heatShield;
    Vector3 impactPoint;
    float impactTime=-99f;
    Transform crashFire;
    Light crashFlash;
    internal Action<LunarDelivery.CrashReport> CrashRecorded;
    internal Action<Vector3> PadCollisionImpact;
    Transform collisionRocket;
    BuildingInstance collisionPad;
    readonly Dictionary<Transform,string> wrecks=new Dictionary<Transform,string>();

    internal string WreckDescription(Transform root) => root!=null && wrecks.TryGetValue(root,out string text)?text:"";

    internal bool RemoveWreck(Transform root)
    {
        if(root==null || !wrecks.Remove(root)) return false;
        root.gameObject.SetActive(false);
        Destroy(root.gameObject);
        return true;
    }

    internal bool OccupiesWreck(Vector3 point,float radius)
    {
        foreach(var wreck in wrecks.Keys)
            for(int i=0;i<wreck.childCount;i++)
            {
                Transform piece=wreck.GetChild(i);
                float clearance=radius+Mathf.Max(Mathf.Max(piece.localScale.x,piece.localScale.z),piece.localScale.y*2f)*.5f;
                if(Vector3.ProjectOnPlane(piece.position-point,Vector3.up).sqrMagnitude<clearance*clearance) return true;
            }
        return false;
    }
    float collisionStarted;

    void BeginPadCollision(BuildingInstance pad)
    {
        earthMission.BeginCrash();
        collisionPad=pad;
        impactPoint=pad.transform.position;
        collisionStarted=Time.time;
        var incoming=models.Rocket(transform);
        collisionRocket=incoming.root;
        incoming.exhaust.gameObject.SetActive(false);
        TickPadCollision();
    }

    void TickPadCollision()
    {
        float t=Mathf.Clamp01((Time.time-collisionStarted)/CrashDescentSeconds);
        collisionRocket.position=impactPoint+Vector3.up*(180f*(1f-t*t));
        if(t<1f) return;
        collisionRocket.gameObject.SetActive(false);
        Destroy(collisionRocket.gameObject);
        collisionRocket=null;
        string landedLoss;
        if(collisionPad==launchPad && delivery!=earthMission)
        {
            bool Aboard(LunarDelivery.Passenger passenger)=>
                !arrivedCrew.Exists(agent=>agent.Passenger==passenger && !agent.Disembarking);
            for(int i=arrivedCrew.Count-1;i>=0;i--)
            {
                var agent=arrivedCrew[i];
                if(!agent.Disembarking || !delivery.CrewManifest.Contains(agent.Passenger)) continue;
                Destroy(agent.Model.Root.gameObject);
                arrivedCrew.RemoveAt(i);
            }
            landedLoss=delivery.RecordCollisionLosses(Aboard).Losses;
            AbortCargoTransfer();
            ClearRocket();
            launchPad=null;
            delivery=earthMission;
        }
        else
        {
            var parked=parkedExpeditions.Find(entry=>entry.pad==collisionPad);
            landedLoss=RemoveParkedExpedition(parked.root)?
                "На площадке уничтожена разгруженная ракета Starship. Её экипаж и груз уже были доставлены.":
                "Вторая ракета была убрана с площадки после начала аварийного снижения.";
        }
        collisionPad=null;
        var incomingLoss=earthMission.RecordCollisionLosses();
        var report=new LunarDelivery.CrashReport(incomingLoss.Flight,
            "Аварийное столкновение на посадочной площадке.\n"+incomingLoss.Losses+"\n\n"+landedLoss);
        CreateCrashImpact(report);
        PadCollisionImpact?.Invoke(impactPoint);
        CrashRecorded?.Invoke(report);
    }

    void StartEmergencyDescent()
    {
        delivery.BeginCrash();
        impactPoint=EmergencyImpactSite();
        rocket.root.gameObject.SetActive(true);
        TickCrashDescent();
    }

    internal Vector3 EmergencyImpactSite()
    {
        Vector3 size=terrain.terrainData.size;
        Vector3 origin=terrain.transform.position;
        Vector3 fallback=Grounded(origin+new Vector3(size.x*.51f,0,size.z*.47f));
        // Place the wreck in an open part of the valley without changing the terrain.
        for(int i=0;i<32;i++)
        {
            float a=i*2.399963f, radius=44f+i*4.2f;
            var site=Grounded(origin+new Vector3(size.x*.5f+Mathf.Cos(a)*radius,0,size.z*.5f+Mathf.Sin(a)*radius));
            bool clear=true;
            foreach(var building in buildings)
            {
                if(building==null) continue;
                if(Vector3.Distance(site,building.transform.position)<building.Definition.footprintRadius+26f)
                { clear=false; break; }
            }
            if(!clear || !IsOutsideClear(site,Vector3.forward,false,null)) continue;
            return site;
        }
        return fallback;
    }

    void TickCrashDescent()
    {
        float t=Mathf.Clamp01(delivery.Elapsed/CrashDescentSeconds);
        if(t>=1f)
        {
            ClearRocket();
            var loss=delivery.RecordCrash();
            if(loss!=null)
            {
                var report=new LunarDelivery.CrashReport(loss.Flight,
                    "Starship не смогла безопасно приземлиться: нет свободной посадочной площадки.\n"+loss.Losses);
                CreateCrashImpact(report);
                CrashRecorded?.Invoke(report);
            }
            return;
        }
        rocket.root.position=impactPoint+new Vector3(-64f*(1f-t),204f*(1f-t*t),0);
        rocket.root.rotation=Quaternion.Euler(0,0,-Mathf.SmoothStep(12f,63f,t));
        rocket.exhaust.gameObject.SetActive(t<.85f && Mathf.Repeat(t*11f,1f)>.22f);
        foreach(var leg in rocket.legs) leg.localRotation=Quaternion.Euler(78,0,0);
    }

    void PrepareFlightEffects()
    {
        // The impact frame only moves already-created renderers and emits into the shared dust pool.
        transportRocket=rocket=models.Rocket(transform);
        rocket.root.gameObject.SetActive(false);
        scorchedPlating=deliveryMaterials("Scorched carrier plating",new Color(.23f,.22f,.21f));
        heatShield=deliveryMaterials("Broken heat shield",new Color(.075f,.072f,.071f));
        for(int i=0;i<impactShards.Length;i++)
        {
            impactShards[i]=CrashPart("Reusable lunar impact fragment",i%3==0?PrimitiveType.Sphere:PrimitiveType.Cube,
                i%3==0?heatShield:scorchedPlating);
            impactShards[i].gameObject.SetActive(false);
        }

        Material glow=deliveryMaterials("Impact fire",new Color(1f,.31f,.07f));
        glow.EnableKeyword("_EMISSION");
        glow.SetColor("_EmissionColor",new Color(1f,.32f,.04f)*1.8f);
        crashFire=CrashPart("Short burst of impact fire",PrimitiveType.Sphere,glow);
        crashFlash=crashFire.gameObject.AddComponent<Light>();
        crashFlash.type=LightType.Point;
        crashFlash.color=new Color(1f,.65f,.27f);
        crashFlash.range=43f;
        crashFlash.shadows=LightShadows.None;
        crashFire.gameObject.SetActive(false);

        PrepareWreck();
        EnsureDust();
        WarmFlightShaders();
    }

    void WarmFlightShaders()
    {
        var variants=new ShaderVariantCollection();
        Add(scorchedPlating.shader,PassType.ScriptableRenderPipeline);
        Add(scorchedPlating.shader,PassType.ScriptableRenderPipeline,"_EMISSION");
        if(dustMaterial!=null) Add(dustMaterial.shader,PassType.Normal);
        variants.WarmUp();
        Destroy(variants);

        void Add(Shader shader,PassType pass,params string[] keywords)
        {
            if(shader==null) return;
            try { variants.Add(new ShaderVariantCollection.ShaderVariant(shader,pass,keywords)); }
            catch(ArgumentException) { /* The active renderer can strip optional passes and variants. */ }
        }
    }

    void PrepareWreck()
    {
        for(int i=0;i<nextWreck.Length;i++)
        {
            var piece=CrashPart("Prepared carrier wreck",i%2==0?PrimitiveType.Cylinder:PrimitiveType.Cube,
                i%3==0?heatShield:scorchedPlating);
            piece.gameObject.SetActive(false);
            nextWreck[i]=piece;
        }
    }

    internal void RecordShuttleImpact(Vector3 point,LunarDelivery.CrashReport report)
    {
        impactPoint=point;
        CreateCrashImpact(report);
    }

    void CreateCrashImpact(LunarDelivery.CrashReport report)
    {
        impactTime=Time.time;
        if(nextWreck[0]==null) PrepareWreck();
        var root=LunarVehicleModels.Root(transform,"Обломки ракеты · "+report.Flight);
        root.position=impactPoint;
        wrecks.Add(root,report.Losses);
        var rng=new System.Random(delivery.Number*31+233);
        for(int i=0;i<nextWreck.Length;i++)
        {
            float a=(float)(rng.NextDouble()*Math.PI*2), radius=2.4f+i*1.76f;
            var position=Grounded(impactPoint+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));
            var piece=nextWreck[i];
            piece.SetParent(root,false);
            piece.SetPositionAndRotation(position+Vector3.up*.58f,Quaternion.Euler(71+i*4,36*i,15+i*13));
            piece.localScale=new Vector3(1.15f+(i%3)*.55f,i<3?3.45f:1.14f,1.3f+(i%2)*.68f);
            piece.gameObject.SetActive(true);
        }
        Array.Clear(nextWreck,0,nextWreck.Length);
        for(int i=0;i<impactShards.Length;i++)
        {
            var shard=impactShards[i];
            float angle=(float)(rng.NextDouble()*Math.PI*2), speed=2f+(float)rng.NextDouble()*8f;
            shardVelocity[i]=new Vector3(Mathf.Cos(angle)*speed,1.4f+(float)rng.NextDouble()*3.7f,Mathf.Sin(angle)*speed);
            settledShards[i]=false;
            shard.position=impactPoint+Vector3.up*1.1f;
            shard.localScale=Vector3.one*(.12f+(float)rng.NextDouble()*.51f);
            shard.gameObject.SetActive(true);
        }

        crashFire.position=impactPoint+Vector3.up*2.9f;
        crashFire.localScale=Vector3.one*7f;
        crashFlash.intensity=14f;
        crashFire.gameObject.SetActive(true);
        EmitImpactDust(impactPoint);
    }

    Transform CrashPart(string title,PrimitiveType type,Material material)
    {
        var part=GameObject.CreatePrimitive(type);
        part.name=title;
        part.transform.SetParent(transform,false);
        var collider=part.GetComponent<Collider>();
        collider.enabled=false;
        Destroy(collider);
        part.GetComponent<Renderer>().sharedMaterial=material;
        return part.transform;
    }

    void TickCrashEffects()
    {
        if(impactTime<0f) return;
        float age=Time.time-impactTime;
        if(crashFire!=null && crashFire.gameObject.activeSelf)
        {
            if(age>=.62f) crashFire.gameObject.SetActive(false);
            else
            {
                crashFire.localScale=Vector3.one*Mathf.Lerp(7f,.5f,age/.62f);
                crashFlash.intensity=Mathf.Lerp(14f,0f,age/.62f);
            }
        }
        for(int i=0;i<impactShards.Length;i++)
        {
            var shard=impactShards[i];
            if(shard==null || settledShards[i]) continue;
            Vector3 next=impactPoint+Vector3.up*1.1f+shardVelocity[i]*age-Vector3.up*(.81f*age*age);
            float floor=Ground(next)+.13f;
            if(next.y<=floor)
            {
                settledShards[i]=true;
                next.y=floor;
            }
            shard.SetPositionAndRotation(next,Quaternion.Euler(age*(76+i),age*49f,age*(110-i)));
        }
        if(age>9f) impactTime=-99f;
    }
}
