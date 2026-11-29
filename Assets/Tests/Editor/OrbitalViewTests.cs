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
}
