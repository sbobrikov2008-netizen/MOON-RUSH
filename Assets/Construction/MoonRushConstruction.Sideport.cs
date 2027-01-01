using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    const float StageScale=.64f, FalconBeam=.88f;
    const float HeavyLength=397f*StageScale, OrbitalLength=155f*StageScale;
    static readonly Vector2 LaunchFoot=new Vector2(LaunchCenter,168f);
    readonly List<RawImage> cloudBank=new List<RawImage>();

    readonly List<RawImage> launchVapor=new List<RawImage>();
    Texture2D largeShipSprite,smallShipSprite;
    RawImage sideSky, sideStars, ridgeFar, ridgeNear, heavyStage, orbitalStage, transferVehicle, payloadAdapter, earthShipFlag;
    RawImage gantryArm, upperBridge, hoist, liftCrate, cargoTrolley, cargoTruck, forklift, forkTines, forkMast, fuelLine, ignitionGlow;
    RawImage hatchApproachCrate;
    RawImage shuttleTank, shuttleLeftBooster, shuttleRightBooster;
    // All launch artwork is rendered with one camera and cropped around each separable part.
    const float ShuttleRenderScale=.423f, ShuttleBoosterOffset=133f*ShuttleRenderScale;
    static readonly Vector2 ShuttleTankBase=new Vector2(0f,-7f)*ShuttleRenderScale;
    static readonly Vector2 ShuttleLeftBase=new Vector2(-118.5f,-7f)*ShuttleRenderScale;
    static readonly Vector2 ShuttleRightBase=new Vector2(118.5f,-7f)*ShuttleRenderScale;
    static readonly Vector2 ShuttleOrbiterBase=new Vector2(0f,4f)*ShuttleRenderScale;
    const float ShuttleBoosterRelease=10.6f, ShuttleTankRelease=12.4f;
    static readonly float[] ShuttleNozzles={-22f,22f};
    readonly RawImage[] exhaustWash=new RawImage[2];
    RawImage boardingCrew, lowerFuelSocket;
    RawImage towerNumber;
    int lastTowerSeconds=int.MinValue;
    RawImage crewBus, passengerLift, liftDoor, lowerLiftDoor;
    readonly RawImage[] towerRestraints=new RawImage[2];
    readonly List<RawImage> cryoVapor=new List<RawImage>();
    RectTransform sideportWorld;
    const float PortWidth=1440f, PortHeight=810f, GroundHalfWidth=1440f;
    readonly RawImage[] boosterMounts=new RawImage[2];
    RawImage leftBooster,rightBooster, upperFuelLine, waterWest, waterEast;
    readonly RawImage[] engineJets=new RawImage[6];
    const int TruckBatchSize=LunarDelivery.GroundTruckBatchSize;
    const float TruckSlotPitch=32f;
    internal static float TruckCrateOffset(int slot) => TruckCargoOffset-slot*TruckSlotPitch;
    readonly RawImage[] waitingFreight=new RawImage[TruckBatchSize];
    Texture2D falconBooster, starshipBooster;
    readonly Material[] jetSurfaces=new Material[6];
    static readonly float[] CoreNozzles={-20.48f,-8.32f,8.32f,19.84f};
    Vector2 portPan, portPanGoal;
    const float PassengerGround=126f, PassengerDeck=541f;
    readonly RawImage[] holdDowns=new RawImage[6];
    const float LaunchZoom=1.05f, ExhaustTail=168f;
    // Surface profile in the side-on artwork: the central exhaust trench opens below the deck.
    const float PadLeft=LaunchCenter-151f, PadRight=LaunchCenter+151f;
    const float LaunchCenter=744f, PadSurface=171f, TrenchSurface=147f;
    const float TrenchLeft=693f, TrenchRight=791f;
    float portZoom=1f, portZoomGoal=1f, portAltitude;
    const float PortCameraReturnDuration=5f;
    float portLaunchExitAt=float.NegativeInfinity;
    bool portCameraReturning;
    Vector2 portBeforeLaunchPan;
    float portBeforeLaunchZoom=1f;

    Texture2D PortTexture(string name)=>Resources.Load<Texture2D>("Sideport/"+name);

    readonly Texture2D[] freightPictures=new Texture2D[3];
    Texture2D moduleFreightPicture;

    Texture2D FreightPicture(LunarDelivery.Cargo cargo) =>
        cargo!=null && cargo.Supply>=0 && cargo.Supply<freightPictures.Length && delivery.SupplyContainers==1
            ?freightPictures[cargo.Supply]:moduleFreightPicture;

    void BuildSideport()
    {
        moduleFreightPicture=FlightPicture("Crate");
        for(int i=0;i<freightPictures.Length;i++) freightPictures[i]=PortTexture(LunarDelivery.SupplyArtwork(i));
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

        PortObject(sideportWorld,"Shadow","Hangar contact shadow",new Vector2(HangarX+10f,HangarBase+2f),new Vector2(352f,25f));
        Facility("Yard","Separate personnel walkway",330,139,366,12);
        Facility("Tanks","Propellant storage",1540,130,295,132);
        Facility("Lamp","Western floodlight",218,128,55,145);
        Facility("Lamp","Eastern floodlight",1432,128,55,145);
        Facility("Pad","Concrete launch deck",LaunchCenter,105,310,75);
        PortObject(sideportWorld,"Road","Foreground freight service lane",new Vector2(736f,91f),new Vector2(340f,17f));
        Facility("Tower","Service tower",897,143,129,475);
        towerNumber=PortObject(sideportWorld,"TowerDigits","Painted tower countdown",
            new Vector2(900.3f,579.3f),new Vector2(20.64f,11.78f));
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
        crewBus=PortObject(sideportWorld,"CrewBus","Crew transport bus",new Vector2(BusHome,RoadSurface-BusWheelInset),new Vector2(BusWidth,BusHeight));
        var backbone=PortObject(sideportWorld,"GroundPipe","Tower propellant riser",new Vector2(912,325),new Vector2(330,18));
        backbone.rectTransform.localRotation=Quaternion.Euler(0,0,90);
        fuelLine=PortObject(sideportWorld,"FuelLine","Fixed first stage service arm",new Vector2(887,328),new Vector2(114,20));
        upperFuelLine=PortObject(sideportWorld,"FuelLine","Fixed upper stage service arm",new Vector2(887,457),new Vector2(123,20));
        fuelLine.rectTransform.pivot=new Vector2(1,.5f);
        upperFuelLine.rectTransform.pivot=new Vector2(1,.5f);
        // The hull is drawn in front of the service tower.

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
        for(int i=0;i<boosterMounts.Length;i++)
        {
            boosterMounts[i]=PortObject(sideportWorld,"BoosterMount","Continuous metallic booster web",Vector2.zero,new Vector2(25f,196f));
            if(i%2==0) boosterMounts[i].uvRect=new Rect(1f,0f,-1f,1f);
        }
        falconBooster=PortTexture("FalconBooster");
        starshipBooster=PortTexture("StarshipBooster");
        leftBooster=PortObject(sideportWorld,"SideBooster","Port booster",Vector2.zero,new Vector2(29,205));
        rightBooster=PortObject(sideportWorld,"SideBooster","Starboard booster",Vector2.zero,new Vector2(29,205));
        heavyStage=RocketPart("HeavyStage","Booster",HeavyLength);
        lowerFuelSocket=PortObject(sideportWorld,"BusDoor","First stage refuelling socket",
            Vector2.zero,new Vector2(6f,8f));
        lowerFuelSocket.color=new Color32(143,164,177,255);
        orbitalStage=RocketPart("OrbitalStage","Orbital insertion stage",OrbitalLength);
        shuttleTank=PortObject(sideportWorld,"ShuttleTank","Shuttle external tank",LaunchFoot,new Vector2(176,971)*ShuttleRenderScale);
        shuttleLeftBooster=PortObject(sideportWorld,"ShuttleBooster","Shuttle left booster",LaunchFoot,new Vector2(111,762)*ShuttleRenderScale);
        shuttleRightBooster=PortObject(sideportWorld,"ShuttleBoosterRight","Shuttle right booster",LaunchFoot,new Vector2(111,762)*ShuttleRenderScale);
        transferVehicle=RocketPart("TransferVehicle","Transfer vehicle",180*StageScale);
        largeShipSprite=PortTexture("TransferVehicle");
        smallShipSprite=PortTexture("ExpeditionVehicle");
        payloadAdapter=PortObject(sideportWorld,"PayloadAdapter","Payload separation adapter",Vector2.zero,new Vector2(61,46));
        RectTransform freightFront=Stretch("Foreground freight apron",sideportWorld,0,0,0,0);
        PortObject(freightFront,"LiftRails","Cargo lift guide rails",new Vector2(837,133),new Vector2(37,458));
        upperBridge=PortObject(freightFront,"Arm","Cargo bridge rails",new Vector2(YardLiftX,LiftDeckUpper-10f),new Vector2(YardLiftX-HatchLip,13));
        upperBridge.rectTransform.pivot=new Vector2(1,0);
        hoist=PortObject(freightFront,"LiftCar","Cargo hoist",new Vector2(837,150),new Vector2(56,24));

        cargoTruck=PortObject(freightFront,"Flatbed","Assigned cargo vehicle",Vector2.zero,new Vector2(130f,37f));
        cargoTruck.rectTransform.pivot=new Vector2(80f/130f,0f);
        boardingCrew=PortObject(sideportWorld,"BoardingAstronaut","Boarding passenger",Vector2.zero,new Vector2(17f,23f));
        boardingCrew.rectTransform.SetSiblingIndex(crewBus.rectTransform.GetSiblingIndex());
        boardingCrew.gameObject.SetActive(false);
        for(int slot=0;slot<TruckBatchSize;slot++)
            waitingFreight[slot]=PlacePortImage(freightFront,"Container on truck",FlightPicture("Crate"),Vector2.zero,new Vector2(32,26));
        forklift=PortObject(freightFront,"Forklift","Yard forklift",Vector2.zero,new Vector2(43,46));
        forkMast=PortObject(freightFront,"GroundPipe","Forklift telescopic mast",Vector2.zero,new Vector2(30,7));
        forkMast.rectTransform.pivot=new Vector2(0,.5f);
        forkTines=PortObject(freightFront,"ForkTines","Sliding forklift carriage",Vector2.zero,new Vector2(22,4));
        liftCrate=PlacePortImage(freightFront,"Flight container",FlightPicture("Crate"),Vector2.zero,new Vector2(32,26));
        var approach=Rect("Exterior cargo approach",freightFront,Vector2.zero,Vector2.zero,
            new Vector2(HatchLip,0f),new Vector2(PortWidth-HatchLip,PortHeight));
        approach.gameObject.AddComponent<RectMask2D>();
        cargoTrolley=PortObject(approach,"LiftCar","Powered cargo trolley",Vector2.zero,new Vector2(36,9));
        hatchApproachCrate=PlacePortImage(approach,"Container outside cargo hatch",FlightPicture("Crate"),
            Vector2.zero,new Vector2(32,26));
        liftCrate.rectTransform.SetAsLastSibling();
        earthShipFlag=PortObject(transferVehicle.rectTransform,nation.Flag,"US flight insignia",new Vector2(56,43),new Vector2(15,8));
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
        // Two contiguous side elevations share a baseline. The left eave rises with its wall.
        const float split=183f, raisedHeight=221f;
        HangarWall(0,split,raisedHeight);
        HangarWall(split,384-split,208f);
        Metal(107,0,9,119,new Color32(103,125,133,255),"Край ворот в плоскости стены");
        Metal(107,4,2,111,new Color32(159,178,180,255),"Металлическая кромка");
        Metal(109,7,6,36,new Color32(217,176,53,255),"Предупреждающая разметка");
        Metal(181,131,2,10,new Color32(162,185,188,255),"Торец уступа крыши");
        RoofVent(143,141,16);
        RoofVent(275,133,20);
        RoofVent(306,133,13);
        WallLight(121,87);
        WallLight(193,83);
        WallLight(335,84);
        Metal(279,66,50,21,new Color32(43,61,73,255),"Табличка ангара");
        var plate=Rect("Номер ангара",sideportWorld,Vector2.zero,Vector2.zero,
            new Vector2(HangarX-192+279,HangarBase+66),new Vector2(50,21));
        Centered(plate,"H-01",13,new Color32(227,235,237,255));
        var caution=Rect("Наклонные полосы",sideportWorld,Vector2.zero,Vector2.zero,
            new Vector2(HangarX-192+109,HangarBase+7),new Vector2(6,36));
        caution.gameObject.AddComponent<RectMask2D>();
        for(int i=0;i<5;i++)
        {
            var stripe=Rect("Чёрная полоса",caution,Vector2.zero,Middle,new Vector2(3,3+i*8),new Vector2(14,3));
            stripe.localRotation=Quaternion.Euler(0,0,34);
            Fill(stripe,new Color32(34,39,42,255)).raycastTarget=false;
        }

        void HangarWall(float x,float width,float height)
        {
            var wall=PortObject(sideportWorld,"Hangar","Обшивка ангара",new Vector2(HangarX-192+x+width*.5f,HangarBase),
                new Vector2(width,height));
            wall.uvRect=new Rect(x/384f,0,width/384f,1);
        }

        void RoofVent(float x,float roof,float width)
        {
            Metal(x,roof,width,8,new Color32(79,101,110,255),"Вентиляционный короб");
            Metal(x,roof+8,width,2,new Color32(141,161,166,255),"Крышка вентиляции");
            Metal(x+3,roof+3,width-6,1,new Color32(32,47,54,255),"Решётка вентиляции");
        }

        void WallLight(float x,float y)
        {
            Metal(x,y,10,7,new Color32(52,70,78,255),"Корпус светильника");
            Metal(x+2,y+2,6,3,new Color32(199,224,219,255),"Рассеиватель светильника");
        }

        void Metal(float x,float y,float width,float height,Color tint,string name)
        {
            Fill(Rect(name,sideportWorld,Vector2.zero,Vector2.zero,new Vector2(HangarX-192+x,HangarBase+y),
                new Vector2(width,height)),tint).raycastTarget=false;
        }

        void Facility(string texture,string title,float x,float y,float width,float height)
        {
            // The supplied artwork has transparent margins of different heights below each footing.
            var (margin,footprint)=texture switch
            {
                "Tanks"=>(8f/144f,.89f),
                "Barrier"=>(2f/31f,.96f),
                "Lamp"=>(4f/246f,.34f),
                "Warehouse"=>(7f/136f,.94f),
                "Control"=>(7f/148f,.94f),
                "Tower"=>(3f/645f,.76f),
                _=>(0f,0f)
            };
            if(texture=="Pad")
            {
                var slab=Rect("Launch deck foundation",sideportWorld,Vector2.zero,Bottom,
                    new Vector2(x,111f),new Vector2(296f,9f));
                Fill(slab,new Color32(93,104,106,255)).raycastTarget=false;
            }
            if(footprint>0f)
            {
                float supportWidth=width*footprint;
                var shadow=PortObject(sideportWorld,"Shadow",title+" contact shadow",new Vector2(x+5f,y-9f),
                    new Vector2(supportWidth*1.1f,15f));
                shadow.color=new Color(.40f,.48f,.50f,.82f);
                var platform=Rect(title+" foundation",sideportWorld,Vector2.zero,Bottom,
                    new Vector2(x,y-7f),new Vector2(supportWidth,8f));
                Fill(platform,new Color32(107,117,117,255)).raycastTarget=false;
                y-=height*margin;
            }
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
        int towerSeconds=countdown?Mathf.Max(0,Mathf.CeilToInt(LunarDelivery.CountdownDuration-delivery.Elapsed)):
            stage==LunarDelivery.Stage.Launch?0:10;
        if(towerSeconds!=lastTowerSeconds)
        {
            lastTowerSeconds=towerSeconds;
            towerNumber.uvRect=new Rect(towerSeconds/11f,0f,1f/11f,1f);
        }
        bool launching=stage==LunarDelivery.Stage.Launch;
        bool launchVisible=rocketSelected && stage<=LunarDelivery.Stage.Launch;
        float seconds=launching?delivery.Elapsed:0f;
        float ignition=countdown?delivery.Elapsed-(LunarDelivery.CountdownDuration-2.7f):
            launching?seconds+2.7f:-1f;
        float lift=LaunchHeight(seconds);
        float now=Time.time;
        float dt=Time.unscaledDeltaTime;
        bool free=!rocketPicker.gameObject.activeSelf && !payloadCard.gameObject.activeSelf && !loadPanel.gameObject.activeSelf && !manifestPanel.gameObject.activeSelf && !launchRisk.gameObject.activeSelf && !cancelFlightPanel.gameObject.activeSelf;
        if(launching)
        {
            portAltitude=AscentCameraAltitude(seconds);
            portZoom=LaunchZoom;
            portPan=Vector2.zero;
        }
        else if(portCameraReturning)
        {
            float elapsed=Time.unscaledTime-portLaunchExitAt;
            float blend=PortCameraReturnBlend(elapsed);
            portAltitude=AscentCameraAltitude(LunarDelivery.LaunchDuration)*(1f-blend);
            portZoom=Mathf.Lerp(LaunchZoom,portZoomGoal,blend);
            portPan=Vector2.Lerp(Vector2.zero,portPanGoal,blend);
            portCameraReturning=elapsed<PortCameraReturnDuration;
        }
        else
        {
            if(free && !countdown)
                NavigateTravel(ref portPanGoal,ref portZoomGoal,.92f,2.25f,new Vector2(480f,125f),true);
            portAltitude=0f;
            portZoom=Mathf.Lerp(portZoom,countdown?LaunchZoom:portZoomGoal,1f-Mathf.Exp(-6f*dt));
            portPan=Vector2.Lerp(portPan,countdown?Vector2.zero:portPanGoal,1f-Mathf.Exp(-8f*dt));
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
        float beam=delivery.Small?FalconBeam:1f;
        Vector2 upperOrigin=climb+Vector2.up*((HeavyLength-1f)*stackScale);
        Vector2 shipOrigin=climb+Vector2.up*((HeavyLength+OrbitalLength-2f)*stackScale);
        heavyStage.rectTransform.sizeDelta=new Vector2(161*StageScale*beam,HeavyLength*stackScale);
        orbitalStage.rectTransform.sizeDelta=new Vector2(161*StageScale*beam,OrbitalLength*stackScale);
        Pose(heavyStage,climb,launchVisible && !delivery.Shuttle,0);
        heavyStage.texture=delivery.Small?falconBooster:starshipBooster;
        float release=LunarDelivery.BoostersRelease;
        float roll=Ease(0,28,release,LunarDelivery.LaunchDuration,seconds);
        bool boosters=launchVisible && !delivery.Small && !delivery.Shuttle;
        Pose(leftBooster,climb+new Vector2(-BoosterOffset,6f)+Drift(seconds,release,-1f),boosters,roll);
        Pose(rightBooster,climb+new Vector2(BoosterOffset,6f)+Drift(seconds,release,1f),boosters,-roll);
        for(int i=0;i<boosterMounts.Length;i++)
        {
            float side=i%2==0?-1f:1f;
            Pose(boosterMounts[i],climb+new Vector2(side*35f,8f),boosters && seconds<release,0f);
        }
        Pose(orbitalStage,upperOrigin,launchVisible && !delivery.Shuttle,0);
        payloadAdapter.rectTransform.localScale=new Vector3(beam,1f,1f);
        Pose(payloadAdapter,upperOrigin+Vector2.up*((OrbitalLength-34f)*stackScale),launchVisible && !delivery.Shuttle,0);
        transferVehicle.texture=delivery.Shuttle?ShuttleIcon:delivery.Small?smallShipSprite:largeShipSprite;
        transferVehicle.rectTransform.sizeDelta=new Vector2((delivery.Small?175f:161f)*StageScale*beam,(delivery.Small?134f:180f)*StageScale);
        bool shuttleVisible=launchVisible && delivery.Shuttle;
        float tankAge=Mathf.Max(0f,seconds-ShuttleTankRelease);
        float boosterAge=Mathf.Max(0f,seconds-ShuttleBoosterRelease);
        Pose(shuttleTank,climb+ShuttleTankBase+new Vector2(0f,-18f*tankAge*tankAge),shuttleVisible,-6f*tankAge);
        Pose(shuttleLeftBooster,climb+ShuttleLeftBase+
            Drift(seconds,ShuttleBoosterRelease,-1f),shuttleVisible,-14f*boosterAge);
        Pose(shuttleRightBooster,climb+ShuttleRightBase+
            Drift(seconds,ShuttleBoosterRelease,1f),shuttleVisible,14f*boosterAge);
        if(delivery.Shuttle) transferVehicle.rectTransform.sizeDelta=new Vector2(414,618)*ShuttleRenderScale;
        Pose(transferVehicle,delivery.Shuttle?climb+ShuttleOrbiterBase:shipOrigin,launchVisible,0);
        earthShipFlag.gameObject.SetActive(!delivery.Small && !delivery.Shuttle);
        float glow=thrust*(1-Ease(0,1,2.7f,6.5f,ignition));
        Pose(ignitionGlow,new Vector2(763,PadSurface),glow>.001f,0);
        ignitionGlow.color=new Color(1f,.59f,.27f,glow*.92f);

        float vacuum=Ease(0,1,3f,12f,seconds);
        float impingement=0f;
        for(int i=0;i<engineJets.Length;i++)
        {
            bool active=launchVisible && ignition>=0 && (i<4 || !delivery.Small && !delivery.Shuttle && seconds<release);
            Vector2 nozzle=climb+(i<4?new Vector2(CoreNozzles[i]*beam,1f):new Vector2(i==4?-BoosterOffset:BoosterOffset,6f));
            if(delivery.Shuttle)
            {
                active=launchVisible && ignition>=0 &&
                    (i<2 || i==2 && seconds<ShuttleTankRelease || i>=4 && seconds<ShuttleBoosterRelease);
                float offset=i<2?ShuttleNozzles[i]*ShuttleRenderScale:i<4?0f:
                    i==4?-ShuttleBoosterOffset:ShuttleBoosterOffset;
                nozzle=climb+new Vector2(offset,i<2?10f*ShuttleRenderScale:0f);
            }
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

    const float SmallStackScale=.65f, BoosterOffset=42f;

    static float ServiceHeight(float height,bool small) =>
        small?LaunchFoot.y+(height-LaunchFoot.y)*SmallStackScale:height;

    const float ShuttleCargoDeck=278f;
    const float YardLiftX=837f, LiftDeckLower=153f, LiftDeckUpper=534f, HatchLip=769f, TrolleyInside=726f;
    const float DepotTruck=105f, BayTruck=686f, TruckDeck=125f;
    const float TruckCargoOffset=3f, ParkedForkX=773f, LiftForkX=866f;
    const float RoadSurface=104f, HangarX=1200f, HangarBase=RoadSurface;
    const float BusHome=1301f, BusStop=990f, BusWidth=99f, BusHeight=39f;
    const float BusWheelInset=BusHeight*3f/89f;
    const float HangarOcclusionEdge=HangarX-192f+107f;
    const float ForkClearance=11f, CarryReach=29f;
    const float PickCargo=.32f, ForkTravel=.40f, ForkAtLift=ForkTravel+(.51f-ForkTravel)/1.5f, LoadLift=.57f;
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

    internal static CargoMove SampleBatchCargoMove(float time,bool small,int slot,bool first,bool last) =>
        SampleBatchCargoMoveAtDeck(time,ServiceHeight(LiftDeckUpper,small),slot,first,last);

    static CargoMove SampleBatchCargoMoveAtDeck(float time,float upper,int slot,bool first,bool last)
    {
        float truck=time<TruckReturn?(first?Ease(DepotTruck,BayTruck,0,.22f/1.5f,time):BayTruck):
            (last?Ease(BayTruck,DepotTruck,TruckReturn,TruckReturn+(1f-TruckReturn)/1.5f,time):BayTruck);
        float fork=time<.60f?Ease(ParkedForkX,LiftForkX,ForkTravel,ForkAtLift,time):
            Ease(LiftForkX,ParkedForkX,.60f,.60f+(.70f-.60f)/1.5f,time);
        float deck=time<.91f?Ease(LiftDeckLower,upper,LoadLift,BridgeTransfer,time):
            Ease(upper,LiftDeckLower,.91f,1,time);
        float pickupReach=ParkedForkX-(BayTruck+TruckCrateOffset(slot));
        float reach=time<PickCargo?Ease(ForkClearance,pickupReach,.22f,PickCargo,time):
            time<LoadLift?Ease(pickupReach,CarryReach,.355f,ForkTravel,time):
            Ease(CarryReach,ForkClearance,LoadLift,.60f,time);
        float height=time<LoadLift?Ease(TruckDeck,LiftDeckLower,.485f,LoadLift,time):
            Ease(LiftDeckLower,TruckDeck,LoadLift,.68f,time);

        // Every position is calculated from its active support, including at the four hand-off points.
        float trolleyX=time<CargoInside?Ease(YardLiftX,TrolleyInside,BridgeTransfer,CargoInside,time):
            Ease(TrolleyInside,YardLiftX,CargoInside,.956f,time);
        var trolley=new Vector2(trolleyX,upper);
        CargoSupport support=time<PickCargo?CargoSupport.Truck:time<LoadLift?CargoSupport.Fork:
            time<BridgeTransfer?CargoSupport.Lift:time<CargoInside?CargoSupport.Trolley:CargoSupport.Inside;
        Vector2 crate=support switch
        {
            CargoSupport.Truck=>new Vector2(truck+TruckCrateOffset(slot),TruckDeck),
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
            SurfaceY=RoadSurface;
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
        var bus=Enter(BusHome,1.05f,2.02f);
        var fork=Enter(Ease(ParkedForkX,1012f,.25f,1.65f,clock),2.18f,3.54f);
        var truck=Enter(Ease(DepotTruck,902f,.64f,3.52f,clock),3.74f,5.52f);
        return new GarageTraffic(bus,truck,fork,gate);

        VehiclePose Enter(float approach,float start,float end)
        {
            float depth=Ease(0f,1f,start,end,clock);
            return new VehiclePose(Mathf.Lerp(approach,1228f,depth),depth);
        }
    }

    void AnimateGroundOperations(LunarDelivery.Stage stage,float now)
    {
        var phase=delivery.GroundOperation(out float progress,out int cargoIndex);
        bool small=rocketSelected && delivery.Small;
        bool padEmpty=!rocketSelected || stage>=LunarDelivery.Stage.Transit;
        bool shuttle=rocketSelected && delivery.Shuttle;
        float cargoDeck=shuttle?ShuttleCargoDeck:ServiceHeight(LiftDeckUpper,small);
        var parcel=delivery.VisualPackedCargo(cargoIndex)?.Contents;
        liftCrate.texture=hatchApproachCrate.texture=FreightPicture(parcel);
        liftCrate.color=hatchApproachCrate.color=Color.white;
        bool loading=stage==LunarDelivery.Stage.Loading;
        bool cargo=loading && phase==LunarDelivery.GroundPhase.Cargo;
        bool boarding=loading && phase==LunarDelivery.GroundPhase.Boarding;
        bool evacuation=loading && phase==LunarDelivery.GroundPhase.Evacuate;
        bool parked=stage==LunarDelivery.Stage.Planning || loading;
        float retract=padEmpty?1f:stage==LunarDelivery.Stage.Countdown?Ease(.27f,1,0f,3.65f,delivery.Elapsed):
            evacuation?Ease(0,.27f,0,1,progress):parked?0f:stage==LunarDelivery.Stage.Ready?.27f:1f;
        float across=Mathf.Cos(retract*82f*Mathf.PI/180f);
        Pose(gantryArm,new Vector2(879,ServiceHeight(PassengerDeck,small)+10f),!shuttle,0);
        float crewHatch=small?LaunchCenter+(HatchLip-LaunchCenter)*FalconBeam:HatchLip;
        gantryArm.rectTransform.sizeDelta=new Vector2(879f-crewHatch,24f);
        gantryArm.rectTransform.localScale=new Vector3(across,1,1);
        gantryArm.color=Color.Lerp(Color.white,new Color(.58f,.65f,.72f),retract);
        float armRetraction=padEmpty?1f:stage==LunarDelivery.Stage.Countdown?Ease(0,1,.35f,4.45f,delivery.Elapsed):
            stage>=LunarDelivery.Stage.Launch?1f:0f;
        for(int i=0;i<towerRestraints.Length;i++)
        {
            var arm=towerRestraints[i];
            Pose(arm,new Vector2(887f,shuttle?(i==0?310f:213f):ServiceHeight(i==0?471f:373f,small)),true,-7f*armRetraction);
            float hullLip=small?LaunchCenter+(HatchLip-LaunchCenter)*FalconBeam:HatchLip;
            arm.rectTransform.sizeDelta=new Vector2(887f-hullLip,29f);
            arm.rectTransform.localScale=new Vector3(
                Mathf.Cos(armRetraction*82f*Mathf.PI/180f),1,1);
        }
        float release=padEmpty?1f:stage==LunarDelivery.Stage.Launch?Ease(0,1,0,LunarDelivery.HoldDownRelease,delivery.Elapsed):
            stage>=LunarDelivery.Stage.Transit?1f:0f;
        for(int i=0;i<holdDowns.Length;i++)
        {
            float side=i%2==0?-1f:1f;
            Pose(holdDowns[i],HoldDownFoot(i),true,side*24f*release);
            float reach=50f-(i/2)*10f+(small?(1f-FalconBeam)*29f:0f);
            holdDowns[i].rectTransform.sizeDelta=new Vector2(reach,31f);
            holdDowns[i].rectTransform.localScale=new Vector3(1f-.73f*release,1f-.36f*release,1f);
        }
        int slot=cargo?cargoIndex%TruckBatchSize:0;
        int batchStart=cargoIndex-slot;
        int batchSize=cargo?Mathf.Min(TruckBatchSize,delivery.VisualContainers-batchStart):0;
        CargoMove move=SampleBatchCargoMoveAtDeck(cargo?progress:0f,cargoDeck,slot,slot==0,slot==batchSize-1);
        float bridge=cargo?Ease(0,1,.68f,.755f,progress)*(1-Ease(0,1,.957f,.995f,progress)):0f;
        upperBridge.rectTransform.localScale=new Vector3(Mathf.Lerp(.22f,1f,bridge),1,1);
        Pose(upperBridge,new Vector2(YardLiftX,cargoDeck-12f),true,0);
        for(int i=0;i<waitingFreight.Length;i++)
        {
            var waiting=waitingFreight[i];
            bool onboard=cargo && i>slot && i<batchSize;
            if(onboard) waiting.texture=FreightPicture(delivery.VisualPackedCargo(batchStart+i)?.Contents);
            Pose(waiting,new Vector2(move.TruckX+TruckCrateOffset(i),TruckDeck),onboard,0);
        }
        Pose(hoist,new Vector2(YardLiftX,move.DeckY-11f),true,0);
        Pose(cargoTruck,new Vector2(move.TruckX,RoadSurface),true,0);
        FaceVehicle(cargoTruck,!move.ReturnTrip);
        Pose(forklift,new Vector2(move.ForkX,RoadSurface),true,0);
        FaceVehicle(forklift,cargo && progress>=ForkTravel && progress<.60f,false);
        SetForks(move.ForkX,move.ForkReach,move.ForkHeight,true);
        var approachOrigin=new Vector2(HatchLip,0f);
        Pose(cargoTrolley,(bridge>.99f?move.Trolley:new Vector2(YardLiftX,cargoDeck))-Vector2.up*4.4f-approachOrigin,true,0);
        Pose(hatchApproachCrate,move.Crate-approachOrigin,cargo && move.Support==CargoSupport.Trolley,0);
        Pose(liftCrate,move.Crate,cargo && move.Support!=CargoSupport.Trolley && !move.Shipped,0);

        bool servicing=loading && (phase==LunarDelivery.GroundPhase.Connect || phase==LunarDelivery.GroundPhase.Fuel ||
            phase==LunarDelivery.GroundPhase.Checks || evacuation && progress<.38f);
        float connected=servicing?(phase==LunarDelivery.GroundPhase.Connect?Ease(0,1,0,1,progress):
            evacuation?Ease(1,0,0,.38f,progress):1f):0f;
        float couplingY=shuttle?221f:ServiceHeight(328f,small);
        float couplingX=LaunchCenter+(shuttle?82f*ShuttleRenderScale:45.5f*StageScale*(small?FalconBeam:1f));
        const float hingeX=887f;
        const float connectorInset=4f/160f;
        fuelLine.rectTransform.sizeDelta=new Vector2((hingeX-couplingX)/(1f-connectorInset),20f);
        Pose(fuelLine,new Vector2(hingeX,couplingY),true,-78f*(1-connected));
        Pose(lowerFuelSocket,new Vector2(couplingX-1f,couplingY-8f),!padEmpty && stage<LunarDelivery.Stage.Launch,0f);
        Pose(upperFuelLine,new Vector2(887,shuttle?291f:ServiceHeight(457,small)),true,-73f*(1-connected));
        AnimateCrewTransport(boarding,progress);
        AnimateEvacuation(stage);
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

    void AnimateEvacuation(LunarDelivery.Stage stage)
    {
        bool leaving=stage==LunarDelivery.Stage.Countdown;
        bool clear=stage>=LunarDelivery.Stage.Launch;
        float restTime=Mathf.Max(0f,delivery.GroundRecoveryClock-8.5f);
        float clock=leaving?Mathf.Min(delivery.GroundClock,LunarDelivery.GroundShelterTime):
            clear?Mathf.Max(0f,LunarDelivery.GroundShelterTime-restTime):0f;
        var traffic=SampleGarageTraffic(clock);

        if(leaving || clear && clock>0f)
        {
            RenderVehicle(cargoTruck,traffic.Truck,0f,leaving,130f);
            RenderVehicle(forklift,traffic.Fork,0f,leaving,43f,false);
            SetForks(traffic.Fork.X,ForkClearance,traffic.Fork.SurfaceY+TruckDeck-RoadSurface,
                traffic.Fork.Depth<.04f);
        }
    }

    static void RenderVehicle(RawImage vehicle,VehiclePose pose,float wheelInset,bool right,float width,bool artFacesRight=true)
    {
        Pose(vehicle,new Vector2(pose.X,pose.SurfaceY-wheelInset),pose.X-width*.5f<HangarOcclusionEdge,0f);
        FaceVehicle(vehicle,right,artFacesRight);
    }

    static void FaceVehicle(RawImage vehicle,bool right,bool artFacesRight=true)
    {
        vehicle.rectTransform.localScale=new Vector3(right==artFacesRight?1f:-1f,1f,1f);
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

    void AnimateCrewTransport(bool boarding,float progress)
    {
        const float shaft=894f, lower=PassengerGround;
        float boardingTime=delivery.Passengers*LunarDelivery.CrewLiftTrip;
        float firstBoarding=LunarDelivery.CrewBusDrive+LunarDelivery.CrewDoorPause;
        float lastBoarding=firstBoarding+boardingTime;
        float departure=lastBoarding+LunarDelivery.CrewDoorPause;
        float elapsed=progress*(departure+LunarDelivery.CrewBusDrive);
        var bus=SampleCrewBus(elapsed,departure);
        float phase=Mathf.Repeat(Mathf.Max(0,elapsed-firstBoarding)/LunarDelivery.CrewLiftTrip,1f);
        bool atStop=boarding && elapsed>=LunarDelivery.CrewBusDrive && elapsed<departure;
        bool boardingPassenger=atStop && elapsed>=firstBoarding && elapsed<lastBoarding;
        Pose(crewBus,new Vector2(bus.x,RoadSurface-BusWheelInset),boarding && bus.visible,0);
        FaceVehicle(crewBus,bus.facesRight);
        var ride=SampleCrewLift(phase,delivery.Small);
        float deck=boardingPassenger?ride.deck:lower;
        Pose(passengerLift,new Vector2(shaft,deck-4f),true,0);
        // Keep the doorway hardware at the jamb so the rider is visible through the glazed cabin.
        float cabinDoor=boardingPassenger && (phase<.30f || phase>.62f && phase<.88f)?1f:0f;
        Pose(liftDoor,new Vector2(shaft+12f+cabinDoor*7f,deck),true,0);
        lowerLiftDoor.color=boardingPassenger && phase<.30f?Color.white:new Color(.68f,.74f,.79f);
        Pose(boardingCrew,ride.passenger,boardingPassenger && phase<.88f,0f);
        float gait=phase<.30f?phase:phase>.62f?phase-.62f:0f;
        float column=(Mathf.FloorToInt(gait*20f)%4)*.25f;
        boardingCrew.uvRect=new Rect(column+.25f,0f,-.25f,1f);
    }

    internal static (float x,bool visible,bool facesRight) SampleCrewBus(float elapsed,float departure)
    {
        bool returnTrip=elapsed>=departure;
        float x=returnTrip?Ease(BusStop,BusHome,departure,departure+LunarDelivery.CrewBusDrive,elapsed):
            Ease(BusHome,BusStop,0,LunarDelivery.CrewBusDrive,elapsed);
        return (x,x-BusWidth*.5f<HangarOcclusionEdge,returnTrip);
    }

    internal static (float deck,Vector2 passenger) SampleCrewLift(float phase,bool small)
    {
        const float shaft=894f;
        float upper=ServiceHeight(PassengerDeck,small);
        float deck=phase<.88f?Ease(PassengerGround,upper,.30f,.62f,phase):Ease(upper,PassengerGround,.88f,1f,phase);
        float hatch=small?LaunchCenter+(HatchLip-LaunchCenter)*FalconBeam:HatchLip;
        float x=phase<.30f?Ease(BusStop-21f,shaft,.01f,.29f,phase):Ease(shaft,hatch,.64f,.88f,phase);
        float y=phase<.30f?Ease(RoadSurface+9f,PassengerGround,.04f,.28f,phase):deck;
        return (deck,new Vector2(x,y));
    }

    void BeginPortCameraReturn()
    {
        portLaunchExitAt=Time.unscaledTime;
        portCameraReturning=true;
        portPanGoal=portBeforeLaunchPan;
        portZoomGoal=portBeforeLaunchZoom;
    }

    internal static float PortCameraReturnBlend(float elapsed) =>
        Ease(0f,1f,0f,PortCameraReturnDuration,elapsed);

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
        if(!allow || JournalBlocksTravelInput()) return;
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
