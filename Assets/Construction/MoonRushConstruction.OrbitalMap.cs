using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    const float LunarOrbitSpeed=.00125f, EarthRotation=.002f;
    const float OrbitRadiusX=495f, OrbitRadiusY=242f;
    const float EarthDiameter=215.6f, MoonDiameter=112f;
    const int TransferSegments=96;
    static readonly Vector2 EarthCenter=new Vector2(720f,403f);
    static readonly Color TransferMint=new Color(.40f,.91f,.76f,.86f);
    readonly System.Collections.Generic.List<RectTransform> orbitLabels=new System.Collections.Generic.List<RectTransform>();
    RectTransform orbitalWorld, moonObject, tracker, routeLayer;
    TransferRoute launchRoute;
    RectTransform kennedyMarker;
    Material earthSurface, moonSurface;
    Vector2 orbitPan, orbitPanGoal, arrivalMoon;
    int rendezvousFlight=-1;
    bool arrivalRefined;
    float orbitZoom=1f, orbitZoomGoal=1f;
    bool trackVehicle;
    RawImage trackedShip;
    Texture2D expeditionIcon, transportIcon;

    void CreateOrbitView()
    {
        Fill(orbitView,new Color32(3,7,15,255));
        FlightBackdrop(orbitView,"Distant stars","Stars");
        orbitalWorld=Stretch("Earth–Moon system",orbitView,0,0,0,0);
        lunarOrbit=Rect("Smooth lunar orbit",orbitalWorld,Vector2.zero,Middle,EarthCenter,
            new Vector2((OrbitRadiusX+4f)*2f,(OrbitRadiusY+4f)*2f));
        Picture(lunarOrbit,PortTexture("OrbitEllipse"));
        routeLayer=Stretch("Rendezvous track",orbitalWorld,0,0,0,0);
        launchRoute=CreateTransferRoute("Launch trajectory");

        tracker=Rect("Flight marker",orbitalWorld,Vector2.zero,Middle,Vector2.zero,new Vector2(51,51));
        MakeButton(tracker,Color.clear,ShowManifest);
        transportIcon=PortTexture("TransferVehicle");
        expeditionIcon=PortTexture("ExpeditionVehicle");
        trackedShip=Thumbnail(Stretch("Transport icon",tracker,12,7,12,7),transportIcon);
        var shader=Resources.Load<Shader>("Sideport/OrbitalGlobe");
        orbitalShader=shader;
        Globe("Земля","EarthAlbedo",EarthCenter,EarthDiameter,shader,()=>SelectPlanet(planets[3]),out earthSurface);
        kennedyMarker=Rect("Kennedy Space Center · 28.5729 N, 80.6490 W",orbitalWorld,Vector2.zero,Middle,EarthCenter,new Vector2(19,10));
        var flag=Picture(Stretch("Kennedy US flag",kennedyMarker,0,0,0,0),PortTexture(nation.Flag));
        MakeButton(kennedyMarker,Color.clear,()=>SelectPlanet(planets[3]));
        flag.raycastTarget=false;
        moonObject=Globe("Луна","MoonAlbedo",MoonPosition(Time.time),MoonDiameter,shader,()=>SelectPlanet(moonCatalog),out moonSurface);
        BuildPlanetCard();
    }

    void FocusFlightOnMap()
    {
        if(!ShowsTransfer(delivery.State)) return;
        SetSolarView(false);
        trackVehicle=true;
        orbitZoomGoal=1.45f;
    }

    RectTransform Globe(string title,string resource,Vector2 center,float diameter,Shader shader,
        System.Action visit,out Material surface,RectTransform parent=null)
    {
        var body=Rect(title,parent!=null?parent:orbitalWorld,Vector2.zero,Middle,center,Vector2.one*diameter);
        var globe=Picture(Stretch(title+" sphere",body,0,0,0,0),PortTexture(resource));
        surface=null;
        if(shader!=null && shader.isSupported)
        {
            surface=new Material(shader);
            surface.SetFloat("_Earth",resource=="EarthAlbedo"?1f:0f);
            globe.material=surface;
        }
        else
        {
            globe.texture=FlightPicture(resource=="EarthAlbedo"?"Earth":"Moon");
            globe.uvRect=new Rect(0,.75f,.25f,.25f);
            Debug.LogError("MOON RUSH: шейдер OrbitalGlobe недоступен.",this);
        }
        globe.raycastTarget=true;
        globe.gameObject.AddComponent<TravelGlobeHit>().Surface=surface;
        var button=globe.gameObject.AddComponent<Button>();
        button.targetGraphic=globe;
        button.transition=Selectable.Transition.None;
        button.onClick.AddListener(()=>visit());
        var label=Label(Rect(title+" label",body,Bottom,new Vector2(.5f,1f),new Vector2(0,-5),new Vector2(diameter,31)),
            title,21,Light,TMPro.FontStyles.Bold);
        label.alignment=TMPro.TextAlignmentOptions.Center;
        orbitLabels.Add(label.rectTransform);
        return body;
    }

    internal static Vector2 MoonPosition(float time)
    {
        float angle=.25f+time*LunarOrbitSpeed;
        return EarthCenter+new Vector2(Mathf.Cos(angle)*OrbitRadiusX,Mathf.Sin(angle)*OrbitRadiusY);
    }

    internal static Vector3 KennedyGlobePoint(float spin)
    {
        float latitude=28.5729f*Mathf.PI/180f;
        float longitude=(-80.6490f/360f-spin)*2f*Mathf.PI;
        float scale=Mathf.Cos(latitude);
        return new Vector3(Mathf.Sin(longitude)*scale,Mathf.Sin(latitude),Mathf.Cos(longitude)*scale);
    }

    internal static float TransferHeading(float progress,Vector2 destination)
    {
        Vector2 tangent=TransferPoint(Mathf.Min(1f,progress+.01f),destination)-
            TransferPoint(Mathf.Max(0f,progress-.01f),destination);
        return Mathf.Atan2(tangent.y,tangent.x)*Mathf.Rad2Deg-90f;
    }

    internal static Vector2 TransferPoint(float progress,Vector2 destination)
    {
        // A shallow, continuously curving transfer with a tangent departure and a direct approach.
        Vector2 direction=(destination-EarthCenter).normalized;
        Vector2 normal=new Vector2(-direction.y,direction.x);
        Vector2 start=EarthCenter+(direction-normal*.30f).normalized*(EarthDiameter*.375f);
        float range=(destination-start).magnitude;
        Vector2 first=start+direction*(range*.26f)+normal*(range*.30f);
        Vector2 second=destination-direction*(range*.27f)+normal*(range*.13f);
        Vector2 end=destination+(second-destination).normalized*(MoonDiameter*.375f);
        Vector2 a=Vector2.Lerp(start,first,progress), b=Vector2.Lerp(first,second,progress);
        Vector2 c=Vector2.Lerp(second,end,progress);
        return Vector2.Lerp(Vector2.Lerp(a,b,progress),Vector2.Lerp(b,c,progress),progress);
    }

    static bool ShowsTransfer(LunarDelivery.Stage stage) =>
        stage==LunarDelivery.Stage.Launch || stage==LunarDelivery.Stage.Transit;

    void UpdateRendezvous()
    {
        if(delivery.State!=LunarDelivery.Stage.Launch && delivery.State!=LunarDelivery.Stage.Transit) return;
        float eta=Time.time+delivery.Journey+(delivery.State==LunarDelivery.Stage.Launch?LunarDelivery.LaunchDuration:0f)-delivery.Elapsed;
        bool transit=delivery.State==LunarDelivery.Stage.Transit;
        if(rendezvousFlight==delivery.Number && (!transit || arrivalRefined)) return;
        rendezvousFlight=delivery.Number;
        arrivalRefined=transit;
        arrivalMoon=MoonPosition(eta);
    }

    void AnimateOrbit()
    {
        float time=Time.time;
        var moon=MoonPosition(time);
        moonObject.anchoredPosition=moon;
        var earthLight=-planets[3].Position(time);
        SetSunlight(earthSurface,earthLight);
        SetSunlight(moonSurface,earthLight+EarthCenter-moon);
        float earthSpin=Mathf.Repeat(time*EarthRotation,1f);
        if(earthSurface!=null) earthSurface.SetFloat("_Spin",earthSpin);
        Vector3 site=KennedyGlobePoint(earthSpin);
        kennedyMarker.anchoredPosition=EarthCenter+new Vector2(site.x,site.y)*(EarthDiameter*.375f);
        kennedyMarker.gameObject.SetActive(site.z>.08f);
        if(moonSurface!=null) moonSurface.SetFloat("_Spin",Mathf.Repeat(time*LunarOrbitSpeed/(2f*Mathf.PI),1f));
        bool active=ShowsTransfer(delivery.State) && rendezvousFlight==delivery.Number;
        tracker.gameObject.SetActive(active);
        routeLayer.gameObject.SetActive(active || orbitalFlights.Count>0 || commercialFlights.Count>0);
        launchRoute.Root.gameObject.SetActive(active);
        if(active)
        {
            var icon=delivery.Shuttle?ShuttleIcon:delivery.Small?expeditionIcon:transportIcon;
            if(trackedShip.texture!=icon) ShowThumbnail(trackedShip,icon);
            float progress=delivery.Progress;
            tracker.anchoredPosition=TransferPoint(progress,arrivalMoon);
            trackedShip.rectTransform.localRotation=Quaternion.Euler(0,0,TransferHeading(progress,arrivalMoon));
        }

        if(!manifestPanel.gameObject.activeSelf && !JournalBlocksTravelInput())
        {
            if(Input.GetMouseButton(1) || Input.GetMouseButton(2) || Input.GetKey(KeyCode.LeftArrow) ||
                Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow))
            {
                trackVehicle=false;
                followedFlight=null;
                solarOverview=false;
                focusedPlanet=null;
            }
            float previous=orbitZoomGoal;
            NavigateTravel(ref orbitPanGoal,ref orbitZoomGoal,.118f,3.5f,new Vector2(6600f,4050f),true);
            if(previous>=.44f && orbitZoomGoal<.44f && focusedPlanet==null) solarOverview=true;
        }
        if(solarOverview && orbitZoomGoal>.60f)
        {
            solarOverview=false;
            orbitPanGoal=Vector2.zero;
        }
        AnimateSolarSystem(time);
        if(followedFlight!=null)
            orbitPanGoal=(new Vector2(720,405)-followedFlight.Marker.anchoredPosition)*orbitZoomGoal;
        else if(trackVehicle && active) orbitPanGoal=(new Vector2(720,405)-tracker.anchoredPosition)*orbitZoomGoal;
        if(!active) trackVehicle=false;
        float blend=1f-Mathf.Exp(-7f*Time.unscaledDeltaTime);
        orbitZoom=Mathf.Lerp(orbitZoom,orbitZoomGoal,blend);
        orbitPan=Vector2.Lerp(orbitPan,orbitPanGoal,blend);
        orbitalWorld.localScale=Vector3.one*orbitZoom;
        float labelScale=Mathf.Max(1f,.45f/orbitZoom);
        foreach(var label in orbitLabels) label.localScale=Vector3.one*labelScale;
        float lineWidth=Mathf.Clamp(1.7f/Mathf.Max(.12f,orbitZoom),.75f,14f);
        if(active) DrawTransfer(launchRoute,arrivalMoon,delivery.Progress,lineWidth);
        foreach(var flight in orbitalFlights)
            DrawTransfer(flight.Route,flight.Rendezvous,flight.Mission.Progress,lineWidth);
        DrawCommercialFlights(lineWidth);
        orbitalWorld.anchoredPosition=orbitPan;
    }
    sealed class TransferRoute
    {
        internal RectTransform Root;
        internal readonly Image[] Segments=new Image[TransferSegments];
        internal Image FlownTip, RemainingTip;
        internal Vector2 Destination;
        internal float Width;
        internal bool Reverse;
        internal int Completed=-1;
    }

    TransferRoute CreateTransferRoute(string name) =>
        new TransferRoute{Root=Stretch(name,routeLayer,0,0,0,0)};

    void DrawTransfer(TransferRoute route,Vector2 destination,float progress,float width,bool reverse=false)
    {
        int completed=Mathf.Min(TransferSegments,Mathf.FloorToInt(progress*TransferSegments));
        if(route.Completed<0)
        {
            for(int i=0;i<TransferSegments;i++)
                route.Segments[i]=TravelLine(route.Root,Vector2.zero,Vector2.zero,width,TransferMint);
            route.FlownTip=TravelLine(route.Root,Vector2.zero,Vector2.zero,width,TransferMint);
            route.RemainingTip=TravelLine(route.Root,Vector2.zero,Vector2.zero,width,TransferMint);
        }

        bool rebuild=route.Completed<0 || route.Destination!=destination || route.Reverse!=reverse;
        bool resize=Mathf.Abs(route.Width-width)>.10f;
        if(!resize) width=route.Width;
        if(rebuild || resize || completed!=route.Completed)
        {
            int from=rebuild || resize?0:Mathf.Min(completed,route.Completed);
            int to=rebuild || resize?TransferSegments:Mathf.Min(TransferSegments,Mathf.Max(completed,route.Completed)+1);
            for(int i=from;i<to;i++)
            {
                var image=route.Segments[i];
                bool flown=i<completed;
                image.enabled=flown || i>completed && IsTransferDash(i);
                if(rebuild || resize)
                    PositionTransferLine(image,Point(i/(float)TransferSegments),
                        Point((i+1f)/TransferSegments),width);
            }
            route.Destination=destination;
            route.Reverse=reverse;
            route.Width=width;
            route.Completed=completed;
        }

        route.FlownTip.enabled=completed<TransferSegments && progress*TransferSegments>completed;
        route.RemainingTip.enabled=completed<TransferSegments && IsTransferDash(completed);
        if(completed>=TransferSegments) return;
        Vector2 marker=Point(progress);
        if(route.FlownTip.enabled)
            PositionTransferLine(route.FlownTip,Point(completed/(float)TransferSegments),marker,width);
        if(route.RemainingTip.enabled)
            PositionTransferLine(route.RemainingTip,marker,Point((completed+1f)/TransferSegments),width);
        Vector2 Point(float t)=>TransferPoint(reverse?1f-t:t,destination);
    }

    static bool IsTransferDash(int segment) => segment%6<3;

    static void PositionTransferLine(Image image,Vector2 start,Vector2 end,float width)
    {
        Vector2 delta=end-start;
        var rect=image.rectTransform;
        rect.anchoredPosition=(start+end)*.5f;
        rect.sizeDelta=new Vector2(delta.magnitude+Mathf.Min(width*.28f,delta.magnitude*.25f),width);
        rect.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
    }
}
