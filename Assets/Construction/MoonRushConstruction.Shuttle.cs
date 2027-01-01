using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    [Serializable] sealed class SavedShuttle
    {
        public string id,airportId;
    }

    sealed class ParkedShuttle
    {
        internal SavedShuttle Save;
        internal BuildingInstance Airport;
        internal Transform Root;
    }

    readonly List<ParkedShuttle> parkedShuttles=new();
    Button shuttleButton;
    Texture2D shuttleIcon;
    Texture2D ShuttleIcon=>shuttleIcon!=null?shuttleIcon:shuttleIcon=PortTexture("ShuttleVehicle");

    bool HasLunarAirport()=>placed.Exists(site=>site!=null && site.Kind==BuildingKind.LunarAirport);
    BuildingInstance ShuttleAirport(string id)=>id==null?null:placed.Find(site=>site!=null &&
        site.Kind==BuildingKind.LunarAirport && site.AirportId==id);

    bool AirportBusy(BuildingInstance airport,OrbitalFlight requesting)
    {
        foreach(var shuttle in parkedShuttles)
            if(shuttle.Airport==airport) return true;
        foreach(var flight in orbitalFlights)
            if(flight!=requesting && flight.RunwayReserved && flight.AirportId==airport.AirportId) return true;
        foreach(var flight in commercialFlights)
            if(flight.shuttleId!=null && flight.elapsed<ShuttleConfiguration.DepartureSeconds &&
                flight.airportId==airport.AirportId) return true;
        return false;
    }

    (string label,long preparation,long fuel) EarthVehicleQuote()
    {
        if(delivery.Shuttle && economy.reusableShuttles?.Count>0)
            return (ShuttleConfiguration.Name,ShuttleConfiguration.RepeatLaunch,0);
        return LunarEconomy.Vehicles[(int)delivery.Vehicle];
    }

    void AssignShuttleForDeparture()
    {
        economy.reusableShuttles??=new List<string>();
        var reusable=economy.reusableShuttles;
        if(reusable.Count==0)
            delivery.ShuttleId=delivery.Flight;
        else
        {
            delivery.ShuttleId=reusable[0];
            reusable.RemoveAt(0);
        }
    }

    bool TickShuttleArrival(OrbitalFlight flight)
    {
        var mission=flight.Mission;
        if(mission.State<LunarDelivery.Stage.Holding) return false;
        if(mission.State==LunarDelivery.Stage.Holding)
        {
            BuildingInstance airport=null;
            foreach(var site in placed)
                if(site!=null && site.Kind==BuildingKind.LunarAirport && !AirportBusy(site,flight))
                {airport=site; break;}
            if(airport==null && HasLunarAirport()) return false;
            if(airport==null)
            {
                mission.BeginCrash();
                flight.Runway=operations.EmergencyImpactSite();
            }
            else
            {
                flight.RunwayReserved=true;
                flight.AirportId=airport.AirportId;
                flight.Runway=airport.transform.position;
                flight.RunwayRotation=airport.transform.rotation;
                mission.Land();
            }
            SaveWorld();
        }

        if(flight.RunwayReserved && ShuttleAirport(flight.AirportId)==null) mission.BeginCrash();
        if(flight.RunwayVehicle.root==null) flight.RunwayVehicle=ShuttleModels.Shuttle(transform,OperationsMaterial);
        var vehicle=flight.RunwayVehicle;
        float previous=flight.RunwayTime;
        flight.RunwayTime+=Time.deltaTime;
        if(mission.State==LunarDelivery.Stage.Crashing)
        {
            if(previous==0f || flight.ImpactTime==0f)
            {
                Vector3 start=flight.RunwayReserved?RunwayPosition(previous):flight.Runway+new Vector3(0,55,-95);
                start.y=Mathf.Max(start.y,terrain.transform.position.y+terrain.SampleHeight(start)+2f);
                flight.ImpactStart=start;
            }
            flight.ImpactTime+=Time.deltaTime;
            float fall=Mathf.Clamp01(flight.ImpactTime/5f);
            Vector3 end=flight.Runway;
            end.y=terrain.transform.position.y+terrain.SampleHeight(end);
            vehicle.root.SetPositionAndRotation(Vector3.Lerp(flight.ImpactStart,end,fall),
                flight.RunwayRotation*Quaternion.Euler(fall*24f,0,fall*19f));
            vehicle.exhaust.gameObject.SetActive(fall<.8f);
            if(fall<1f) return false;
            Destroy(vehicle.root.gameObject);
            flight.ShuttleLoss=mission.RecordShuttleCrash();
            operations.RecordShuttleImpact(end,flight.ShuttleLoss);
            return true;
        }

        const float braking=11f;
        float time=flight.RunwayTime;
        Vector3 position=RunwayPosition(time);
        Vector3 direction=RunwayPosition(time+.04f)-RunwayPosition(time-.04f);
        direction.y=0f;
        Quaternion heading=direction.sqrMagnitude>.000001f?
            Quaternion.LookRotation(direction):flight.RunwayRotation;
        float noseUp=ShuttleLandingPitch(time,braking);
        Quaternion flare=Quaternion.Euler(-noseUp,0f,0f);
        // Rotate about the main wheel contact line so the aft wheels stay on the deck during rollout.
        Vector3 mainWheels=new Vector3(0f,0f,ShuttleModels.MainGearZ);
        vehicle.root.SetPositionAndRotation(position+heading*(mainWheels-flare*mainWheels),heading*flare);
        vehicle.gear.gameObject.SetActive(time>=3f);
        vehicle.gear.localScale=Vector3.one;
        vehicle.gear.localPosition=Vector3.up*Mathf.Lerp(1.35f,0f,Mathf.SmoothStep(0f,1f,
            Mathf.InverseLerp(3f,7f,flight.RunwayTime)));
        vehicle.exhaust.gameObject.SetActive(time<braking-2.1f);
        if(flight.RunwayTime<ShuttleConfiguration.ApproachSeconds) return false;

        var record=new SavedShuttle{id=mission.ShuttleId??mission.Flight,airportId=flight.AirportId};
        parkedShuttles.Add(new ParkedShuttle{Save=record,Airport=ShuttleAirport(record.airportId),Root=vehicle.root});
        mission.Touchdown();
        LunarDelivery.Container box;
        while((box=mission.NextCargo())!=null) mission.Deposit(box);
        mission.Depart();
        ArchiveNotice(NoticeKind.Positive,$"Space Shuttle приземлился в лунном аэропорту · рейс {mission.Flight}.");
        return true;

        Vector3 RunwayPosition(float time)
        {
            float roll=Mathf.Clamp01((time-braking)/(ShuttleConfiguration.ApproachSeconds-braking));
            float approach=Mathf.Clamp01(time/braking);
            // Match the touchdown velocity on both sides of the transition.
            const float touchdownZ=-ShuttleConfiguration.RunwayLength*.5f+13f, approachZ=touchdownZ-105f;
            float landingSpeed=2f*(ShuttleConfiguration.ParkingZ-touchdownZ)/(ShuttleConfiguration.ApproachSeconds-braking);
            float distance=touchdownZ-approachZ;
            float z=time<braking?approachZ+distance*approach+
                (landingSpeed*braking-distance)*approach*approach*(approach-1f):
                Mathf.Lerp(touchdownZ,ShuttleConfiguration.ParkingZ,1f-(1f-roll)*(1f-roll));
            float height=ShuttleConfiguration.Deck+40f*(1f-approach)*(1f-approach);
            Vector3 position=flight.Runway+flight.RunwayRotation*new Vector3(0f,height,z);
            if(z<-ShuttleConfiguration.RunwayLength*.5f)
                position.y=Mathf.Max(position.y,terrain.transform.position.y+terrain.SampleHeight(position)+.75f);
            return position;
        }
    }

    internal static float ShuttleLandingPitch(float elapsed,float touchdown)
    {
        float flare=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(touchdown-2.5f,touchdown-.35f,elapsed));
        float settle=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(touchdown,touchdown+2.4f,elapsed));
        return Mathf.Lerp(-3f,7f,flare)*(1f-settle);
    }

    void RestoreParkedShuttle(SavedShuttle save)
    {
        if(save==null || ShuttleAirport(save.airportId) is not BuildingInstance airport) return;
        var vehicle=ShuttleModels.Shuttle(transform,OperationsMaterial);
        vehicle.root.SetPositionAndRotation(airport.transform.TransformPoint(
            new Vector3(0f,ShuttleConfiguration.Deck,ShuttleConfiguration.ParkingZ)),airport.transform.rotation);
        parkedShuttles.Add(new ParkedShuttle{Save=save,Airport=airport,Root=vehicle.root});
    }

    void PruneParkedShuttles()
    {
        for(int i=parkedShuttles.Count-1;i>=0;i--)
        {
            var shuttle=parkedShuttles[i];
            if(shuttle.Airport!=null && placed.Contains(shuttle.Airport)) continue;
            Destroy(shuttle.Root.gameObject);
            parkedShuttles.RemoveAt(i);
            ArchiveNotice(NoticeKind.Emergency,"Space Shuttle потерян при удалении аэропорта.");
        }
    }

    bool TryInspectShuttle(Ray ray,float limit)
    {
        foreach(var shuttle in parkedShuttles)
        {
            var root=shuttle.Root;
            if(root==null || shuttle.Airport==null) continue;
            var local=new Ray(root.InverseTransformPoint(ray.origin),root.InverseTransformDirection(ray.direction));
            if(!new Bounds(new Vector3(0,4,0),new Vector3(16,8,18)).IntersectRay(local,out float distance) || distance>limit) continue;
            CloseInspection();
            OpenReturnControls(root);
            return true;
        }
        return false;
    }

    static void PositionShuttleDeparture(LunarEconomy.ReturnFlight flight,Transform shuttle)
    {
        const float turnStart=5f, turnCenter=19f, turnRadius=2.8f;
        const float rollStart=ShuttleConfiguration.DepartureRollStart;
        float time=flight.elapsed;
        float x=0f, z=ShuttleConfiguration.ParkingZ, yaw=0f, lift=0f;
        if(time<turnStart)
        {
            z=Mathf.SmoothStep(ShuttleConfiguration.ParkingZ,turnCenter,time/turnStart);
        }
        else if(time<rollStart)
        {
            float sweep=Mathf.PI*Mathf.SmoothStep(0f,1f,(time-turnStart)/(rollStart-turnStart));
            x=turnRadius*(1f-Mathf.Cos(sweep));
            z=turnCenter-turnRadius*Mathf.Sin(sweep);
            yaw=-sweep*Mathf.Rad2Deg;
        }
        else
        {
            float roll=Mathf.Clamp01((time-rollStart)/(ShuttleConfiguration.DepartureSeconds-rollStart));
            x=2f*turnRadius*(1f-Mathf.SmoothStep(0f,1f,roll));
            z=turnCenter-134f*roll*roll;
            yaw=-180f;
            lift=Mathf.Max(0f,roll-.56f);
        }
        shuttle.SetPositionAndRotation(flight.launchPosition+flight.launchRotation*
            new Vector3(x,ShuttleConfiguration.Deck+210f*lift*lift,z),
            flight.launchRotation*Quaternion.Euler(-22f*lift,yaw,0f));
    }
}
