using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    const float StageScale=.64f;
    const float HeavyLength=397f*StageScale, OrbitalLength=155f*StageScale;
    static readonly Vector2 LaunchFoot=new Vector2(LaunchCenter,168f);
    readonly List<RawImage> cloudBank=new List<RawImage>();

    readonly List<RawImage> groundCrew=new List<RawImage>();
    readonly List<RawImage> launchVapor=new List<RawImage>();
    Texture2D largeShipSprite,smallShipSprite;
    RawImage sideSky, sideStars, ridgeFar, ridgeNear, heavyStage, orbitalStage, transferVehicle, payloadAdapter, earthShipFlag;
    RawImage gantryArm, upperBridge, hoist, liftCrate, cargoTrolley, cargoHatch, boarder, cargoTruck, forklift, forkTines, forkMast, fuelLine, ignitionGlow;
    RectTransform cargoAperture;
    RawImage apertureCrate, apertureTrolley, hatchApproachCrate;
    readonly RawImage[] exhaustWash=new RawImage[2];
    RawImage crewBus, busDoor, passengerLift, liftDoor, lowerLiftDoor;
    readonly RawImage[] towerRestraints=new RawImage[2];
    readonly List<RawImage> cryoVapor=new List<RawImage>();
    RectTransform sideportWorld;
    const float PortWidth=1440f, PortHeight=810f, GroundHalfWidth=1440f;
    RawImage leftBooster,rightBooster, upperFuelLine, waterWest, waterEast;
    readonly RawImage[] engineJets=new RawImage[6];
    const int TruckBatchSize=3;
    const float TruckSlotPitch=34f;
    readonly RawImage[] waitingFreight=new RawImage[TruckBatchSize];
    RawImage freightTrailer, hatchFrame;
    readonly Material[] jetSurfaces=new Material[6];
    static readonly float[] CoreNozzles={-20.48f,-8.32f,8.32f,19.84f};
    Vector2 portPan, portPanGoal;
    const float PassengerGround=126f, PassengerDeck=541f;
    readonly RawImage[] holdDowns=new RawImage[6];
    readonly RawImage[] personnelDoors=new RawImage[2];
    RawImage garageShutter;
    const float LaunchZoom=1.05f, ExhaustTail=168f;
    // Surface profile in the side-on artwork: the central exhaust trench opens below the deck.
    const float PadLeft=LaunchCenter-151f, PadRight=LaunchCenter+151f;
    const float LaunchCenter=744f, PadSurface=171f, TrenchSurface=147f;
    const float TrenchLeft=693f, TrenchRight=791f;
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
        ridgeFar=PortObject(portView,"KennedyPines","Coastal pine horizon",new Vector2(720,99),new Vector2(3400,150));
        ridgeNear=PortObject(portView,"KennedyScrub","Palmetto and coastal scrub",new Vector2(720,112),new Vector2(3320,110));

        sideportWorld=Stretch("Side-on spaceport",portView,0,0,0,0);
        PortObject(sideportWorld,"KennedyTerrain","Continuous Florida coastal grade",
            new Vector2(720,-1110),new Vector2(GroundHalfWidth*2f,1252));
        PortObject(sideportWorld,"KennedyRoad","Marked service road",new Vector2(720,89),new Vector2(2880,35));
        Facility("Yard","Container handling apron",470,113,565,54);
        Facility("Yard","Technical parking apron",1231,114,341,41);
        Facility("Tanks","Utility cooling equipment",82,141,121,58);
        Facility("Barrier","Service boundary west",37,137,180,19);
        Facility("Barrier","Service boundary east",1376,137,163,19);
        Facility("Lamp","Service road lighting",30,125,45,111);
        Facility("Barrier","Clear zone fence west",590,137,104,19);
        Facility("Barrier","Clear zone fence east",1008,137,104,19);
        Facility("Warehouse","Cargo depot",45,128,345,132);
        Facility("Tanks","Cryogenic service tanks",526,137,190,94);
        Facility("Control","Mission control",335,129,296,128);
        PortObject(sideportWorld,nation.Flag,"US launch control insignia",new Vector2(419,197),new Vector2(27,14));
        var kennedySign=Rect("Kennedy Space Center building sign",sideportWorld,Vector2.zero,Bottom,
            new Vector2(334,184),new Vector2(142,27));
        Fill(kennedySign,new Color(.055f,.16f,.29f,.96f)).raycastTarget=false;
        Centered(kennedySign,"NASA · KENNEDY SPACE CENTER",10,Light);

        Facility("Hangar","Assembly hangar",1200,129,355,183);
        PortObject(sideportWorld,"Yard","Paved hangar approach",new Vector2(1200,RoadSurface),new Vector2(249,44));
        Facility("Yard","Separate personnel walkway",330,139,366,12);
        personnelDoors[0]=PortObject(sideportWorld,"BusDoor","Control west entrance",new Vector2(207,139),new Vector2(23,32));
        personnelDoors[1]=PortObject(sideportWorld,"BusDoor","Control east entrance",new Vector2(449,139),new Vector2(23,32));
        Facility("Tanks","Propellant storage",1540,130,295,132);
        Facility("Lamp","Western floodlight",218,128,55,145);
        Facility("Lamp","Eastern floodlight",1432,128,55,145);
        Facility("Pad","Concrete launch deck",LaunchCenter,105,310,75);
        PortObject(sideportWorld,"Road","Foreground freight service lane",new Vector2(736f,91f),new Vector2(340f,17f));
        Facility("Tower","Service tower",897,143,129,475);
        gantryArm=PortObject(sideportWorld,"CrewGallery","Hinged crew gallery",new Vector2(879,PassengerDeck+10f),new Vector2(879-HatchLip,24));
        gantryArm.rectTransform.pivot=new Vector2(1,.5f);

        PortObject(sideportWorld,"LiftRails","Passenger lift rails",new Vector2(894,PassengerGround-13f),new Vector2(31,465));
        PortObject(sideportWorld,"GroundPipe","Propellant feed from reservoir",new Vector2(666,155),new Vector2(272,21));
        Facility("Yard","Paved passenger walk",923,PassengerGround-8f,100,10);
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
        var backbone=PortObject(sideportWorld,"GroundPipe","Tower propellant riser",new Vector2(912,325),new Vector2(330,18));
        backbone.rectTransform.localRotation=Quaternion.Euler(0,0,90);
        fuelLine=PortObject(sideportWorld,"FuelLine","Fixed first stage service arm",new Vector2(887,328),new Vector2(114,20));
        upperFuelLine=PortObject(sideportWorld,"FuelLine","Fixed upper stage service arm",new Vector2(887,457),new Vector2(123,20));
        fuelLine.rectTransform.pivot=new Vector2(1,.5f);
        upperFuelLine.rectTransform.pivot=new Vector2(1,.5f);
        boarder=PlacePortImage(sideportWorld,"Boarding crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(17,23));

        for(int i=0;i<5;i++)
            cryoVapor.Add(PortObject(sideportWorld,"VaporPuff","Reused cryogenic vapor",Vector2.zero,new Vector2(37,25)));
        ignitionGlow=PortObject(sideportWorld,"IgnitionGlow","Reflected engine light",new Vector2(763,PadSurface),new Vector2(315,90));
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
        for(int i=0;i<exhaustWash.Length;i++)
            exhaustWash[i]=PortObject(sideportWorld,"IgnitionGlow","Exhaust turned sideways by the pad",
                Vector2.zero,new Vector2(128f,24f));
        for(int i=0;i<36;i++)
            launchVapor.Add(PlacePortImage(sideportWorld,"Pooled launch vapor",PortTexture("VaporPuff"),Vector2.zero,new Vector2(110,77)));
        heavyStage=RocketPart("HeavyStage","Booster",HeavyLength);
        leftBooster=PortObject(sideportWorld,"SideBooster","Port booster",Vector2.zero,new Vector2(29,205));
        rightBooster=PortObject(sideportWorld,"SideBooster","Starboard booster",Vector2.zero,new Vector2(29,205));
        orbitalStage=RocketPart("OrbitalStage","Orbital insertion stage",OrbitalLength);
        transferVehicle=RocketPart("TransferVehicle","Selena transport",180*StageScale);
        largeShipSprite=PortTexture("TransferVehicle");
        smallShipSprite=PortTexture("ExpeditionVehicle");
        payloadAdapter=PortObject(sideportWorld,"PayloadAdapter","Payload separation adapter",Vector2.zero,new Vector2(61,46));
        RectTransform freightFront=Stretch("Foreground freight apron",sideportWorld,0,0,0,0);
        PortObject(freightFront,"LiftRails","Cargo lift guide rails",new Vector2(837,133),new Vector2(37,458));
        upperBridge=PortObject(freightFront,"Arm","Cargo bridge rails",new Vector2(YardLiftX,LiftDeckUpper-10f),new Vector2(YardLiftX-HatchLip,13));
        upperBridge.rectTransform.pivot=new Vector2(1,0);
        hoist=PortObject(freightFront,"LiftCar","Cargo hoist",new Vector2(837,150),new Vector2(56,24));
        freightTrailer=PortObject(freightFront,"LiftCar","Multi-container trailer",Vector2.zero,new Vector2(116,13));
        cargoTruck=PortObject(freightFront,"Flatbed","Assigned cargo vehicle",Vector2.zero,new Vector2(86,37));
        for(int slot=0;slot<TruckBatchSize;slot++)
            waitingFreight[slot]=PlacePortImage(freightFront,"Container on truck",FlightPicture("Crate"),Vector2.zero,new Vector2(32,26));
        forklift=PortObject(freightFront,"Forklift","Yard forklift",Vector2.zero,new Vector2(43,46));
        forkMast=PortObject(freightFront,"GroundPipe","Forklift telescopic mast",Vector2.zero,new Vector2(30,7));
        forkMast.rectTransform.pivot=new Vector2(0,.5f);
        forkTines=PortObject(freightFront,"ForkTines","Sliding forklift carriage",Vector2.zero,new Vector2(22,4));
        for(int i=0;i<2;i++) groundCrew.Add(PlacePortImage(freightFront,"Ground crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(16,20)));
        liftCrate=PlacePortImage(freightFront,"Flight container",FlightPicture("Crate"),Vector2.zero,new Vector2(32,26));
        var approach=Rect("Exterior cargo approach",freightFront,Vector2.zero,Vector2.zero,
            new Vector2(HatchLip,0f),new Vector2(PortWidth-HatchLip,PortHeight));
        approach.gameObject.AddComponent<RectMask2D>();
        cargoTrolley=PortObject(approach,"LiftCar","Powered cargo trolley",Vector2.zero,new Vector2(36,9));
        hatchApproachCrate=PlacePortImage(approach,"Container outside cargo hatch",FlightPicture("Crate"),
            Vector2.zero,new Vector2(32,26));
        earthShipFlag=PortObject(transferVehicle.rectTransform,nation.Flag,"US flight insignia",new Vector2(56,43),new Vector2(15,8));
        cargoAperture=Rect("Freight hatch aperture",freightFront,Vector2.zero,Bottom,
            new Vector2(HatchLip-HatchWidth*.5f,LiftDeckUpper-5f),new Vector2(HatchWidth,34));
        Round(Fill(cargoAperture,new Color(.19f,.24f,.29f)));
        cargoAperture.gameObject.AddComponent<RectMask2D>();
        apertureTrolley=PortObject(cargoAperture,"LiftCar","Trolley inside cargo hatch",Vector2.zero,new Vector2(36,9));
        apertureCrate=PlacePortImage(cargoAperture,"Container inside cargo hatch",FlightPicture("Crate"),Vector2.zero,new Vector2(32,26));
        hatchFrame=PortObject(freightFront,"KennedyHatchFrame","Permanent side hatch frame",
            Vector2.zero,new Vector2(30,37));
        cargoHatch=PortObject(freightFront,"KennedyHatch","Recessing shared access hatch",
            new Vector2(HatchLip-HatchWidth*.5f,LiftDeckUpper),new Vector2(HatchWidth,30));
        cargoHatch.rectTransform.pivot=new Vector2(1f,0f);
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
        bool free=!rocketPicker.gameObject.activeSelf && !payloadCard.gameObject.activeSelf && !loadPanel.gameObject.activeSelf && !manifestPanel.gameObject.activeSelf && !launchRisk.gameObject.activeSelf;
        if(free)
            NavigateTravel(ref portPanGoal,ref portZoomGoal,.92f,2.25f,new Vector2(480f,125f),!launching && !countdown);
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
        ridgeFar.rectTransform.anchoredPosition=new Vector2(720+portPan.x*.18f,99-portAltitude*.27f+portPan.y+(1f-portZoom)*284f);
        ridgeNear.rectTransform.anchoredPosition=new Vector2(720+portPan.x*.33f,112-portAltitude*.46f+portPan.y+(1f-portZoom)*284f);
        for(int i=0;i<cloudBank.Count;i++)
        {
            var cloud=cloudBank[i];
            cloud.rectTransform.anchoredPosition=new Vector2(-240+Mathf.Repeat(now*(7+i%3)+i*329f+portPan.x*.13f,2010),
                348+i%3*103-portAltitude*.39f+portPan.y*.18f);
            cloud.color=new Color(1,1,1,(1-altitudeBlend)*(.72f+i%3*.11f));
        }

        Vector2 climb=LaunchFoot+Vector2.up*lift;
        float stackScale=delivery.Small?SmallStackScale:1f;
        Vector2 upperOrigin=climb+Vector2.up*((HeavyLength-1f)*stackScale);
        Vector2 shipOrigin=climb+Vector2.up*((HeavyLength+OrbitalLength-2f)*stackScale);
        heavyStage.rectTransform.sizeDelta=new Vector2(161*StageScale,HeavyLength*stackScale);
        orbitalStage.rectTransform.sizeDelta=new Vector2(161*StageScale,OrbitalLength*stackScale);
        Pose(heavyStage,climb,launchVisible,0);
        float release=LunarDelivery.BoostersRelease;
        float roll=Ease(0,28,release,LunarDelivery.LaunchDuration,seconds);
        bool boosters=launchVisible && !delivery.Small;
        Pose(leftBooster,climb+new Vector2(-BoosterOffset,6f)+Drift(seconds,release,-1f),boosters,roll);
        Pose(rightBooster,climb+new Vector2(BoosterOffset,6f)+Drift(seconds,release,1f),boosters,-roll);
        Pose(orbitalStage,upperOrigin,launchVisible,0);
        Pose(payloadAdapter,upperOrigin+Vector2.up*((OrbitalLength-34f)*stackScale),launchVisible,0);
        transferVehicle.texture=delivery.Small?smallShipSprite:largeShipSprite;
        transferVehicle.rectTransform.sizeDelta=new Vector2((delivery.Small?175f:161f)*StageScale,(delivery.Small?134f:180f)*StageScale);
        Pose(transferVehicle,shipOrigin,launchVisible,0);
        if(earthShipFlag.gameObject.activeSelf==delivery.Small) earthShipFlag.gameObject.SetActive(!delivery.Small);
        float glow=thrust*(1-Ease(0,1,2.7f,6.5f,ignition));
        Pose(ignitionGlow,new Vector2(763,PadSurface),glow>.001f,0);
        ignitionGlow.color=new Color(1f,.59f,.27f,glow*.92f);

        float vacuum=Ease(0,1,3f,12f,seconds);
        float impingement=0f;
        for(int i=0;i<engineJets.Length;i++)
        {
            bool active=launchVisible && ignition>=0 && (i<4 || !delivery.Small && seconds<release);
            Vector2 nozzle=climb+(i<4?new Vector2(CoreNozzles[i],1f):new Vector2(i==4?-BoosterOffset:BoosterOffset,6f));
            float pulse=1f+.07f*Mathf.Sin(now*24f+i*2.1f);
            float requested=(i<4?154f:121f)*(.7f+.3f*thrust)*thrust*pulse;
            float width=28f*(1+vacuum*.72f);
            float length=ClippedExhaustLength(nozzle.x,nozzle.y,width,requested);
            if(active) impingement=Mathf.Max(impingement,thrust*Mathf.Clamp01((requested-length)/42f));
            engineJets[i].rectTransform.sizeDelta=new Vector2(width,length);
            Pose(engineJets[i],nozzle-Vector2.up*length,active && length>.02f,0);
            var surface=jetSurfaces[i];
            if(surface!=null)
            {
                surface.SetFloat("_Drive",thrust);
                surface.SetFloat("_Vacuum",vacuum);
            }
        }

        for(int i=0;i<exhaustWash.Length;i++)
        {
            float side=i==0?-1f:1f;
            var wash=exhaustWash[i];
            wash.uvRect=i==0?new Rect(1,0,-1,1):new Rect(0,0,1,1);
            Pose(wash,new Vector2(LaunchCenter+side*60f,PadSurface),impingement>.01f,0);
            wash.rectTransform.localScale=new Vector3(.55f+impingement*.52f,.7f+impingement*.26f,1f);
            wash.color=new Color(1f,.47f,.15f,impingement*.62f);
        }

        float deluge=countdown?Ease(0,1,3.9f,6.8f,delivery.Elapsed):launching?1-Ease(0,1,.2f,3.6f,seconds):0;
        Pose(waterWest,new Vector2(658,PadSurface),deluge>.001f,0);
        Pose(waterEast,new Vector2(839,PadSurface),deluge>.001f,0);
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
            float x=LaunchFoot.x+CoreNozzles[i%4]+drift;
            float spread=.33f+Mathf.Sqrt(age)*.44f;
            float clearEdge=PadRight-LaunchCenter+55f*spread*1.37f;
            float floor=Ease(PadSurface,RoadSurface,clearEdge,clearEdge+42f,Mathf.Abs(x-LaunchCenter));
            Pose(smoke,new Vector2(x,floor+(1f-descent)*7f+rise),true,0);
            float body=Ease(0,1,.06f,.6f,elapsed)*(1f-Ease(0,1,1.2f,lifetime,elapsed));
            float tint=.63f+i%6*.058f;
            smoke.color=new Color(tint,tint,tint,body*(i%5==0?.69f:.46f));
            smoke.rectTransform.localScale=new Vector3(spread*1.37f,spread*.77f,1f);
        }
    }

    const float SmallStackScale=.65f, BoosterOffset=46f;

    static float ServiceHeight(float height,bool small) =>
        small?LaunchFoot.y+(height-LaunchFoot.y)*SmallStackScale:height;

    const float YardLiftX=837f, LiftDeckLower=153f, LiftDeckUpper=534f, HatchLip=769f, HatchWidth=24f, TrolleyInside=726f;
    const float DepotTruck=105f, BayTruck=686f, TruckDeck=125f;
    const float TruckCargoOffset=3f, ParkedForkX=760f, LiftForkX=866f;
    const float RoadSurface=104f, GarageSill=144f;
    const float BusHome=1273f, BusStop=990f, PassengerStep=933f;
    const float ForkClearance=11f, CarryReach=29f;
    const float PickCargo=.32f, ForkTravel=.40f, ForkAtLift=.51f, LoadLift=.57f;
    const float BridgeTransfer=.77f, CargoInside=.90f, TruckReturn=.75f;

    internal enum CargoSupport { Truck, Fork, Lift, Trolley, Inside }

    internal readonly struct CargoMove
    {
        internal readonly float TruckX, ForkX, DeckY, ForkReach, ForkHeight;
        internal readonly Vector2 Crate, Trolley;
        internal readonly CargoSupport Support;
        internal readonly bool ReturnTrip;
        internal bool Shipped=>Support==CargoSupport.Inside;
        internal CargoMove(float truck,float fork,float deck,float reach,float height,Vector2 crate,
            Vector2 trolley,CargoSupport support,bool returning)
        {
            TruckX=truck; ForkX=fork; DeckY=deck; ForkReach=reach; ForkHeight=height;
            Crate=crate; Trolley=trolley; Support=support; ReturnTrip=returning;
        }
    }

    internal static CargoMove SampleCargoMove(float time) => SampleCargoMoveForVehicle(time,false);

    internal static CargoMove SampleCargoMoveForVehicle(float time,bool small) =>
        SampleBatchCargoMove(time,small,0,true,true);

    internal static CargoMove SampleBatchCargoMove(float time,bool small,int slot,bool first,bool last)
    {
        float upper=ServiceHeight(LiftDeckUpper,small);
        float truck=time<TruckReturn?(first?Ease(DepotTruck,BayTruck,0,.22f,time):BayTruck):
            (last?Ease(BayTruck,DepotTruck,TruckReturn,1,time):BayTruck);
        float fork=time<.60f?Ease(ParkedForkX,LiftForkX,ForkTravel,ForkAtLift,time):
            Ease(LiftForkX,ParkedForkX,.60f,.70f,time);
        float deck=time<.91f?Ease(LiftDeckLower,upper,LoadLift,BridgeTransfer,time):
            Ease(upper,LiftDeckLower,.91f,1,time);
        float pickupReach=ParkedForkX-(BayTruck+TruckCargoOffset-slot*TruckSlotPitch);
        float reach=time<PickCargo?Ease(ForkClearance,pickupReach,.22f,PickCargo,time):
            time<LoadLift?Ease(pickupReach,CarryReach,.355f,ForkTravel,time):
            Ease(CarryReach,ForkClearance,LoadLift,.60f,time);
        float height=time<ForkAtLift?Ease(TruckDeck,LiftDeckLower+7f,PickCargo,.38f,time):
            time<LoadLift?Ease(LiftDeckLower+7f,LiftDeckLower,ForkAtLift,LoadLift,time):
            Ease(LiftDeckLower,TruckDeck,LoadLift,.68f,time);

        // Every position is calculated from its active support, including at the four hand-off points.
        float trolleyX=time<CargoInside?Ease(YardLiftX,TrolleyInside,BridgeTransfer,CargoInside,time):
            Ease(TrolleyInside,YardLiftX,CargoInside,.956f,time);
        var trolley=new Vector2(trolleyX,upper);
        CargoSupport support=time<PickCargo?CargoSupport.Truck:time<LoadLift?CargoSupport.Fork:
            time<BridgeTransfer?CargoSupport.Lift:time<CargoInside?CargoSupport.Trolley:CargoSupport.Inside;
        Vector2 crate=support switch
        {
            CargoSupport.Truck=>new Vector2(truck+TruckCargoOffset-slot*TruckSlotPitch,TruckDeck),
            CargoSupport.Fork=>new Vector2(fork-reach,height),
            CargoSupport.Lift=>new Vector2(YardLiftX,deck),
            CargoSupport.Trolley=>trolley,
            _=>new Vector2(TrolleyInside,upper)
        };
        return new CargoMove(truck,fork,deck,reach,height,crate,trolley,support,last && time>=TruckReturn);
    }

    // The shared garage crossing has one reservation at a time. Stop lines and time windows are
    // also used on reverse departure, so opening a view mid-operation cannot bypass a reservation.
    internal readonly struct VehiclePose
    {
        internal readonly float X, SurfaceY, Depth;
        internal VehiclePose(float x,float depth)
        {
            X=x;
            Depth=depth;
            SurfaceY=Mathf.Lerp(RoadSurface,GarageSill,Mathf.Clamp01(depth/.78f))+
                10f*Mathf.InverseLerp(.78f,1f,depth);
        }
        internal bool InGarage=>Depth>=.999f;
    }

    internal readonly struct GarageTraffic
    {
        internal readonly VehiclePose Bus, Truck, Fork;
        internal readonly float Gate;
        internal GarageTraffic(VehiclePose bus,VehiclePose truck,VehiclePose fork,float gate)
        { Bus=bus; Truck=truck; Fork=fork; Gate=gate; }
    }

    internal static GarageTraffic SampleGarageTraffic(float clock)
    {
        float gate=Ease(0,1,0,.72f,clock)*(1-Ease(0,1,5.62f,LunarDelivery.GroundShelterTime,clock));
        float busDepth=Ease(0,1,.83f,1.75f,clock);
        float forkDepth=Ease(0,1,3.02f,3.64f,clock);
        float truckDepth=Ease(0,1,4.92f,5.52f,clock);
        float forkX=clock<2.0f?Ease(ParkedForkX,980f,.28f,1.64f,clock):Ease(980f,1108f,2.0f,3.02f,clock);
        float truckX=clock<3.72f?Ease(DepotTruck,990f,.74f,3.52f,clock):Ease(990f,1182f,3.72f,4.92f,clock);
        return new GarageTraffic(new VehiclePose(BusHome,busDepth),new VehiclePose(truckX,truckDepth),
            new VehiclePose(forkX,forkDepth),gate);
    }

    void AnimateGroundOperations(LunarDelivery.Stage stage,float now)
    {
        var phase=delivery.GroundOperation(out float progress,out int cargoIndex);
        bool small=delivery.Small;
        float cargoDeck=ServiceHeight(LiftDeckUpper,small);
        Color crateTint=LunarDelivery.ContainerTint(delivery.PackedCargo(cargoIndex)?.Contents);
        liftCrate.color=hatchApproachCrate.color=apertureCrate.color=crateTint;
        bool loading=stage==LunarDelivery.Stage.Loading;
        bool cargo=loading && phase==LunarDelivery.GroundPhase.Cargo;
        bool boarding=loading && phase==LunarDelivery.GroundPhase.Boarding;
        bool evacuation=loading && phase==LunarDelivery.GroundPhase.Evacuate;
        bool parked=stage==LunarDelivery.Stage.Planning || loading;
        float retract=stage==LunarDelivery.Stage.Countdown?Ease(.27f,1,0f,3.65f,delivery.Elapsed):
            evacuation?Ease(0,.27f,0,1,progress):parked?0f:stage==LunarDelivery.Stage.Ready?.27f:1f;
        float across=Mathf.Cos(retract*82f*Mathf.PI/180f);
        Pose(gantryArm,new Vector2(879,ServiceHeight(PassengerDeck,small)+10f),true,0);
        gantryArm.rectTransform.localScale=new Vector3(across,1,1);
        gantryArm.color=Color.Lerp(Color.white,new Color(.58f,.65f,.72f),retract);
        float armRetraction=stage==LunarDelivery.Stage.Countdown?Ease(0,1,.35f,4.45f,delivery.Elapsed):
            stage>=LunarDelivery.Stage.Launch?1f:0f;
        for(int i=0;i<towerRestraints.Length;i++)
        {
            var arm=towerRestraints[i];
            Pose(arm,new Vector2(887f,ServiceHeight(i==0?471f:373f,small)),true,-7f*armRetraction);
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
        int slot=cargo?cargoIndex%TruckBatchSize:0;
        int batchStart=cargoIndex-slot;
        int batchSize=cargo?Mathf.Min(TruckBatchSize,delivery.Containers-batchStart):0;
        CargoMove move=SampleBatchCargoMove(cargo?progress:0f,small,slot,slot==0,slot==batchSize-1);
        float bridge=cargo?Ease(0,1,.68f,.755f,progress)*(1-Ease(0,1,.957f,.995f,progress)):0f;
        upperBridge.rectTransform.localScale=new Vector3(bridge,1,1);
        Pose(upperBridge,new Vector2(YardLiftX,cargoDeck-12f),bridge>.001f,0);
        float hatch=cargo?Ease(0,1,.70f,.765f,progress)*(1-Ease(0,1,.952f,.98f,progress)):
            boarding?BoardingHatch(progress):0f;
        bool open=hatch>.01f;
        bool hullPresent=stage<=LunarDelivery.Stage.Launch;
        float hullLift=stage==LunarDelivery.Stage.Launch?LaunchHeight(delivery.Elapsed):0f;
        float hatchY=cargoDeck+hullLift;
        Pose(hatchFrame,new Vector2(HatchLip-HatchWidth*.5f,hatchY-3f),hullPresent,0);
        cargoHatch.rectTransform.sizeDelta=new Vector2(HatchWidth*(1f-hatch)+2f,30f);
        Pose(cargoHatch,new Vector2(HatchLip,hatchY),hullPresent,0);
        cargoAperture.gameObject.SetActive(open);
        if(open)
        {
            cargoAperture.anchoredPosition=new Vector2(HatchLip-HatchWidth*.5f,cargoDeck-5f);
            var apertureOrigin=new Vector2(HatchLip-HatchWidth,cargoDeck-5f);
            Pose(apertureCrate,move.Crate-apertureOrigin,cargo && move.Support==CargoSupport.Trolley,0);
            Pose(apertureTrolley,move.Trolley-Vector2.up*4.4f-apertureOrigin,cargo && bridge>.99f,0);
        }
        Pose(freightTrailer,new Vector2(move.TruckX-39f,RoadSurface+8f),cargo && batchSize>1,0);
        for(int i=0;i<waitingFreight.Length;i++)
        {
            var waiting=waitingFreight[i];
            bool onboard=cargo && i>slot && i<batchSize;
            if(onboard) waiting.color=LunarDelivery.ContainerTint(delivery.PackedCargo(batchStart+i)?.Contents);
            Pose(waiting,new Vector2(move.TruckX+TruckCargoOffset-i*TruckSlotPitch,TruckDeck),onboard,0);
        }
        Pose(hoist,new Vector2(YardLiftX,move.DeckY-11f),true,0);
        Pose(cargoTruck,new Vector2(move.TruckX,RoadSurface-1.65f),true,0);
        cargoTruck.uvRect=move.ReturnTrip?new Rect(1,0,-1,1):new Rect(0,0,1,1);
        Pose(forklift,new Vector2(move.ForkX,RoadSurface),true,0);
        SetForks(move.ForkX,move.ForkReach,move.ForkHeight,true);
        var approachOrigin=new Vector2(HatchLip,0f);
        Pose(cargoTrolley,move.Trolley-Vector2.up*4.4f-approachOrigin,cargo && bridge>.99f,0);
        Pose(hatchApproachCrate,move.Crate-approachOrigin,cargo && move.Support==CargoSupport.Trolley,0);
        Pose(liftCrate,move.Crate,cargo && move.Support!=CargoSupport.Trolley && !move.Shipped,0);

        bool servicing=loading && (phase==LunarDelivery.GroundPhase.Connect || phase==LunarDelivery.GroundPhase.Fuel ||
            phase==LunarDelivery.GroundPhase.Checks || evacuation && progress<.38f);
        float connected=servicing?(phase==LunarDelivery.GroundPhase.Connect?Ease(0,1,0,1,progress):
            evacuation?Ease(1,0,0,.38f,progress):1f):0f;
        Pose(fuelLine,new Vector2(887,ServiceHeight(328,small)),true,-78f*(1-connected));
        Pose(upperFuelLine,new Vector2(887,ServiceHeight(457,small)),true,-73f*(1-connected));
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
        var traffic=SampleGarageTraffic(clock);
        float shutterHeight=76f*(1f-traffic.Gate);
        garageShutter.rectTransform.sizeDelta=new Vector2(246,shutterHeight);
        garageShutter.uvRect=new Rect(0,traffic.Gate,1,1-traffic.Gate);
        Pose(garageShutter,new Vector2(1200,220f-shutterHeight),shutterHeight>.05f,0);

        if(leaving || clear && clock>0f)
        {
            RenderVehicle(crewBus,traffic.Bus,1.3f);
            RenderVehicle(cargoTruck,traffic.Truck,1.65f);
            RenderVehicle(forklift,traffic.Fork,0f);
            SetForks(traffic.Fork.X,ForkClearance,traffic.Fork.SurfaceY+TruckDeck-RoadSurface,
                traffic.Fork.Depth<.04f);
        }
        else
        {
            RestoreVehicle(crewBus);
            RestoreVehicle(cargoTruck);
            RestoreVehicle(forklift);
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

        static void RenderVehicle(RawImage vehicle,VehiclePose pose,float wheelInset)
        {
            float scale=1f-.25f*pose.Depth;
            Pose(vehicle,new Vector2(pose.X,pose.SurfaceY-wheelInset*scale),!pose.InGarage,0);
            vehicle.rectTransform.localScale=Vector3.one*scale;
            vehicle.color=new Color(1,1,1,1f-Mathf.InverseLerp(.84f,1f,pose.Depth));
        }
    }

    void SetForks(float x,float reach,float surface,bool visible)
    {
        float length=reach+16f;
        forkTines.rectTransform.sizeDelta=new Vector2(length,4f);
        Pose(forkTines,new Vector2(x-length*.5f,surface-4f),visible,0);
        float mount=RoadSurface+8f;
        forkMast.rectTransform.sizeDelta=new Vector2(Mathf.Max(0f,surface-mount),7f);
        Pose(forkMast,new Vector2(x-8f,mount),visible,90f);
    }

    float BoardingHatch(float progress)
    {
        float start=LunarDelivery.CrewBusDrive+LunarDelivery.CrewDoorPause;
        float duration=delivery.Passengers*LunarDelivery.CrewLiftTrip;
        float elapsed=progress*(2f*start+duration)-start;
        if(elapsed<0f || elapsed>=duration) return 0f;
        float phase=Mathf.Repeat(elapsed/LunarDelivery.CrewLiftTrip,1f);
        return Ease(0,1,.56f,.66f,phase)*(1-Ease(0,1,.87f,.96f,phase));
    }

    void AnimateCrewTransport(bool boarding,float progress,float now)
    {
        const float shaft=894f, lower=PassengerGround;
        float upper=ServiceHeight(PassengerDeck,delivery.Small);
        float boardingTime=delivery.Passengers*LunarDelivery.CrewLiftTrip;
        float firstBoarding=LunarDelivery.CrewBusDrive+LunarDelivery.CrewDoorPause;
        float lastBoarding=firstBoarding+boardingTime;
        float departure=lastBoarding+LunarDelivery.CrewDoorPause;
        float elapsed=progress*(departure+LunarDelivery.CrewBusDrive);
        float busX=Ease(BusHome,BusStop,0,LunarDelivery.CrewBusDrive,elapsed);
        if(elapsed>=departure) busX=Ease(BusStop,BusHome,departure,departure+LunarDelivery.CrewBusDrive,elapsed);
        float phase=Mathf.Repeat(Mathf.Max(0,elapsed-firstBoarding)/LunarDelivery.CrewLiftTrip,1f);
        bool atStop=boarding && elapsed>=LunarDelivery.CrewBusDrive && elapsed<departure;
        bool boardingPassenger=atStop && elapsed>=firstBoarding && elapsed<lastBoarding;
        Pose(crewBus,new Vector2(boarding?busX:BusHome,RoadSurface-1.3f),true,0);
        crewBus.uvRect=boarding && elapsed<departure?new Rect(1,0,-1,1):new Rect(0,0,1,1);
        float door=atStop?Ease(0,1,LunarDelivery.CrewBusDrive,LunarDelivery.CrewBusDrive+.35f,elapsed)*
            (1-Ease(0,1,lastBoarding,departure,elapsed)):0;
        Pose(busDoor,new Vector2(busX-44f+door*10f,108f),atStop,0);
        float deck=boardingPassenger?Ease(lower,upper,.28f,.66f,phase):lower;
        if(boardingPassenger && phase>.87f) deck=Ease(upper,lower,.87f,1f,phase);
        Pose(passengerLift,new Vector2(shaft,deck-7f),true,0);
        float cabinDoor=boardingPassenger && (phase<.26f || phase>.67f && phase<.87f)?1f:0f;
        Pose(liftDoor,new Vector2(shaft+cabinDoor*11f,deck-5f),true,0);
        lowerLiftDoor.color=boardingPassenger && phase<.28f?Color.white:new Color(.68f,.74f,.79f);
        var person=phase<.28f?new Vector2(Ease(PassengerStep,shaft,0,.28f,phase),lower):
            new Vector2(Ease(shaft,HatchLip-7f,.66f,.87f,phase),deck);
        Pose(boarder,person,boardingPassenger && phase<.87f,0);
        boarder.uvRect=CrewFrame(phase<.28f || phase>.66f?now:0,true);
    }

    void ResetPortFraming()
    {
        portPan=portPanGoal=Vector2.zero;
        portZoom=portZoomGoal=1f;
    }

    internal static Vector2 ClampPortPan(Vector2 offset,float zoom)
    {
        float horizontal=Mathf.Min(480f*zoom,Mathf.Max(0f,GroundHalfWidth*zoom-PortWidth*.5f-32f));
        return new Vector2(Mathf.Clamp(offset.x,-horizontal,horizontal),
            Mathf.Clamp(offset.y,-125f*zoom,125f*zoom));
    }

    static float Ease(float from,float to,float start,float end,float t) =>
        Mathf.SmoothStep(from,to,Mathf.InverseLerp(start,end,t));

    static Rect CrewFrame(float time,bool reverse)
    {
        float column=(Mathf.FloorToInt(time*7.5f)%4)*.25f;
        return reverse?new Rect(column+.25f,0,-.25f,1):new Rect(column,0,.25f,1);
    }

    internal static float ExhaustSurface(float x,float width)
    {
        float left=x-width*.5f, right=x+width*.5f;
        if(left>=TrenchLeft && right<=TrenchRight) return TrenchSurface;
        return right>=PadLeft && left<=PadRight?PadSurface:RoadSurface;
    }

    internal static float ClippedExhaustLength(float x,float nozzleY,float width,float requested) =>
        Mathf.Clamp(nozzleY-ExhaustSurface(x,width),0f,requested);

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
