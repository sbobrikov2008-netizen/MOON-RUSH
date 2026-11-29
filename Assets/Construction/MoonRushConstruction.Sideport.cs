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
    RawImage crewBus, busDoor, passengerLift, clampLeft, clampRight, serviceTruss;
    readonly List<RawImage> cryoVapor=new List<RawImage>();
    RectTransform sideportWorld;
    const float PortWidth=1440f, PortHeight=810f, GroundHalfWidth=1330f;
    RawImage leftBooster,rightBooster, upperFuelLine, waterWest, waterEast;
    readonly RawImage[] engineJets=new RawImage[7];
    readonly Material[] jetSurfaces=new Material[7];
    static readonly float[] CoreNozzles={-20.48f,-8.32f,8.32f,19.84f};
    Vector2 portPan, portPanGoal;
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
        PortObject(sideportWorld,"Road","Local service road",new Vector2(824,91),new Vector2(2740,36));
        Facility("Yard","Container handling apron",470,113,565,54);
        Facility("Yard","Technical parking apron",1231,114,341,41);
        Facility("Barrier","Clear zone fence west",590,137,104,19);
        Facility("Barrier","Clear zone fence east",1008,137,104,19);
        Facility("Warehouse","Cargo depot",45,128,345,132);
        Facility("Tanks","Cryogenic service tanks",526,137,190,94);
        Facility("Control","Mission control",335,129,296,128);
        Facility("Hangar","Assembly hangar",1200,129,355,183);
        Facility("Tanks","Propellant storage",1540,130,295,132);
        Facility("Lamp","Western floodlight",218,128,55,145);
        Facility("Lamp","Eastern floodlight",1432,128,55,145);
        Facility("Pad","Concrete launch deck",744,105,310,75);
        Facility("Tower","Service tower",897,143,129,475);
        gantryArm=PortObject(sideportWorld,"CrewGallery","Hinged crew gallery",new Vector2(879,579),new Vector2(126,24));
        gantryArm.rectTransform.pivot=new Vector2(1,.5f);
        serviceTruss=PortObject(sideportWorld,"Arm","Pivoting servicing truss",new Vector2(887,471),new Vector2(103,18));
        serviceTruss.rectTransform.pivot=new Vector2(1,.5f);
        PortObject(sideportWorld,"LiftRails","Passenger lift rails",new Vector2(894,155),new Vector2(24,444));
        PortObject(sideportWorld,"GroundPipe","Propellant feed from reservoir",new Vector2(666,155),new Vector2(272,21));
        passengerLift=PortObject(sideportWorld,"CrewCage","Passenger lift",new Vector2(894,154),new Vector2(33,32));
        clampLeft=PortObject(sideportWorld,"HoldClamp","West hold-down clamp",new Vector2(696,166),new Vector2(42,30));
        clampRight=PortObject(sideportWorld,"HoldClamp","East hold-down clamp",new Vector2(793,166),new Vector2(42,30));
        clampRight.uvRect=new Rect(1,0,-1,1);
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
        for(int i=0;i<3;i++) groundCrew.Add(PlacePortImage(sideportWorld,"Ground crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(16,20)));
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
        for(int i=0;i<14;i++)
            launchVapor.Add(PlacePortImage(sideportWorld,"Pooled launch vapor",PortTexture("VaporPuff"),Vector2.zero,new Vector2(110,77)));
        heavyStage=RocketPart("HeavyStage","Booster",HeavyLength);
        leftBooster=PortObject(sideportWorld,"SideBooster","Port booster",Vector2.zero,new Vector2(25,189));
        rightBooster=PortObject(sideportWorld,"SideBooster","Starboard booster",Vector2.zero,new Vector2(25,189));
        orbitalStage=RocketPart("OrbitalStage","Orbital insertion stage",OrbitalLength);
        payloadAdapter=PortObject(sideportWorld,"PayloadAdapter","Payload separation adapter",Vector2.zero,new Vector2(61,36));
        transferVehicle=RocketPart("TransferVehicle","Selena transport",180*StageScale);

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
        bool launching=stage==LunarDelivery.Stage.Launch || stage==LunarDelivery.Stage.Transit && delivery.Elapsed<8f;
        bool launchVisible=stage<LunarDelivery.Stage.Transit || launching;
        float seconds=stage==LunarDelivery.Stage.Launch?delivery.Elapsed:
            launching?LunarDelivery.LaunchDuration+delivery.Elapsed:0f;
        float ignition=countdown?delivery.Elapsed-(LunarDelivery.CountdownDuration-1.15f):
            launching?seconds+1.15f:-1f;
        float lift=LaunchHeight(seconds);
        float now=Time.time;
        float dt=Time.unscaledDeltaTime;
        bool free=!loadPanel.gameObject.activeSelf && !manifestPanel.gameObject.activeSelf;
        if(free)
            NavigateTravel(ref portPanGoal,ref portZoomGoal,.92f,2.25f,new Vector2(620f,245f),!launching);
        portZoom=Mathf.Lerp(portZoom,launching?1.05f:portZoomGoal,1f-Mathf.Exp(-6f*dt));
        portPan=Vector2.Lerp(portPan,launching?Vector2.zero:portPanGoal,1f-Mathf.Exp(-8f*dt));
        float followTarget=launching?lift+Mathf.SmoothStep(0,95f,seconds/3.6f):0f;
        portAltitude=Mathf.Lerp(portAltitude,followTarget,1f-Mathf.Exp(-(launching?5.8f:2.8f)*dt));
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

        float upperBreak=Mathf.Min(LunarDelivery.UpperRelease,LunarDelivery.LaunchDuration+delivery.Journey*.35f);
        float tilt=-19f*Ease(0,1,4f,15f,seconds);
        float turn=tilt*Mathf.PI/180f;
        float horizontal=Ease(0,225f,5f,30f,seconds);
        Vector2 axis=new Vector2(-Mathf.Sin(turn),Mathf.Cos(turn));
        Vector2 side=new Vector2(axis.y,-axis.x);
        Vector2 climb=LaunchFoot+Vector2.up*lift+Vector2.right*horizontal;
        Vector2 heavyOrigin=climb+Drift(seconds,LunarDelivery.CoreRelease,-.9f);
        Vector2 upperOrigin=climb+axis*(HeavyLength-1f)+Drift(seconds,upperBreak,1.15f);
        Vector2 shipOrigin=climb+axis*(HeavyLength+OrbitalLength-2f);
        Pose(heavyStage,heavyOrigin,launchVisible && seconds<LunarDelivery.CoreRelease+8f,
            tilt+Ease(0,38,LunarDelivery.CoreRelease,LunarDelivery.CoreRelease+7,seconds));
        Pose(leftBooster,climb-side*34f+axis*6f+Drift(seconds,LunarDelivery.BoostersRelease,-1f),
            launchVisible && seconds<LunarDelivery.BoostersRelease+7.5f,tilt+Ease(0,46,LunarDelivery.BoostersRelease,16f,seconds));
        Pose(rightBooster,climb+side*34f+axis*6f+Drift(seconds,LunarDelivery.BoostersRelease,1f),
            launchVisible && seconds<LunarDelivery.BoostersRelease+7.5f,tilt-Ease(0,46,LunarDelivery.BoostersRelease,16f,seconds));
        float upperTilt=tilt-Ease(0,42,upperBreak,upperBreak+4f,seconds);
        float upperTurn=upperTilt*Mathf.PI/180f;
        Vector2 upperAxis=new Vector2(-Mathf.Sin(upperTurn),Mathf.Cos(upperTurn));
        Pose(orbitalStage,upperOrigin,launchVisible && seconds<upperBreak+4f,upperTilt);
        Pose(payloadAdapter,upperOrigin+upperAxis*(OrbitalLength-34f),orbitalStage.gameObject.activeSelf,upperTilt);
        Pose(transferVehicle,shipOrigin,launchVisible,tilt);
        float glow=thrust*(1-Ease(0,1,1.4f,4.4f,ignition));
        Pose(ignitionGlow,new Vector2(763,123),glow>.001f,0);
        ignitionGlow.color=new Color(1f,.74f,.39f,glow*.83f);

        float vacuum=Ease(0,1,3f,12f,seconds);
        for(int i=0;i<engineJets.Length;i++)
        {
            bool active=ignition>=0 && (i<4?seconds<LunarDelivery.CoreRelease:
                i<6?seconds<LunarDelivery.BoostersRelease:seconds>=LunarDelivery.CoreRelease && seconds<upperBreak);
            Vector2 nozzle=i<4?climb+side*CoreNozzles[i]+axis*1.0f:
                i<6?climb+side*(i==4?-34f:34f)+axis*6f:upperOrigin;
            float length=(i<4?129f:i<6?111f:93f)*(.7f+.3f*thrust)*thrust;
            engineJets[i].rectTransform.sizeDelta=new Vector2((i<6?26f:37f)*(1+vacuum*.8f),length);
            Pose(engineJets[i],nozzle-axis*length,active,tilt);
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
        for(int i=0;i<launchVapor.Count;i++)
        {
            var smoke=launchVapor[i];
            float age=Mathf.Clamp01((ignition-i*.082f)/4.75f);
            float spread=(i-6.5f)*age*62f;
            Pose(smoke,LaunchFoot+new Vector2(spread,-22+age*(80+i%4*17)),ignition>i*.082f && age<1f,0);
            smoke.rectTransform.localScale=Vector3.one*(.5f+age*2.5f);
            smoke.color=new Color(.95f,.97f,1f,Mathf.Clamp01(ignition*1.7f)*(1f-age)*.85f);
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
        Pose(gantryArm,new Vector2(879,579),true,-83f*retract);
        Pose(serviceTruss,new Vector2(887,471),true,-81f*retract);
        float release=stage>=LunarDelivery.Stage.Transit?1f:stage==LunarDelivery.Stage.Launch?
            Ease(0,1,0,.46f,delivery.Elapsed):0f;
        Pose(clampLeft,new Vector2(696,166),true,69f*release);
        Pose(clampRight,new Vector2(793,166),true,-69f*release);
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

        for(int i=0;i<groundCrew.Count;i++)
        {
            // Separate sidewalks in the layered side view keep staff away from the logistics lane.
            float start=i==2?937f:166f+i*279f, length=i==2?72f:132f;
            float sample=evacuation?now-progress*LunarDelivery.EvacuateSeconds:now;
            float shift=Mathf.Repeat(sample*.061f+i*.33f,1f);
            float patrol=shift<.5f?Ease(0,length,.12f,.43f,shift):Ease(length,0,.61f,.94f,shift);
            float x=start+patrol;
            if(evacuation) x=Ease(x,i==2?1073f:start,0,1,progress);
            else if(!parked) x=i==2?1073f:start;
            bool walking=evacuation || parked && (shift>.12f && shift<.43f || shift>.61f && shift<.94f);
            groundCrew[i].uvRect=CrewFrame(walking?now+i*.17f:0f,shift>=.5f);
            Pose(groundCrew[i],new Vector2(x,i==2?128f:138+i*4f),true,0);
        }
    }

    void AnimateCrewTransport(bool boarding,float progress,float now)
    {
        const float station=1273f, busStop=974f, shaft=894f, lower=161f, upper=576f;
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
        var person=phase<.28f?new Vector2(Ease(busStop-26f,shaft,0,.28f,phase),Ease(126f,lower,0,.28f,phase)):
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
        float climb=Mathf.Max(0f,seconds-.52f);
        return 2.5f*climb*climb;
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
