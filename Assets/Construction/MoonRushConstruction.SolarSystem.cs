using UnityEngine;
using UnityEngine.UI;

public sealed partial class MoonRushConstruction
{
    sealed class Planet
    {
        internal readonly string Name, Map, Kind, Description;
        internal readonly float Orbit, Speed, Phase, Diameter, Spin;
        internal RectTransform Body;
        internal Material Surface;
        internal Planet(string name,string map,string kind,string description,float orbit,float speed,float phase,float diameter,float spin)
        {
            Name=name; Map=map; Kind=kind; Description=description;
            Orbit=orbit; Speed=speed; Phase=phase; Diameter=diameter; Spin=spin;
        }
        internal Vector2 Position(float time)
        {
            float angle=time*Speed+Phase;
            return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)*.55f)*Orbit;
        }
    }

    readonly Planet[] planets={
        new Planet("Солнце","Sun","Звезда","Звезда главной последовательности. Её излучение определяет освещение и тепловой баланс планет.",0,0,0,830,.0008f),
        new Planet("Меркурий","Mercury","Каменистая планета","Ближайшая к Солнцу планета. Почти лишена атмосферы и покрыта ударными кратерами.",850,.0015f,2.85f,170,.00035f),
        new Planet("Венера","Venus","Каменистая планета","Скрыта плотной атмосферой из углекислого газа. Сильный парниковый эффект нагревает поверхность.",1330,.0011f,4.45f,244,-.00038f),
        new Planet("Земля","EarthAlbedo","Каменистая планета","Океаны и облака покрывают значительную часть поверхности. Отсюда отправляются рейсы лунной экспедиции.",1840,.00079f,.31f,0,0),
        new Planet("Марс","Mars","Каменистая планета","Оксиды железа придают грунту красный оттенок. Его полярные шапки содержат лёд.",2380,.00067f,5.48f,206,.0009f),
        new Planet("Юпитер","Jupiter","Газовый гигант","Крупнейшая планета системы. Облачные пояса и долговечные вихри формируются в водородно-гелиевой атмосфере.",3030,.00043f,3.84f,398,.002f),
        new Planet("Сатурн","Saturn","Газовый гигант","Кольца состоят главным образом из частиц водяного льда и каменистой пыли.",3680,.00032f,2.1f,347,.0015f),
        new Planet("Уран","Uranus","Ледяной гигант","Метан поглощает красный свет. Ось вращения планеты сильно наклонена к плоскости орбиты.",4250,.00025f,.88f,246,-.0011f),
        new Planet("Нептун","Neptune","Ледяной гигант","Самая дальняя из восьми планет. В её атмосфере наблюдаются штормы и сильные ветры.",4800,.00019f,5.99f,235,.0013f),
    };
    readonly Planet moonCatalog=new Planet("Луна","MoonAlbedo","Спутник Земли",
        "Скалистый спутник с ударными кратерами и базальтовыми морями. Здесь находится база MOON RUSH.",0,0,0,0,0);
    const float SolarViewZoom=.125f;
    RectTransform outerWorld, planetCard, planetVisit;
    TMPro.TextMeshProUGUI planetDetails, planetVisitLabel;
    Planet focusedPlanet;
    bool solarOverview;
    RectTransform lunarOrbit;
    Shader orbitalShader;

    void BuildSolarSystem(Shader shader)
    {
        outerWorld=Stretch("Heliocentric orbits",orbitalWorld,0,0,0,0);
        outerWorld.SetSiblingIndex(0);
        for(int i=1;i<planets.Length;i++)
        {
            float radius=planets[i].Orbit;
            var ellipse=Rect(planets[i].Name+" orbit",outerWorld,Vector2.zero,Middle,Vector2.zero,
                new Vector2(radius*2f,1.1f*radius));
            Picture(ellipse,PortTexture("OrbitEllipse"));
        }
        for(int i=0;i<planets.Length;i++)
        {
            Planet body=planets[i];
            if(body==planets[3]) continue;
            body.Body=Globe(body.Name,body.Map,Vector2.zero,body.Diameter,shader,()=>SelectPlanet(body),out body.Surface,outerWorld);
            if(i==0 && body.Surface!=null) body.Surface.SetFloat("_Solar",1);
            if(body.Map=="Saturn")
            {
                var ring=Picture(Rect("Saturn rings",body.Body,Middle,Middle,Vector2.zero,
                    new Vector2(body.Diameter*1.7f,body.Diameter*.86f)),PortTexture("SaturnRing"));
                ring.rectTransform.localRotation=Quaternion.Euler(0,0,-19f);
                ring.transform.SetSiblingIndex(0);
            }
        }
        outerWorld.gameObject.SetActive(false);
    }

    void BuildPlanetCard()
    {
        planetCard=TravelPanel(orbitView,"Planet dossier",1017,365,382,207);
        planetDetails=TravelLabel(planetCard,"",16,177,345,114,16,Light);
        planetVisit=TravelButton(planetCard,"",16,53,291,38,()=>
        {
            if(focusedPlanet==planets[3]) ShowTravel(2);
            if(focusedPlanet==moonCatalog) ShowTravel(0);
        }).GetComponent<RectTransform>();
        planetVisitLabel=planetVisit.GetComponentInChildren<TMPro.TextMeshProUGUI>();
        TravelButton(planetCard,"×",327,199,41,33,()=>planetCard.gameObject.SetActive(false));
        planetCard.gameObject.SetActive(false);
    }

    void SelectPlanet(Planet body)
    {
        followedFlight=null;
        focusedPlanet=body;
        solarOverview=false;
        trackVehicle=false;
        bool local=body==planets[3] || body==moonCatalog;
        orbitZoomGoal=local?1.2f:.86f;
        planetDetails.text=body==planets[3]?$"Земля\n{nation.Spaceport} · NASA\n{nation.State}, {nation.Name}\n28,5729° с. ш. · 80,6490° з. д.":
            body.Name+"\n"+body.Kind+"\n"+body.Description;
        planetVisit.gameObject.SetActive(local);
        planetVisitLabel.text=body==moonCatalog?"Открыть лунную базу":"Открыть космодром";
        planetCard.gameObject.SetActive(true);
    }

    void SetSolarView(bool solar)
    {
        solarOverview=solar;
        focusedPlanet=null;
        trackVehicle=false;
        planetCard.gameObject.SetActive(false);
        orbitZoomGoal=solar?SolarViewZoom:1f;
        if(!solar) orbitPanGoal=Vector2.zero;
    }

    void AnimateSolarSystem(float time)
    {
        Vector2 sun=EarthCenter-planets[3].Position(time);
        bool show=orbitZoom<.72f || orbitZoomGoal<.72f || solarOverview ||
            focusedPlanet!=null && focusedPlanet!=moonCatalog && focusedPlanet!=planets[3];
        if(show && outerWorld==null) BuildSolarSystem(orbitalShader);
        if(outerWorld!=null) outerWorld.gameObject.SetActive(show);
        if(show)
        {
            for(int i=0;i<outerWorld.childCount;i++)
            {
                if(i>=planets.Length-1) break;
                ((RectTransform)outerWorld.GetChild(i)).anchoredPosition=sun;
            }
            foreach(var body in planets)
            {
                if(body.Body==null) continue;
                var position=body.Position(time)+sun;
                body.Body.anchoredPosition=position;
                if(body.Surface==null) continue;
                body.Surface.SetFloat("_Spin",Mathf.Repeat(time*body.Spin,1));
                SetSunlight(body.Surface,sun-position);
            }
        }
        lunarOrbit.gameObject.SetActive(orbitZoom>.23f);
        if(solarOverview) orbitPanGoal=(EarthCenter-sun)*orbitZoomGoal;
        else if(focusedPlanet!=null)
        {
            Vector2 position=focusedPlanet==moonCatalog?MoonPosition(time):
                focusedPlanet==planets[3]?EarthCenter:focusedPlanet.Position(time)+sun;
            orbitPanGoal=(EarthCenter-position)*orbitZoomGoal;
        }
    }

    static void SetSunlight(Material surface,Vector2 direction)
    {
        if(surface==null || direction.sqrMagnitude<.001f) return;
        var light=direction.normalized;
        surface.SetVector("_LightDir",new Vector4(light.x,light.y,.61f,0));
    }

    void DisposeSolarSystem()
    {
        foreach(var body in planets)
            if(body.Surface!=null) Destroy(body.Surface);
    }
}
