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
    RawImage gantryArm, upperBridge, hoist, liftCrate, boarder, jet, cargoTruck, forklift, forkTines, fuelLine, ignitionGlow;
    RawImage crewBus, busDoor, passengerLift, clampLeft, clampRight, serviceTruss;
    readonly List<RawImage> cryoVapor=new List<RawImage>();
    RectTransform sideportWorld, fuelFill;
    const float PortWidth=1440f, PortHeight=810f, GroundHalfWidth=1330f;
    TMPro.TextMeshProUGUI fuelGauge;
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
        fuelLine=PortObject(sideportWorld,"FuelLine","Propellant servicing arm",new Vector2(787,327),new Vector2(76,20));
        for(int i=0;i<3;i++) groundCrew.Add(PlacePortImage(sideportWorld,"Ground crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(16,20)));
        liftCrate=PlacePortImage(sideportWorld,"Flight container",FlightPicture("Crate"),Vector2.zero,new Vector2(32,26));
        boarder=PlacePortImage(sideportWorld,"Boarding crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(17,23));

        for(int i=0;i<5;i++)
            cryoVapor.Add(PortObject(sideportWorld,"VaporPuff","Reused cryogenic vapor",Vector2.zero,new Vector2(37,25)));
        fuelGauge=Label(Rect("Propellant fill",sideportWorld,Vector2.zero,Bottom,new Vector2(797,373),
            new Vector2(155,29)),"",14,Light,TMPro.FontStyles.Bold);
        var meter=Rect("Propellant meter",fuelGauge.rectTransform,Bottom,Bottom,Vector2.zero,new Vector2(150,4));
        Fill(meter,HudTile).raycastTarget=false;
        fuelFill=Rect("Propellant delivered",meter,new Vector2(0,.5f),new Vector2(0,.5f),Vector2.zero,new Vector2(0,4));
        Fill(fuelFill,Accent).raycastTarget=false;
        ignitionGlow=PortObject(sideportWorld,"IgnitionGlow","Reflected engine light",new Vector2(763,123),new Vector2(315,150));
        jet=PortObject(sideportWorld,"Exhaust","Engine plume",Vector2.zero,new Vector2(134,98));
        for(int i=0;i<14;i++)
            launchVapor.Add(PlacePortImage(sideportWorld,"Pooled launch vapor",PortTexture("VaporPuff"),Vector2.zero,new Vector2(110,77)));
        heavyStage=RocketPart("HeavyStage","Booster",HeavyLength);
        orbitalStage=RocketPart("OrbitalStage","Orbital insertion stage",OrbitalLength);
        payloadAdapter=PortObject(sideportWorld,"PayloadAdapter","Payload separation adapter",Vector2.zero,new Vector2(59,18));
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
        bool launching=stage==LunarDelivery.Stage.Launch;
        bool launchVisible=stage<LunarDelivery.Stage.Transit;
        float seconds=launching?delivery.Elapsed:0f;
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
        float thrust=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.92f,seconds));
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

        bool boosterFree=seconds>=5.5f;
        bool upperFree=seconds>=7.55f;
        Vector2 climb=LaunchFoot+Vector2.up*lift;
        Vector2 separation=Drift(seconds,5.5f,-1f);
        Vector2 upperDrift=Drift(seconds,7.55f,1f);
        Pose(heavyStage,climb+separation,launchVisible,boosterFree?Mathf.Min(44f,(seconds-5.5f)*15f):0);
        Pose(orbitalStage,climb+Vector2.up*HeavyLength+upperDrift,launchVisible,upperFree?-Mathf.Min(38f,(seconds-7.55f)*16f):0);
        Pose(payloadAdapter,climb+Vector2.up*(HeavyLength+OrbitalLength-14f)+upperDrift,launchVisible,
            upperFree?-Mathf.Min(38f,(seconds-7.55f)*16f):0);
        Pose(transferVehicle,climb+Vector2.up*(HeavyLength+OrbitalLength),launchVisible,0);
        float throttle=launching?thrust*(.94f+Mathf.Sin(seconds*48f)*.08f):0;
        Pose(ignitionGlow, new Vector2(763,123),launching && seconds<2.8f,0);
        ignitionGlow.color=new Color(1f,.74f,.39f,thrust*(1-Mathf.InverseLerp(.75f,2.8f,seconds))*.79f);
        Vector2 nozzle=climb+Vector2.up*(upperFree?HeavyLength+OrbitalLength:boosterFree?HeavyLength:0f);
        float jetLength=(upperFree?56f:boosterFree?93f:164f)*throttle;
        jet.rectTransform.sizeDelta=new Vector2(upperFree?48f:boosterFree?83f:133f,jetLength);
        Pose(jet,nozzle-Vector2.up*(jetLength-5f),launching,0);

        AnimateGroundOperations(stage,now);
        for(int i=0;i<launchVapor.Count;i++)
        {
            var smoke=launchVapor[i];
            float age=Mathf.Clamp01((seconds-i*.023f)/3.8f);
            float spread=(i-6.5f)*age*62f;
            Pose(smoke,LaunchFoot+new Vector2(spread,-22+age*(80+i%4*17)),launching && age<1f,0);
            smoke.rectTransform.localScale=Vector3.one*(.5f+age*2.5f);
            smoke.color=new Color(.95f,.97f,1f,Mathf.Clamp01(seconds*4f)*(1f-age)*.85f);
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
        float retract=evacuation?Mathf.SmoothStep(0f,1f,progress):parked?0f:1f;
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
        float connected=phase==LunarDelivery.GroundPhase.Connect?Ease(0,1,0,1,progress):
            evacuation?Ease(1,0,0,.38f,progress):1f;
        Pose(fuelLine,new Vector2(854-58*connected,327f),servicing,0);
        fuelLine.color=new Color(1,1,1,phase==LunarDelivery.GroundPhase.Fuel?.71f+Mathf.Sin(now*5f)*.17f:1f);

        AnimateCrewTransport(boarding,progress,now);
        bool fueling=loading && phase==LunarDelivery.GroundPhase.Fuel;
        string gauge=$"ТОПЛИВО  {delivery.FuelFraction:P0}";
        if(fuelGauge.text!=gauge) fuelGauge.text=gauge;
        fuelFill.sizeDelta=new Vector2(150f*delivery.FuelFraction,4);
        fuelGauge.gameObject.SetActive(servicing || stage==LunarDelivery.Stage.Ready || stage==LunarDelivery.Stage.Countdown);
        for(int i=0;i<cryoVapor.Count;i++)
        {
            float age=Mathf.Repeat(now*.82f+i*.22f,1f);
            RawImage vapor=cryoVapor[i];
            Pose(vapor,new Vector2((i%2==0?554f:788f)+age*(i%3-1)*18f,170f+i*1.7f+age*24f),fueling,0);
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
        return 27f*climb*climb;
    }

    static Vector2 Drift(float elapsed,float separation,float side)
    {
        float age=Mathf.Max(0f,elapsed-separation);
        return new Vector2(side*(28f*age+18f*age*age),-105f*age*age);
    }

    static void Pose(RawImage image,Vector2 position,bool visible,float angle)
    {
        if(image.gameObject.activeSelf!=visible) image.gameObject.SetActive(visible);
        image.rectTransform.anchoredPosition=position;
        image.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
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
