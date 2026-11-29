using System;
using UnityEngine;

internal sealed partial class LunarColonyOperations
{
    const float CrashDescentSeconds=4.6f;
    readonly Transform[] impactShards=new Transform[24];
    readonly Vector3[] shardVelocity=new Vector3[24];
    readonly bool[] settledShards=new bool[24];
    Vector3 impactPoint;
    float impactTime=-99f;
    Transform crashFire;
    Light crashFlash;
    internal Action<LunarDelivery.CrashReport,Vector3> CrashRecorded;

    void StartEmergencyDescent()
    {
        delivery.BeginCrash();
        if(rocket.root==null) rocket=models.Rocket(transform);
        Vector3 size=terrain.terrainData.size;
        Vector3 origin=terrain.transform.position;
        impactPoint=Grounded(origin+new Vector3(size.x*.51f,0,size.z*.47f));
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
            impactPoint=site;
            break;
        }
        rocket.root.gameObject.SetActive(true);
        TickCrashDescent();
    }

    void TickCrashDescent()
    {
        float t=Mathf.Clamp01(delivery.Elapsed/CrashDescentSeconds);
        if(t>=1f)
        {
            ClearRocket();
            CreateCrashImpact();
            var report=delivery.RecordCrash();
            if(report!=null) CrashRecorded?.Invoke(report,impactPoint);
            return;
        }
        rocket.root.position=impactPoint+new Vector3(-64f*(1f-t),204f*(1f-t*t),0);
        rocket.root.rotation=Quaternion.Euler(0,0,-Mathf.SmoothStep(12f,63f,t));
        rocket.exhaust.gameObject.SetActive(t<.85f && Mathf.Repeat(t*11f,1f)>.22f);
        foreach(var leg in rocket.legs) leg.localRotation=Quaternion.Euler(78,0,0);
    }

    void CreateCrashImpact()
    {
        impactTime=Time.time;
        var rng=new System.Random(delivery.Number*31+233);
        Material metal=deliveryMaterials("Scorched carrier plating",new Color(.23f,.22f,.21f));
        Material tile=deliveryMaterials("Broken heat shield",new Color(.075f,.072f,.071f));
        for(int i=0;i<9;i++)
        {
            float a=(float)(rng.NextDouble()*Math.PI*2), radius=2.4f+i*1.76f;
            var position=Grounded(impactPoint+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));
            var piece=CrashPart("Selena wreck · "+delivery.Flight, i%2==0?PrimitiveType.Cylinder:PrimitiveType.Cube,i%3==0?tile:metal);
            piece.SetPositionAndRotation(position+Vector3.up*.58f,Quaternion.Euler(71+i*4,36*i,15+i*13));
            piece.localScale=new Vector3(1.15f+(i%3)*.55f,i<3?3.45f:1.14f,1.3f+(i%2)*.68f);
        }
        for(int i=0;i<impactShards.Length;i++)
        {
            var shard=impactShards[i];
            if(shard==null)
                shard=impactShards[i]=CrashPart("Reusable lunar impact fragment",i%3==0?PrimitiveType.Sphere:PrimitiveType.Cube,i%3==0?tile:metal);
            float angle=(float)(rng.NextDouble()*Math.PI*2), speed=2f+(float)rng.NextDouble()*8f;
            shardVelocity[i]=new Vector3(Mathf.Cos(angle)*speed,1.4f+(float)rng.NextDouble()*3.7f,Mathf.Sin(angle)*speed);
            settledShards[i]=false;
            shard.position=impactPoint+Vector3.up*1.1f;
            shard.localScale=Vector3.one*(.12f+(float)rng.NextDouble()*.51f);
            shard.gameObject.SetActive(true);
        }

        if(crashFire==null)
        {
            Material glow=deliveryMaterials("Impact fire",new Color(1f,.31f,.07f));
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor",new Color(1f,.32f,.04f)*1.8f);
            crashFire=CrashPart("Short burst of impact fire",PrimitiveType.Sphere,glow);
            crashFlash=crashFire.gameObject.AddComponent<Light>();
            crashFlash.type=LightType.Point;
            crashFlash.color=new Color(1f,.65f,.27f);
            crashFlash.range=43f;
            crashFlash.shadows=LightShadows.None;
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
