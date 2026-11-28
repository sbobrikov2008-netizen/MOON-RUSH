using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    const float StageScale=.64f;
    const float HeavyLength=397f*StageScale, OrbitalLength=155f*StageScale;
    static readonly Vector2 LaunchFoot=new Vector2(744f,168f);
    readonly List<RawImage> cloudBank=new List<RawImage>();
    readonly List<RawImage> traffic=new List<RawImage>();
    readonly List<RawImage> groundCrew=new List<RawImage>();
    readonly List<RawImage> launchVapor=new List<RawImage>();
    RawImage sideSky, sideStars, ridgeFar, ridgeNear, heavyStage, orbitalStage, transferVehicle;
    RawImage gantryArm, hoist, liftCrate, boarder, jet;
    RectTransform sideportWorld;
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
        PortObject(sideportWorld,"Ground","Grassy coastal grade",new Vector2(700,-75),new Vector2(2660,253));
        PortObject(sideportWorld,"Road","Logistics road",new Vector2(824,89),new Vector2(2740,48));
        Facility("Warehouse","Cargo depot",45,128,345,132);
        Facility("Tanks","Cryogenic service tanks",526,137,190,94);
        Facility("Control","Mission control",335,129,296,128);
        Facility("Hangar","Assembly hangar",1200,129,355,183);
        Facility("Tanks","Propellant storage",1540,130,295,132);
        Facility("Lamp","Western floodlight",218,128,55,145);
        Facility("Lamp","Eastern floodlight",1432,128,55,145);
        Facility("Pad","Concrete launch deck",744,105,310,75);
        Facility("Tower","Service tower",897,143,129,475);
        gantryArm=PortObject(sideportWorld,"Arm","Retracting service bridge",new Vector2(799,483),new Vector2(135,22));
        hoist=PortObject(sideportWorld,"Arm","Cargo hoist platform",new Vector2(828,151),new Vector2(68,10));
        for(int i=0;i<3;i++) traffic.Add(PortObject(sideportWorld,"Hauler","Cargo vehicle",Vector2.zero,new Vector2(68,29)));
        for(int i=0;i<3;i++) groundCrew.Add(PlacePortImage(sideportWorld,"Ground crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(16,20)));
        liftCrate=PlacePortImage(sideportWorld,"Flight container",FlightPicture("Crate"),Vector2.zero,new Vector2(32,26));
        boarder=PlacePortImage(sideportWorld,"Boarding crew",PortTexture("GroundCrew"),Vector2.zero,new Vector2(17,23));

        jet=PortObject(sideportWorld,"Exhaust","Engine plume",Vector2.zero,new Vector2(134,98));
        for(int i=0;i<14;i++)
            launchVapor.Add(PlacePortImage(sideportWorld,"Pooled launch vapor",FlightPicture("Vapor"),Vector2.zero,new Vector2(110,77)));
        heavyStage=RocketPart("HeavyStage","Booster",HeavyLength);
        orbitalStage=RocketPart("OrbitalStage","Orbital insertion stage",OrbitalLength);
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
        bool loading=stage==LunarDelivery.Stage.Loading;
        bool countdown=stage==LunarDelivery.Stage.Countdown;
        bool launching=stage==LunarDelivery.Stage.Launch;
        bool launchVisible=stage<LunarDelivery.Stage.Transit;
        float seconds=launching?delivery.Elapsed:0f;
        float lift=LaunchHeight(seconds);
        float now=Time.time;
        float dt=Time.unscaledDeltaTime;
        bool free=!loadPanel.gameObject.activeSelf && !manifestPanel.gameObject.activeSelf;
        if(free)
            NavigateTravel(ref portPanGoal,ref portZoomGoal,.77f,2.35f,new Vector2(650f,275f),!launching);
        portZoom=Mathf.Lerp(portZoom,launching?1.05f:portZoomGoal,1f-Mathf.Exp(-6f*dt));
        portPan=Vector2.Lerp(portPan,launching?Vector2.zero:portPanGoal,1f-Mathf.Exp(-8f*dt));
        float followTarget=launching?lift+Mathf.SmoothStep(0,95f,seconds/3.6f):0f;
        portAltitude=Mathf.Lerp(portAltitude,followTarget,1f-Mathf.Exp(-(launching?5.8f:2.8f)*dt));
        float shake=launching?Mathf.Max(0f,1f-seconds/2.65f)*4.1f:0f;
        var shakeOffset=new Vector2(Mathf.Sin(seconds*72f),Mathf.Sin(seconds*89f+.3f))*shake;
        sideportWorld.localScale=Vector3.one*portZoom;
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
        Pose(transferVehicle,climb+Vector2.up*(HeavyLength+OrbitalLength),launchVisible,0);
        float throttle=launching?(.93f+Mathf.Sin(seconds*48f)*.09f):0;
        Vector2 nozzle=climb+Vector2.up*(upperFree?HeavyLength+OrbitalLength:boosterFree?HeavyLength:0f);
        float jetLength=(upperFree?56f:boosterFree?93f:164f)*throttle;
        jet.rectTransform.sizeDelta=new Vector2(upperFree?48f:boosterFree?83f:133f,jetLength);
        Pose(jet,nozzle-Vector2.up*(jetLength-5f),launching,0);

        float retract=countdown?Mathf.SmoothStep(0,1,delivery.Elapsed/2.7f):launchVisible && !launching?0:1;
        Pose(gantryArm,new Vector2(810+retract*74f,483),true,12f*retract);
        float batch=loading?Mathf.Repeat(delivery.Elapsed*.33f,1f):0;
        float hoistHeight=loading?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,.79f,batch)):0f;
        Pose(hoist,new Vector2(836,151+hoistHeight*212f),true,0);
        bool hasCargo=loading && delivery.Freight>0;
        Vector2 cratePath=batch<.31f?
            Vector2.Lerp(new Vector2(750,151),new Vector2(836,161),batch/.31f):
            new Vector2(836-Mathf.SmoothStep(0,86,Mathf.InverseLerp(.79f,1f,batch)),161+hoistHeight*212f);
        Pose(liftCrate,cratePath,hasCargo,0);
        float load=loading?Mathf.Clamp01(delivery.Elapsed/delivery.LoadingTime):0;
        boarder.uvRect=CrewFrame(now,false);
        Pose(boarder,new Vector2(838-Mathf.SmoothStep(0,85,Mathf.InverseLerp(.68f,.92f,load)),
            153+Mathf.SmoothStep(0,318,Mathf.InverseLerp(.36f,.68f,load))),loading && delivery.Passengers>0 && load>.36f,0);

        for(int i=0;i<traffic.Count;i++)
        {
            var vehicle=traffic[i];
            float trip=Mathf.Repeat(now*(loading?.124f:.043f)+i*.29f,1f);
            float x=trip<.68f?Mathf.Lerp(-80+i*205,729,Mathf.SmoothStep(0,1,trip/.68f)):
                Mathf.Lerp(729,-80+i*205,(trip-.68f)/.32f);
            Pose(vehicle,new Vector2(x,104+i*3),!launching || seconds<2f,0);
            vehicle.uvRect=trip<.68f?new Rect(0,0,1,1):new Rect(1,0,-1,1);
        }
        for(int i=0;i<groundCrew.Count;i++)
        {
            float walk=Mathf.PingPong(now*11f+i*47,152);
            Pose(groundCrew[i],new Vector2(206+i*182+walk,132+Mathf.Sin(walk*.62f)*.7f),true,0);
            groundCrew[i].uvRect=CrewFrame(now+i*.17f,Mathf.Repeat(now*11f+i*47,304)>152);
        }
        for(int i=0;i<launchVapor.Count;i++)
        {
            var smoke=launchVapor[i];
            float age=Mathf.Clamp01((seconds-i*.023f)/3.8f);
            float spread=(i-6.5f)*age*47f;
            Pose(smoke,LaunchFoot+new Vector2(spread,-22+age*(80+i%4*17)),launching && age<1f,0);
            smoke.rectTransform.localScale=Vector3.one*(.5f+age*2.5f);
            smoke.color=new Color(.95f,.97f,1f,Mathf.Clamp01(seconds*4f)*(1f-age)*.88f);
        }
    }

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
