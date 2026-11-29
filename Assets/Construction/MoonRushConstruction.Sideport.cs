using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    const float StageScale=.64f;
    const float HeavyLength=397f*StageScale, OrbitalLength=155f*StageScale;
    static readonly Vector2 LaunchFoot=new Vector2(744f,168f);
    readonly List<RawImage> cloudBank=new List<RawImage>();

    readonly List<RawImage> groundCrew=new List<RawImage>();
    readonly List<RawImage> launchVapor=new List<RawImage>();
    RawImage sideSky, sideStars, ridgeFar, ridgeNear, heavyStage, orbitalStage, transferVehicle, payloadAdapter;
    RawImage gantryArm, upperBridge, hoist, liftCrate, boarder, cargoTruck, forklift, forkTines, fuelLine, ignitionGlow;
    RawImage crewBus, busDoor, passengerLift, liftDoor, lowerLiftDoor;
    readonly RawImage[] towerRestraints=new RawImage[2];
    readonly List<RawImage> cryoVapor=new List<RawImage>();
    RectTransform sideportWorld;
    const float PortWidth=1440f, PortHeight=810f, GroundHalfWidth=1330f;
    RawImage leftBooster,rightBooster, upperFuelLine, waterWest, waterEast;
    readonly RawImage[] engineJets=new RawImage[6];
    readonly Material[] jetSurfaces=new Material[6];
    static readonly float[] CoreNozzles={-20.48f,-8.32f,8.32f,19.84f};
    Vector2 portPan, portPanGoal;
    const float PassengerGround=126f, PassengerDeck=541f;
    readonly RawImage[] holdDowns=new RawImage[6];
    readonly RawImage[] personnelDoors=new RawImage[2];
    RawImage garageShutter;
    const float LaunchZoom=1.05f, ExhaustTail=168f;
    float portZoom=1f, portZoomGoal=1f, portAltitude;

    Texture2D PortTexture(string name)=>Resources.Load<Texture2D>("Sideport/"+name);

    void BuildSideport()
    {
        Fill(portView,new Color32(19,46,78,255));
        sideSky=Picture(Stretch("Day sky",portView,0,0,0,0),PortTexture("Sky"));
        sideStars=FlightBackdrop(portView,"High altitude stars","Stars");
        for(int i=0;i<6;i++)
            cloudBank.Add(PlacePortImage(portView,"Drifting clouds",PortTexture("Cloud"+i%3),Vector2.zero,
                new Vector2(415+i%3*88,84+i%3*14)));
        ridgeFar=PortObject(portView,"Ridge0","Distant coastal mountains",new Vector2(720,66),new Vector2(2100,478));
        ridgeNear=PortObject(portView,"Ridge1","Near foothills",new Vector2(720,78),new Vector2(2140,366));

        sideportWorld=Stretch("Side-on spaceport",portView,0,0,0,0);
        var solidGround=PortObject(sideportWorld,"GroundFill","Continuous coastal subgrade",
            new Vector2(720,-1430),new Vector2(GroundHalfWidth*2f,1390f));
        solidGround.uvRect=new Rect(0,0,7,7);
        PortObject(sideportWorld,"Ground","Grassy coastal grade",new Vector2(720,-75),new Vector2(2660,253));
        PortObject(sideportWorld,"Road","Separate freight bypass",new Vector2(654,54),new Vector2(1230,30));
        PortObject(sideportWorld,"Road","Local service road",new Vector2(824,91),new Vector2(2740,36));
        Facility("Yard","Container handling apron",470,113,565,54);
        Facility("Yard","Technical parking apron",1231,114,341,41);
        Facility("Barrier","Clear zone fence west",590,137,104,19);
        Facility("Barrier","Clear zone fence east",1008,137,104,19);
        Facility("Warehouse","Cargo depot",45,128,345,132);
        Facility("Tanks","Cryogenic service tanks",526,137,190,94);
        Facility("Control","Mission control",335,129,296,128);
        Facility("Hangar","Assembly hangar",1200,129,355,183);
        Facility("Yard","Separate personnel walkway",330,139,366,12);
        personnelDoors[0]=PortObject(sideportWorld,"BusDoor","Control west entrance",new Vector2(207,139),new Vector2(23,32));
        personnelDoors[1]=PortObject(sideportWorld,"BusDoor","Control east entrance",new Vector2(449,139),new Vector2(23,32));
        Facility("Tanks","Propellant storage",1540,130,295,132);
        Facility("Lamp","Western floodlight",218,128,55,145);
        Facility("Lamp","Eastern floodlight",1432,128,55,145);
        Facility("Pad","Concrete launch deck",744,105,310,75);
        Facility("Tower","Service tower",897,143,129,475);
        gantryArm=PortObject(sideportWorld,"CrewGallery","Hinged crew gallery",new Vector2(879,PassengerDeck+10f),new Vector2(126,24));
        gantryArm.rectTransform.pivot=new Vector2(1,.5f);

        PortObject(sideportWorld,"LiftRails","Passenger lift rails",new Vector2(894,PassengerGround-7f),new Vector2(31,440));
        PortObject(sideportWorld,"GroundPipe","Propellant feed from reservoir",new Vector2(666,155),new Vector2(272,21));
        Facility("Yard","Paved passenger walk",926,PassengerGround-8f,104,10);
        lowerLiftDoor=PortObject(sideportWorld,"CrewCage","Ground floor vestibule",new Vector2(894,PassengerGround-10f),new Vector2(39,37));
        passengerLift=PortObject(sideportWorld,"CrewCage","Passenger lift",new Vector2(894,PassengerGround-10f),new Vector2(33,32));
        liftDoor=PortObject(sideportWorld,"BusDoor","Elevator interlocked door",new Vector2(894,PassengerGround),new Vector2(13,25));
        for(int i=0;i<holdDowns.Length;i++)
        {
            Vector2 hinge=HoldDownFoot(i);
            var basePlate=PortObject(sideportWorld,"GroundPipe","Anchored hydraulic pedestal",hinge-new Vector2(0,12),new Vector2(27,12));
            basePlate.color=new Color(.67f,.72f,.75f);
        }
        crewBus=PortObject(sideportWorld,"CrewBus","Crew transport bus",new Vector2(1273,101),new Vector2(99,39));
        busDoor=PortObject(sideportWorld,"BusDoor","Crew bus sliding door",new Vector2(906,108),new Vector2(13,27));
        PortObject(sideportWorld,"LiftRails","Cargo lift guide rails",new Vector2(837,148),new Vector2(37,444));
        upperBridge=PortObject(sideportWorld,"Arm","Hatch transfer table",new Vector2(807,529),new Vector2(65,14));
        hoist=PortObject(sideportWorld,"LiftCar","Cargo hoist",new Vector2(837,150),new Vector2(56,24));
        cargoTruck=PortObject(sideportWorld,"Flatbed","Assigned cargo vehicle",Vector2.zero,new Vector2(86,37));
        forklift=PortObject(sideportWorld,"Forklift","Yard forklift",Vector2.zero,new Vector2(43,46));
        forkTines=PortObject(sideportWorld,"ForkTines","Sliding forklift carriage",Vector2.zero,new Vector2(22,4));
        var backbone=PortObject(sideportWorld,"GroundPipe","Tower propellant riser",new Vector2(912,325),new Vector2(330,18));
        backbone.rectTransform.localRotation=Quaternion.Euler(0,0,90);
        fuelLine=PortObject(sideportWorld,"FuelLine","Fixed first stage service arm",new Vector2(887,328),new Vector2(114,20));
        upperFuelLine=PortObject(sideportWorld,"FuelLine","Fixed upper stage service arm",new Vector2(887,457),new Vector2(123,20));
        fuelLine.rectTransform.pivot=new Vector2(1,.5f);
        upperFuelLine.rectTransform.pivot=new Vector2(1,.5f);
        for(int i=0;i<2;i++) groundCrew.Add(PlacePortImage(sideportWorld,"Ground crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(16,20)));
        liftCrate=PlacePortImage(sideportWorld,"Flight container",FlightPicture("Crate"),Vector2.zero,new Vector2(32,26));
        boarder=PlacePortImage(sideportWorld,"Boarding crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(17,23));

        for(int i=0;i<5;i++)
            cryoVapor.Add(PortObject(sideportWorld,"VaporPuff","Reused cryogenic vapor",Vector2.zero,new Vector2(37,25)));
        ignitionGlow=PortObject(sideportWorld,"IgnitionGlow","Reflected engine light",new Vector2(763,123),new Vector2(315,150));
        waterWest=PortObject(sideportWorld,"VaporPuff","Deluge west",Vector2.zero,new Vector2(255,75));
        waterEast=PortObject(sideportWorld,"VaporPuff","Deluge east",Vector2.zero,new Vector2(255,75));
        Shader exhaustShader=Resources.Load<Shader>("Sideport/CarrierExhaust");
        for(int i=0;i<engineJets.Length;i++)
        {
            engineJets[i]=PortObject(sideportWorld,"Exhaust","Nozzle plume",Vector2.zero,new Vector2(32,128));
            if(exhaustShader==null || !exhaustShader.isSupported) continue;
            var material=new Material(exhaustShader);
            material.SetFloat("_Seed",i*3.17f);
            engineJets[i].material=jetSurfaces[i]=material;
        }
        for(int i=0;i<36;i++)
            launchVapor.Add(PlacePortImage(sideportWorld,"Pooled launch vapor",PortTexture("VaporPuff"),Vector2.zero,new Vector2(110,77)));
        heavyStage=RocketPart("HeavyStage","Booster",HeavyLength);
        leftBooster=PortObject(sideportWorld,"SideBooster","Port booster",Vector2.zero,new Vector2(25,189));
        rightBooster=PortObject(sideportWorld,"SideBooster","Starboard booster",Vector2.zero,new Vector2(25,189));
        orbitalStage=RocketPart("OrbitalStage","Orbital insertion stage",OrbitalLength);
        transferVehicle=RocketPart("TransferVehicle","Selena transport",180*StageScale);
        payloadAdapter=PortObject(sideportWorld,"PayloadAdapter","Payload separation adapter",Vector2.zero,new Vector2(61,46));
        for(int i=0;i<towerRestraints.Length;i++)
        {
            float height=i==0?471f:373f;
            var arm=PortObject(sideportWorld,"TowerHoldArm","Hinged tower restraint",new Vector2(887,height),new Vector2(118,29));
            arm.rectTransform.pivot=new Vector2(1,.5f);
            towerRestraints[i]=arm;
        }
        for(int i=0;i<holdDowns.Length;i++)
        {
            float width=50f-(i/2)*10f;
            holdDowns[i]=PortObject(sideportWorld,"HoldClamp","Hydraulic hold-down jaw",HoldDownFoot(i),new Vector2(width,31));
            holdDowns[i].rectTransform.pivot=new Vector2(i%2==0?.18f:.82f,.28f);
            if(i%2==1) holdDowns[i].uvRect=new Rect(1,0,-1,1);
        }
        garageShutter=PortObject(sideportWorld,"GarageShutter","Motorized hangar shutter",new Vector2(1200,144),new Vector2(246,76));


        void Facility(string texture,string title,float x,float y,float width,float height)
        {
            PortObject(sideportWorld,"Shadow",title+" shadow",new Vector2(x+13,y-8),new Vector2(width*.93f,22));
            PortObject(sideportWorld,texture,title,new Vector2(x,y),new Vector2(width,height));
        }

        RawImage RocketPart(string texture,string title,float length)
        {
            var image=PortObject(sideportWorld,texture,title,LaunchFoot,new Vector2(161*StageScale,length));
            var target=Stretch("Inspect launch vehicle",image.rectTransform,21,0,21,0);
            MakeButton(target,Color.clear,OpenLaunchVehicle);
            return image;
        }
    }

    RawImage PortObject(Transform parent,string resource,string title,Vector2 position,Vector2 size) =>
        PlacePortImage(parent,title,PortTexture(resource),position,size);

    RawImage PlacePortImage(Transform parent,string title,Texture2D texture,Vector2 position,Vector2 size) =>
        Picture(Rect(title,parent,Vector2.zero,Bottom,position,size),texture);

    void AnimatePort()
    {
        var stage=delivery.State;
        bool countdown=stage==LunarDelivery.Stage.Countdown;
        bool launching=stage==LunarDelivery.Stage.Launch;
        bool launchVisible=stage<LunarDelivery.Stage.Transit || launching;
        float seconds=launching?delivery.Elapsed:0f;
        float ignition=countdown?delivery.Elapsed-(LunarDelivery.CountdownDuration-2.7f):
            launching?seconds+2.7f:-1f;
        float lift=LaunchHeight(seconds);
        float now=Time.time;
        float dt=Time.unscaledDeltaTime;
        bool free=!loadPanel.gameObject.activeSelf && !manifestPanel.gameObject.activeSelf && !launchRisk.gameObject.activeSelf;
        if(free)
            NavigateTravel(ref portPanGoal,ref portZoomGoal,.92f,2.25f,new Vector2(620f,245f),!launching && !countdown);
        bool framing=countdown || launching;
        float returnBlend=stage>=LunarDelivery.Stage.Transit?1f-Ease(0,1,.45f,8.5f,delivery.GroundRecoveryClock):0f;
        float cameraFlight=launching?seconds:LunarDelivery.LaunchDuration;
        portAltitude=AscentCameraAltitude(cameraFlight)*(launching?1f:returnBlend);
        float targetZoom=framing?LaunchZoom:Mathf.Lerp(portZoomGoal,LaunchZoom,returnBlend);
        portZoom=Mathf.Lerp(portZoom,targetZoom,1f-Mathf.Exp(-6f*dt));
        portPan=Vector2.Lerp(portPan,framing?Vector2.zero:portPanGoal*(1f-returnBlend),1f-Mathf.Exp(-8f*dt));
        if(launching)
        {
            portZoom=LaunchZoom;
            portPan=Vector2.zero;
        }
        float thrust=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,1.55f,ignition));
        float shake=launching?Mathf.Max(0f,1f-seconds/2.65f)*4.1f*thrust:0f;
        var shakeOffset=new Vector2(Mathf.Sin(seconds*72f),Mathf.Sin(seconds*89f+.3f))*shake;
        sideportWorld.localScale=Vector3.one*portZoom;
        portPan=ClampPortPan(portPan,portZoom);
        portPanGoal=ClampPortPan(portPanGoal,portZoomGoal);
        sideportWorld.anchoredPosition=portPan+shakeOffset-Vector2.up*portAltitude*portZoom;
        float altitudeBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(200f,1150f,portAltitude));
        sideStars.color=new Color(1,1,1,altitudeBlend);
        sideSky.enabled=altitudeBlend<.999f;
        ridgeFar.rectTransform.anchoredPosition=new Vector2(720+portPan.x*.18f,66-portAltitude*.27f+portPan.y*.18f);
        ridgeNear.rectTransform.anchoredPosition=new Vector2(720+portPan.x*.33f,78-portAltitude*.46f+portPan.y*.33f);
        for(int i=0;i<cloudBank.Count;i++)
        {
            var cloud=cloudBank[i];
            cloud.rectTransform.anchoredPosition=new Vector2(-240+Mathf.Repeat(now*(7+i%3)+i*329f+portPan.x*.13f,2010),
                348+i%3*103-portAltitude*.39f+portPan.y*.18f);
            cloud.color=new Color(1,1,1,(1-altitudeBlend)*(.72f+i%3*.11f));
        }

        Vector2 climb=LaunchFoot+Vector2.up*lift;
        Vector2 upperOrigin=climb+Vector2.up*(HeavyLength-1f);
        Vector2 shipOrigin=climb+Vector2.up*(HeavyLength+OrbitalLength-2f);
        Pose(heavyStage,climb,launchVisible,0);
        float release=LunarDelivery.BoostersRelease;
        float roll=Ease(0,28,release,LunarDelivery.LaunchDuration,seconds);
        Pose(leftBooster,climb+new Vector2(-34f,6f)+Drift(seconds,release,-1f),launchVisible,roll);
        Pose(rightBooster,climb+new Vector2(34f,6f)+Drift(seconds,release,1f),launchVisible,-roll);
        Pose(orbitalStage,upperOrigin,launchVisible,0);
        Pose(payloadAdapter,upperOrigin+Vector2.up*(OrbitalLength-34f),launchVisible,0);
        Pose(transferVehicle,shipOrigin,launchVisible,0);
        float glow=thrust*(1-Ease(0,1,2.7f,6.5f,ignition));
        Pose(ignitionGlow,new Vector2(763,123),glow>.001f,0);
        ignitionGlow.color=new Color(1f,.59f,.27f,glow*.92f);

        float vacuum=Ease(0,1,3f,12f,seconds);
        for(int i=0;i<engineJets.Length;i++)
        {
            bool active=launchVisible && ignition>=0 && (i<4 || i<6 && seconds<release);
            Vector2 nozzle=climb+(i<4?new Vector2(CoreNozzles[i],1f):new Vector2(i==4?-34f:34f,6f));
            float pulse=1f+.07f*Mathf.Sin(now*24f+i*2.1f);
            float length=(i<4?154f:121f)*(.7f+.3f*thrust)*thrust*pulse;
            engineJets[i].rectTransform.sizeDelta=new Vector2(28f*(1+vacuum*.72f),length);
            Pose(engineJets[i],nozzle-Vector2.up*length,active,0);
            var surface=jetSurfaces[i];
            if(surface!=null)
            {
                surface.SetFloat("_Drive",thrust);
                surface.SetFloat("_Vacuum",vacuum);
            }
        }

        float deluge=countdown?Ease(0,1,3.9f,6.8f,delivery.Elapsed):launching?1-Ease(0,1,.2f,3.6f,seconds):0;
        Pose(waterWest,new Vector2(658,132),deluge>.001f,-8);
        Pose(waterEast,new Vector2(839,132),deluge>.001f,8);
        waterWest.color=waterEast.color=new Color(.74f,.86f,1f,.57f*deluge);
        AnimateGroundOperations(stage,now);
        float smokeClock=stage>=LunarDelivery.Stage.Transit
            ?LunarDelivery.LaunchDuration+2.7f+delivery.GroundRecoveryClock:ignition;
        AnimatePadSmoke(smokeClock);
    }

    void AnimatePadSmoke(float clock)
    {
        for(int i=0;i<launchVapor.Count;i++)
        {
            float elapsed=clock-i*.145f;
            float lifetime=17f+(i%7)*1.9f;
            var smoke=launchVapor[i];
            if(elapsed<=0f || elapsed>=lifetime)
            {
                if(smoke.gameObject.activeSelf) smoke.gameObject.SetActive(false);
                continue;
            }

            float descent=Ease(0,1,0f,.30f,elapsed);
            float age=Mathf.Max(0f,elapsed-.30f);
            float drift=Mathf.Sqrt(age)*((i%2==0?-1f:1f)*(24f+i%7*5f));
            float rise=(i%4==0?78f:23f+i%4*5f)*Ease(0,1,1.1f,9f,age);
            float ground=129f+(i%3)*5f;
            Pose(smoke,new Vector2(LaunchFoot.x+CoreNozzles[i%4]+drift,
                Mathf.Lerp(LaunchFoot.y-9f,ground,descent)+rise),true,0);
            float body=Ease(0,1,.06f,.6f,elapsed)*(1f-Ease(0,1,1.2f,lifetime,elapsed));
            float tint=.63f+i%6*.058f;
            smoke.color=new Color(tint,tint,tint,body*(i%5==0?.69f:.46f));
            float spread=.33f+Mathf.Sqrt(age)*.44f;
            smoke.rectTransform.localScale=new Vector3(spread*1.37f,spread*.77f,1f);
        }
    }

    const float YardLiftX=837f, LiftDeckLower=153f, LiftDeckUpper=534f;
    const float DepotTruck=105f, BayTruck=686f, TruckDeck=125f;
    const float CrateOnTruckX=BayTruck-13f, ParkedForkX=759f, ForkOffset=15f;

    internal readonly struct CargoMove
    {
        internal readonly float TruckX, ForkX, DeckY;
        internal readonly Vector2 Crate;
        internal readonly bool ReturnTrip, Shipped;
        internal CargoMove(float truck,float fork,float deck,Vector2 crate,bool returning,bool shipped)
        {
            TruckX=truck; ForkX=fork; DeckY=deck; Crate=crate; ReturnTrip=returning; Shipped=shipped;
        }
    }

    internal static CargoMove SampleCargoMove(float time)
    {
        float truck=Ease(DepotTruck,BayTruck,0,.23f,time);
        if(time>=.86f) truck=Ease(BayTruck,DepotTruck,.86f,1,time);
        float fork=Ease(ParkedForkX,CrateOnTruckX+ForkOffset,.23f,.32f,time);
        if(time>=.32f) fork=Ease(CrateOnTruckX+ForkOffset,YardLiftX+ForkOffset,.32f,.42f,time);
        if(time>=.44f) fork=Ease(YardLiftX+ForkOffset,ParkedForkX,.44f,.55f,time);
        float platform=Ease(LiftDeckLower,LiftDeckUpper,.42f,.69f,time);
        if(time>=.78f) platform=Ease(LiftDeckUpper,LiftDeckLower,.78f,.86f,time);
        Vector2 crate;
        if(time<.32f) crate=new Vector2(truck-13f,TruckDeck);
        else if(time<.42f) crate=new Vector2(fork-ForkOffset,Ease(TruckDeck,LiftDeckLower,.32f,.42f,time));
        else crate=new Vector2(Ease(YardLiftX,751f,.69f,.78f,time),platform);
        return new CargoMove(truck,fork,platform,crate,time>=.86f,time>=.78f);
    }

    void AnimateGroundOperations(LunarDelivery.Stage stage,float now)
    {
        var phase=delivery.GroundOperation(out float progress,out _);
        bool loading=stage==LunarDelivery.Stage.Loading;
        bool cargo=loading && phase==LunarDelivery.GroundPhase.Cargo;
        bool boarding=loading && phase==LunarDelivery.GroundPhase.Boarding;
        bool evacuation=loading && phase==LunarDelivery.GroundPhase.Evacuate;
        bool parked=stage==LunarDelivery.Stage.Planning || loading;
        float retract=stage==LunarDelivery.Stage.Countdown?Ease(.27f,1,0f,3.65f,delivery.Elapsed):
            evacuation?Ease(0,.27f,0,1,progress):parked?0f:stage==LunarDelivery.Stage.Ready?.27f:1f;
        float across=Mathf.Cos(retract*82f*Mathf.PI/180f);
        Pose(gantryArm,new Vector2(879,PassengerDeck+10f),true,0);
        gantryArm.rectTransform.localScale=new Vector3(across,1,1);
        gantryArm.color=Color.Lerp(Color.white,new Color(.58f,.65f,.72f),retract);
        float armRetraction=stage==LunarDelivery.Stage.Countdown?Ease(0,1,.35f,4.45f,delivery.Elapsed):
            stage>=LunarDelivery.Stage.Launch?1f:0f;
        for(int i=0;i<towerRestraints.Length;i++)
        {
            var arm=towerRestraints[i];
            Pose(arm,new Vector2(887f,i==0?471f:373f),true,-7f*armRetraction);
            arm.rectTransform.localScale=new Vector3(
                Mathf.Cos(armRetraction*82f*Mathf.PI/180f),1,1);
        }
        float release=stage==LunarDelivery.Stage.Launch?Ease(0,1,0,LunarDelivery.HoldDownRelease,delivery.Elapsed):
            stage>=LunarDelivery.Stage.Transit?1f:0f;
        for(int i=0;i<holdDowns.Length;i++)
        {
            float side=i%2==0?-1f:1f;
            Pose(holdDowns[i],HoldDownFoot(i),true,side*24f*release);
            holdDowns[i].rectTransform.localScale=new Vector3(1f-.73f*release,1f-.36f*release,1f);
        }
        float transfer=cargo?Ease(0,1,.60f,.69f,progress)*(1-Ease(0,1,.78f,.87f,progress)):0f;
        Pose(upperBridge,new Vector2(869f-62f*transfer,529),true,5f*(1-transfer));

        CargoMove move=cargo?SampleCargoMove(progress):SampleCargoMove(0);
        Pose(hoist,new Vector2(YardLiftX,move.DeckY-11f),true,0);
        Pose(cargoTruck,new Vector2(move.TruckX,102f),true,0);
        cargoTruck.uvRect=move.ReturnTrip?new Rect(1,0,-1,1):new Rect(0,0,1,1);
        float forkX=evacuation?Ease(ParkedForkX,620f,0,1,progress):move.ForkX;
        forkX=parked?forkX:620f;
        Pose(forklift,new Vector2(forkX,109f),true,0);
        float forkDeck=cargo?Ease(TruckDeck,LiftDeckLower,.32f,.42f,progress):TruckDeck;
        if(cargo && progress>.44f) forkDeck=Ease(LiftDeckLower,TruckDeck,.44f,.55f,progress);
        Pose(forkTines,new Vector2(forkX-ForkOffset,forkDeck-3f),true,0);
        Pose(liftCrate,move.Crate,cargo && !move.Shipped,0);
        if(cargo && !move.Shipped)
            liftCrate.color=new Color(1,1,1,1-Ease(0,1,.73f,.78f,progress));

        bool servicing=loading && (phase==LunarDelivery.GroundPhase.Connect || phase==LunarDelivery.GroundPhase.Fuel ||
            phase==LunarDelivery.GroundPhase.Checks || evacuation && progress<.38f);
        float connected=servicing?(phase==LunarDelivery.GroundPhase.Connect?Ease(0,1,0,1,progress):
            evacuation?Ease(1,0,0,.38f,progress):1f):0f;
        Pose(fuelLine,new Vector2(887,328),true,-78f*(1-connected));
        Pose(upperFuelLine,new Vector2(887,457),true,-73f*(1-connected));
        AnimateCrewTransport(boarding,progress,now);
        AnimateEvacuation(stage,now);
        bool fueling=loading && phase==LunarDelivery.GroundPhase.Fuel;
        bool vent=fueling || stage==LunarDelivery.Stage.Countdown;
        for(int i=0;i<cryoVapor.Count;i++)
        {
            float age=Mathf.Repeat(now*.82f+i*.22f,1f);
            RawImage vapor=cryoVapor[i];
            Pose(vapor,new Vector2((i%2==0?554f:788f)+age*(i%3-1)*18f,170f+i*1.7f+age*24f),vent,0);
            vapor.color=new Color(.84f,.93f,1f,Mathf.Sin(age*Mathf.PI)*.55f);
            vapor.rectTransform.localScale=Vector3.one*(.52f+age*.64f);
        }

    }

    static Vector2 HoldDownFoot(int index)
    {
        int depth=index/2;
        return new Vector2(744f+(index%2==0?-1f:1f)*(57f-depth*8f),173f+depth*6f);
    }

    void AnimateEvacuation(LunarDelivery.Stage stage,float now)
    {
        bool leaving=stage==LunarDelivery.Stage.Countdown;
        bool clear=stage>=LunarDelivery.Stage.Launch;
        float restTime=Mathf.Max(0f,delivery.GroundRecoveryClock-8.5f);
        float clock=leaving?Mathf.Min(delivery.GroundClock,LunarDelivery.GroundShelterTime):
            clear?Mathf.Max(0f,LunarDelivery.GroundShelterTime-restTime):0f;
        float gate=Ease(0,1,0f,.7f,clock)*(1f-Ease(0,1,5.66f,LunarDelivery.GroundShelterTime,clock));
        float shutterHeight=76f*(1f-gate);
        garageShutter.rectTransform.sizeDelta=new Vector2(246,shutterHeight);
        garageShutter.uvRect=new Rect(0,gate,1,1-gate);
        Pose(garageShutter,new Vector2(1200,220f-shutterHeight),shutterHeight>.05f,0);

        if(leaving || clear && clock>0f)
        {
            ParkVehicle(crewBus,1273f,1277f,101f,.12f,1.5f);
            float bypass=Ease(0,1,.54f,1.42f,clock)*(1f-Ease(0,1,3.02f,3.70f,clock));
            ParkVehicle(cargoTruck,DepotTruck,1208f,102f-46f*bypass,.48f,4.25f);
            ParkVehicle(forklift,620f,1143f,109f,3.38f,5.54f);
            forkTines.gameObject.SetActive(false);
        }
        else
        {
            RestoreVehicle(crewBus);
            RestoreVehicle(cargoTruck);
            RestoreVehicle(forklift);
            forkTines.gameObject.SetActive(true);
        }

        for(int i=0;i<groundCrew.Count;i++)
        {
            float start=i==0?172f:480f, door=i==0?207f:449f;
            float y=147f;
            float patrolClock=leaving || clear?now-delivery.GroundClock-(clear?delivery.Elapsed:0f):now;
            float patrol=(1f+Mathf.Sin(patrolClock*.34f+i*.8f))*9f;
            float enter=Ease(0,1,.20f+i*.22f,2.6f+i*.3f,clock);
            float inside=Ease(0,1,2.6f+i*.3f,3.45f+i*.25f,clock);
            float x=Mathf.Lerp(start+(i==0?-patrol:patrol),door,enter);
            Pose(groundCrew[i],new Vector2(x,y+inside*5f),inside<.999f,0);
            groundCrew[i].rectTransform.localScale=Vector3.one*(1f-inside*.35f);
            groundCrew[i].color=new Color(1,1,1,1f-inside);
            groundCrew[i].uvRect=CrewFrame(now+i*.17f,i!=0);
            float doorOpen=Ease(0,1,1.8f,2.4f,clock)*(1f-Ease(0,1,3.8f,4.3f,clock));
            personnelDoors[i].color=Color.Lerp(new Color(.72f,.77f,.80f),new Color(.15f,.20f,.22f),doorOpen);
        }

        static void RestoreVehicle(RawImage vehicle)
        {
            vehicle.rectTransform.localScale=Vector3.one;
            vehicle.color=Color.white;
        }

        void ParkVehicle(RawImage vehicle,float start,float bay,float lane,float delay,float end)
        {
            float park=Ease(0,1,delay,end-.72f,clock);
            float inside=Ease(0,1,end-.80f,end,clock);
            Pose(vehicle,new Vector2(Mathf.Lerp(start,bay,park),Mathf.Lerp(lane,145f,inside)),inside<.999f,0);
            vehicle.rectTransform.localScale=Vector3.one*(1f-inside*.34f);
            vehicle.color=new Color(1,1,1,1f-inside);
        }
    }

    void AnimateCrewTransport(bool boarding,float progress,float now)
    {
        const float station=1273f, busStop=974f, shaft=894f, lower=PassengerGround, upper=PassengerDeck;
        float boardingTime=delivery.Passengers*LunarDelivery.CrewLiftTrip;
        float firstBoarding=LunarDelivery.CrewBusDrive+LunarDelivery.CrewDoorPause;
        float lastBoarding=firstBoarding+boardingTime;
        float departure=lastBoarding+LunarDelivery.CrewDoorPause;
        float elapsed=progress*(departure+LunarDelivery.CrewBusDrive);
        float busX=Ease(station,busStop,0,LunarDelivery.CrewBusDrive,elapsed);
        if(elapsed>=departure) busX=Ease(busStop,station,departure,departure+LunarDelivery.CrewBusDrive,elapsed);
        float phase=Mathf.Repeat(Mathf.Max(0,elapsed-firstBoarding)/LunarDelivery.CrewLiftTrip,1f);
        bool atStop=boarding && elapsed>=LunarDelivery.CrewBusDrive && elapsed<departure;
        bool boardingPassenger=atStop && elapsed>=firstBoarding && elapsed<lastBoarding;
        Pose(crewBus,new Vector2(boarding?busX:station,101),true,0);
        crewBus.uvRect=boarding && elapsed<departure?new Rect(1,0,-1,1):new Rect(0,0,1,1);
        float door=atStop?Ease(0,1,LunarDelivery.CrewBusDrive,LunarDelivery.CrewBusDrive+.35f,elapsed)*
            (1-Ease(0,1,lastBoarding,departure,elapsed)):0;
        Pose(busDoor,new Vector2(busX-28f+door*12f,106f),atStop,0);
        float deck=boardingPassenger?Ease(lower,upper,.28f,.66f,phase):lower;
        if(boardingPassenger && phase>.87f) deck=Ease(upper,lower,.87f,1f,phase);
        Pose(passengerLift,new Vector2(shaft,deck-10f),true,0);
        float cabinDoor=boardingPassenger && (phase<.26f || phase>.67f && phase<.87f)?1f:0f;
        Pose(liftDoor,new Vector2(shaft+cabinDoor*11f,deck-5f),true,0);
        lowerLiftDoor.color=boardingPassenger && phase<.28f?Color.white:new Color(.68f,.74f,.79f);
        var person=phase<.28f?new Vector2(Ease(busStop-26f,shaft,0,.28f,phase),lower):
            new Vector2(Ease(shaft,753f,.66f,.87f,phase),deck);
        Pose(boarder,person,boardingPassenger && phase<.87f,0);
        boarder.uvRect=CrewFrame(phase<.28f || phase>.66f?now:0,true);
    }

    internal static Vector2 ClampPortPan(Vector2 offset,float zoom)
    {
        float horizontal=Mathf.Min(620f*zoom,Mathf.Max(0f,GroundHalfWidth*zoom-PortWidth*.5f));
        return new Vector2(Mathf.Clamp(offset.x,-horizontal,horizontal),
            Mathf.Clamp(offset.y,-245f*zoom,Mathf.Min(245f*zoom,1430f*zoom-PortHeight*.5f)));
    }

    static float Ease(float from,float to,float start,float end,float t) =>
        Mathf.SmoothStep(from,to,Mathf.InverseLerp(start,end,t));

    static Rect CrewFrame(float time,bool reverse)
    {
        float column=(Mathf.FloorToInt(time*7.5f)%4)*.25f;
        return reverse?new Rect(column+.25f,0,-.25f,1):new Rect(column,0,.25f,1);
    }

    internal static float LaunchHeight(float seconds)
    {
        float climb=Mathf.Max(0f,seconds-LunarDelivery.HoldDownRelease);
        return 8f*climb*climb;
    }

    internal static float AscentCameraAltitude(float seconds)
    {
        const float easeStart=9f, easeLength=1.2f;
        float t=Mathf.Clamp01((seconds-easeStart)/easeLength);
        float followTime=seconds<=easeStart?seconds:easeStart+easeLength*(t-.5f*t*t);
        return LaunchHeight(followTime)+Mathf.SmoothStep(0,95f,followTime/3.6f);
    }

    internal static float LaunchTailOnScreen(float seconds)
    {
        float separationAge=Mathf.Max(0,seconds-LunarDelivery.BoostersRelease);
        float lowest=Mathf.Max(ExhaustTail,25f+15f*separationAge*separationAge);
        return PortHeight*.5f+(LaunchFoot.y+LaunchHeight(seconds)-AscentCameraAltitude(seconds)-lowest-PortHeight*.5f)*LaunchZoom;
    }

    static Vector2 Drift(float elapsed,float separation,float side)
    {
        float age=Mathf.Max(0f,elapsed-separation);
        return new Vector2(side*(15f*age+3.4f*age*age),-15f*age*age);
    }

    static void Pose(RawImage image,Vector2 position,bool visible,float angle)
    {
        if(image.gameObject.activeSelf!=visible) image.gameObject.SetActive(visible);
        image.rectTransform.anchoredPosition=position;
        image.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
    }

    void DisposeCarrierEffects()
    {
        foreach(var material in jetSurfaces)
            if(material!=null) Destroy(material);
    }

    void NavigateTravel(ref Vector2 goal,ref float zoom,float minimum,float maximum,Vector2 extent,bool allow)
    {
        if(!allow) return;
        float wheel=Input.mouseScrollDelta.y;
        if(wheel!=0f) zoom=Mathf.Clamp(zoom*Mathf.Exp(wheel*.11f),minimum,maximum);
        float speed=380f*Time.unscaledDeltaTime;
        float x=(Input.GetKey(KeyCode.LeftArrow)?1f:0f)-(Input.GetKey(KeyCode.RightArrow)?1f:0f);
        float y=(Input.GetKey(KeyCode.DownArrow)?1f:0f)-(Input.GetKey(KeyCode.UpArrow)?1f:0f);
        goal+=Vector2.ClampMagnitude(new Vector2(x,y),1f)*speed;
        if(Input.GetMouseButton(1) || Input.GetMouseButton(2))
        {
            goal+=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*18f;
        }
        goal=new Vector2(Mathf.Clamp(goal.x,-extent.x*zoom,extent.x*zoom),
            Mathf.Clamp(goal.y,-extent.y*zoom,extent.y*zoom));
    }
}
