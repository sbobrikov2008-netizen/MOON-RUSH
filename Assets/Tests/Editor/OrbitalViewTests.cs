using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class OrbitalViewTests
{
    static MethodInfo ViewMath(string name) => Assembly.Load("Assembly-CSharp")
        .GetType("MoonRushConstruction",true).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic);

    [Test]
    public void RendezvousCurveTouchesBothVisibleLimbs()
    {
        var orbit=ViewMath("MoonPosition");
        var route=ViewMath("TransferPoint");
        var current=(Vector2)orbit.Invoke(null,new object[]{0f});
        var future=(Vector2)orbit.Invoke(null,new object[]{26f});
        Assert.That(Vector2.Distance(current,future),Is.InRange(7f,15f));
        var start=(Vector2)route.Invoke(null,new object[]{0f,future});
        var middle=(Vector2)route.Invoke(null,new object[]{.5f,future});
        var finish=(Vector2)route.Invoke(null,new object[]{1f,future});
        Assert.That(Vector2.Distance(finish,future),Is.EqualTo(42f).Within(.001f));
        var earth=(Vector2)route.DeclaringType.GetField("EarthCenter",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        Assert.That(Vector2.Distance(start,earth),Is.EqualTo(80.85f).Within(.001f));
        Assert.That(Vector2.Distance(middle,Vector2.Lerp(start,finish,.5f)),Is.GreaterThan(23f));
    }

    [TestCase(0f)]
    [TestCase(.5f)]
    [TestCase(1f)]
    public void ShipNoseFollowsRendezvousTangent(float progress)
    {
        var route=ViewMath("TransferPoint");
        var moon=(Vector2)ViewMath("MoonPosition").Invoke(null,new object[]{26f});
        var start=(Vector2)route.Invoke(null,new object[]{Mathf.Max(0f,progress-.005f),moon});
        var end=(Vector2)route.Invoke(null,new object[]{Mathf.Min(1f,progress+.005f),moon});
        float angle=(float)ViewMath("TransferHeading").Invoke(null,new object[]{progress,moon});
        var nose=(Vector2)(Quaternion.Euler(0,0,angle)*Vector3.up);
        Assert.That(Vector2.Dot(nose,(end-start).normalized),Is.GreaterThan(.998f));
    }

    [TestCase(.92f)]
    [TestCase(1f)]
    [TestCase(2.25f)]
    public void GroundCameraKeepsTerrainBeyondBothScreenEdges(float zoom)
    {
        var clamp=ViewMath("ClampPortPan");
        float halfGround=(float)clamp.DeclaringType
            .GetField("GroundHalfWidth",BindingFlags.Static|BindingFlags.NonPublic).GetRawConstantValue();
        float halfFrame=720f;
        foreach(float direction in new[]{-1f,1f})
        {
            var pan=(Vector2)clamp.Invoke(null,new object[]{new Vector2(direction*10000f,direction*10000f),zoom});
            Assert.That(halfGround*zoom-Mathf.Abs(pan.x),Is.GreaterThan(halfFrame));
            Assert.That(Mathf.Abs(pan.y),Is.LessThanOrEqualTo(125f*zoom));
        }
    }

    [Test]
    public void AscentWaitsForIgnitionAndThenAccelerates()
    {
        var launch=ViewMath("LaunchHeight");
        float Height(float t)=>(float)launch.Invoke(null,new object[]{t});
        Assert.That(Height(.3f),Is.Zero);
        Assert.That(Height(4f)-Height(3f),Is.GreaterThan(Height(3f)-Height(2f)));
    }

    [Test]
    public void CameraStopsFollowingBeforeTheCarrierAndExhaustLeaveTheFrame()
    {
        var altitude=ViewMath("AscentCameraAltitude");
        var tail=ViewMath("LaunchTailOnScreen");
        float Sample(MethodInfo method,float t)=>(float)method.Invoke(null,new object[]{t});
        Assert.That(Sample(altitude,1.15f),Is.LessThan(15f));
        Assert.That(Sample(altitude,7f),Is.GreaterThan(Sample(altitude,4f)));
        Assert.That(Sample(altitude,14f),Is.EqualTo(Sample(altitude,11f)).Within(.001f));
        Assert.That(Sample(tail,13f),Is.LessThan(810f));
        Assert.That(Sample(tail,15.3f),Is.GreaterThan(810f));
    }

    static object Field(object data,string name) =>
        data.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(data);

    [Test]
    public void FreightKeepsItsSupportAndTheForkliftStopsClearOfTheTruck()
    {
        var sample=ViewMath("SampleCargoMove");
        object At(float t)=>sample.Invoke(null,new object[]{t});
        Vector2 Crate(object move)=>(Vector2)Field(move,"Crate");
        foreach(float boundary in new[]{.32f,.57f,.77f,.90f})
            Assert.That(Vector2.Distance(Crate(At(boundary-.00001f)),Crate(At(boundary+.00001f))),Is.LessThan(.08f));

        for(int i=0;i<=1000;i++)
        {
            var move=At(i/1000f);
            var crate=Crate(move);
            float truck=(float)Field(move,"TruckX"), fork=(float)Field(move,"ForkX");
            Assert.That(fork-truck,Is.GreaterThan(70f));
            switch(Field(move,"Support").ToString())
            {
                case "Truck":
                    Assert.That(crate,Is.EqualTo(new Vector2(truck+3f,125f)));
                    break;
                case "Fork":
                    Assert.That(crate,Is.EqualTo(new Vector2(fork-(float)Field(move,"ForkReach"),(float)Field(move,"ForkHeight"))));
                    break;
                case "Lift":
                    Assert.That(crate,Is.EqualTo(new Vector2(837f,(float)Field(move,"DeckY"))));
                    break;
                case "Trolley":
                    Assert.That(crate,Is.EqualTo((Vector2)Field(move,"Trolley")));
                    break;
            }
        }
        Assert.That(Field(At(.95f),"Support").ToString(),Is.EqualTo("Inside"));
        Assert.That(((Vector2)Field(At(.96f),"Trolley")).x,Is.EqualTo(837f).Within(.001f));
    }

    [Test]
    public void ExpeditionCargoBridgeConnectsAtTheLowerHatchWithoutAJump()
    {
        var method=ViewMath("SampleCargoMoveForVehicle");
        object Sample(float t,bool small)=>method.Invoke(null,new object[]{t,small});
        Vector2 Crate(float t,bool small)=>(Vector2)Field(Sample(t,small),"Crate");
        Assert.That(Crate(.85f,true).y,Is.LessThan(Crate(.85f,false).y));
        foreach(bool small in new[]{true,false})
        foreach(float handoff in new[]{.32f,.57f,.77f,.90f})
            Assert.That(Vector2.Distance(Crate(handoff-.00001f,small),Crate(handoff+.00001f,small)),Is.LessThan(.08f));
    }

    [TestCase(true,1)]
    [TestCase(true,5)]
    [TestCase(false,3)]
    [TestCase(false,7)]
    public void TruckCarriesEveryContainerWithinThePlatformAcrossBatches(bool small,int count)
    {
        var sample=ViewMath("SampleBatchCargoMove");
        for(int index=0;index<count;index++)
        {
            int slot=index%3;
            bool last=slot==2 || index==count-1;
            var args=new object[]{.10f,small,slot,slot==0,last};
            var frame=sample.Invoke(null,args);
            float center=((Vector2)Field(frame,"Crate")).x-(float)Field(frame,"TruckX");
            Assert.That(center-16f,Is.GreaterThanOrEqualTo(-80f));
            Assert.That(center+16f,Is.LessThanOrEqualTo(20f));
            Assert.That(((Vector2)Field(frame,"Crate")).y,Is.EqualTo(125f));
            args[0]=1f;
            float finalTruck=(float)Field(sample.Invoke(null,args),"TruckX");
            Assert.That(finalTruck,Is.EqualTo(last?105f:686f));
        }
    }

    [Test]
    public void TruckRemainsAtTheBayBetweenContainersInOneBatch()
    {
        var sample=ViewMath("SampleBatchCargoMove");
        object At(float t,int slot,bool first,bool last)=>sample.Invoke(null,new object[]{t,true,slot,first,last});
        float Truck(object state)=>(float)Field(state,"TruckX");
        Vector2 Crate(object state)=>(Vector2)Field(state,"Crate");
        float bay=Truck(At(.4f,0,true,false));
        Assert.That(Truck(At(0f,0,true,false)),Is.LessThan(bay));
        Assert.That(Truck(At(1f,0,true,false)),Is.EqualTo(bay));
        Assert.That(Truck(At(0f,1,false,false)),Is.EqualTo(bay));
        Assert.That(Truck(At(1f,1,false,false)),Is.EqualTo(bay));
        Assert.That(Truck(At(1f,2,false,true)),Is.LessThan(bay));
        Assert.That(Crate(At(.28f,1,false,false)).x,Is.LessThan(Crate(At(.28f,0,true,false)).x));
        Assert.That(Vector2.Distance(Crate(At(.32f-.00001f,2,false,true)),Crate(At(.32f+.00001f,2,false,true))),Is.LessThan(.08f));
    }

    [Test]
    public void CrewBusEmergesFromTheFacadeAndReturnsFacingForwards()
    {
        var sample=ViewMath("SampleCrewBus");
        const float departure=28f;
        (float x,bool visible,bool facesRight) At(float seconds)=>
            ((float,bool,bool))sample.Invoke(null,new object[]{seconds,departure});
        Assert.That(At(0f).visible,Is.False);
        Assert.That(At(7f).visible,Is.True);
        Assert.That(At(7f).facesRight,Is.False);
        Assert.That(At(9f).x,Is.EqualTo(At(departure-1f).x));
        Assert.That(At(departure+1f).visible,Is.True);
        Assert.That(At(departure+1f).facesRight,Is.True);
        Assert.That(At(departure+10f).visible,Is.False);
        Assert.That(At(departure+10f).x,Is.EqualTo(At(0f).x));
    }

    [Test]
    public void ForkliftClearsTheFullWidthOfTheFreightTruck()
    {
        var sample=ViewMath("SampleCargoMoveForVehicle");
        for(int frame=0;frame<=200;frame++)
        {
            var move=sample.Invoke(null,new object[]{frame/200f,false});
            float gap=(float)Field(move,"ForkX")-(float)Field(move,"TruckX");
            Assert.That(gap,Is.GreaterThanOrEqualTo((130f+43f)*.5f));
        }
    }

    [Test]
    public void GarageTrafficWaitsAtStopLinesAndCrossesOnlyThroughTheOpenGate()
    {
        var sample=ViewMath("SampleGarageTraffic");
        object At(float t)=>sample.Invoke(null,new object[]{t});
        float Position(float t,string vehicle)=>(float)Field(Field(At(t),vehicle),"X");
        Assert.That(Position(1.66f,"Fork"),Is.EqualTo(Position(1.98f,"Fork")));
        Assert.That(Position(3.54f,"Truck"),Is.EqualTo(Position(3.71f,"Truck")));

        for(int i=0;i<=645;i++)
        {
            var traffic=At(i/100f);
            var bus=Field(traffic,"Bus");
            var truck=Field(traffic,"Truck");
            var fork=Field(traffic,"Fork");
            CheckPair(bus,99f,39f,truck,86f,37f);
            CheckPair(bus,99f,39f,fork,43f,46f);
            CheckPair(truck,86f,37f,fork,43f,46f);
            foreach(var vehicle in new[]{bus,truck,fork})
            {
                float depth=(float)Field(vehicle,"Depth");
                if(depth>0f && depth<1f)
                    Assert.That(Field(traffic,"Gate"),Is.EqualTo(1f).Within(.001f));
            }
        }

        static void CheckPair(object a,float widthA,float heightA,object b,float widthB,float heightB)
        {
            float depthA=(float)Field(a,"Depth"), depthB=(float)Field(b,"Depth");
            if(depthA>=.999f || depthB>=.999f) return;
            float ax=(float)Field(a,"X"), bx=(float)Field(b,"X");
            float ay=(float)Field(a,"SurfaceY"), by=(float)Field(b,"SurfaceY");
            bool separated=Mathf.Abs(ax-bx)>(widthA*(1-.25f*depthA)+widthB*(1-.25f*depthB))*.5f ||
                ay+heightA*(1-.25f*depthA)<by || by+heightB*(1-.25f*depthB)<ay;
            Assert.That(separated,Is.True);
        }
    }

    [Test]
    public void ExhaustStartsInTheTrenchClipsAgainstItsShouldersAndRegainsFullLength()
    {
        var sample=ViewMath("ClippedExhaustLength");
        float Length(float x,float y,float width,float intended) =>
            (float)sample.Invoke(null,new object[]{x,y,width,intended});
        Assert.That(Length(744f,169f,28f,154f),Is.EqualTo(22f).Within(.001f));
        Assert.That(Length(778f,174f,28f,121f),Is.EqualTo(3f).Within(.001f));
        Assert.That(Length(795f,169f,28f,154f),Is.Zero);
        Assert.That(Length(744f,350f,28f,154f),Is.EqualTo(154f));
        Assert.That(Length(910f,130f,28f,154f),Is.EqualTo(26f).Within(.001f));

        var height=ViewMath("LaunchHeight");
        var surface=ViewMath("ExhaustSurface");
        foreach(float x in new[]{710f,723.52f,735.68f,752.32f,763.84f,778f})
            for(int i=0;i<=306;i++)
            {
                float lift=(float)height.Invoke(null,new object[]{i*.05f});
                float nozzle=169f+lift, width=28f;
                float length=Length(x,nozzle,width,154f);
                float floor=(float)surface.Invoke(null,new object[]{x,width});
                if(length>0f) Assert.That(nozzle-length,Is.GreaterThanOrEqualTo(floor-.001f));
            }
    }

    [Test]
    public void KennedyMarkerUsesTheSameLongitudeAndRotationAsTheGlobe()
    {
        var site=ViewMath("KennedyGlobePoint");
        Vector3 Point(float spin)=>(Vector3)site.Invoke(null,new object[]{spin});
        var florida=Point(-80.649f/360f);
        Assert.That(florida.x,Is.EqualTo(0f).Within(.001f));
        Assert.That(florida.y,Is.EqualTo(Mathf.Sin(28.5729f*Mathf.Deg2Rad)).Within(.001f));
        Assert.That(florida.z,Is.GreaterThan(.8f));
        Assert.That(Point(-80.649f/360f+.5f).z,Is.LessThan(0f));
    }
}
