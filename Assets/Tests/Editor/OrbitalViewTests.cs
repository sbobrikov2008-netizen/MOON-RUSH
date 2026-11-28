using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class OrbitalViewTests
{
    static MethodInfo ViewMath(string name) => Assembly.Load("Assembly-CSharp")
        .GetType("MoonRushConstruction",true).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic);

    [Test]
    public void RendezvousCurveEndsAtTheMovingMoonsFuturePosition()
    {
        var orbit=ViewMath("MoonPosition");
        var route=ViewMath("TransferPoint");
        var current=(Vector2)orbit.Invoke(null,new object[]{0f});
        var future=(Vector2)orbit.Invoke(null,new object[]{26f});
        Assert.That(Vector2.Distance(current,future),Is.GreaterThan(40f));
        var start=(Vector2)route.Invoke(null,new object[]{0f,future});
        var middle=(Vector2)route.Invoke(null,new object[]{.5f,future});
        var finish=(Vector2)route.Invoke(null,new object[]{1f,future});
        Assert.That(Vector2.Distance(finish,future),Is.LessThan(.001f));
        Assert.That(Vector2.Distance(middle,Vector2.Lerp(start,finish,.5f)),Is.GreaterThan(50f));
    }

    [Test]
    public void AscentWaitsForIgnitionAndThenAccelerates()
    {
        var launch=ViewMath("LaunchHeight");
        float Height(float t)=>(float)launch.Invoke(null,new object[]{t});
        Assert.That(Height(.3f),Is.Zero);
        Assert.That(Height(4f)-Height(3f),Is.GreaterThan(Height(3f)-Height(2f)));
    }
}
