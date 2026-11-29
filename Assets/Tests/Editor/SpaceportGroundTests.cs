using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class SpaceportGroundTests
{
    static object Sample(float time) => Assembly.Load("Assembly-CSharp").GetType("MoonRushConstruction",true)
        .GetMethod("SampleCargoMove",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{time});

    static T Value<T>(object move,string name)=>
        (T)move.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(move);

    [TestCase(.23f)]
    [TestCase(.32f)]
    [TestCase(.42f)]
    [TestCase(.69f)]
    public void HandoffsDoNotJump(float time)
    {
        var before=Value<Vector2>(Sample(time-.0001f),"Crate");
        var after=Value<Vector2>(Sample(time+.0001f),"Crate");
        Assert.That(Vector2.Distance(before,after),Is.LessThan(.5f));
    }

    [Test]
    public void TruckWaitsForLiftAndReturnsOnlyAfterTheContainerIsOnboard()
    {
        var stopped=Sample(.23f);
        var lifting=Sample(.55f);
        var returning=Sample(.91f);
        Assert.That(Value<float>(lifting,"TruckX"),Is.EqualTo(Value<float>(stopped,"TruckX")));
        Assert.That(Value<float>(lifting,"DeckY"),Is.GreaterThan(Value<float>(stopped,"DeckY")));
        Assert.That(Value<bool>(lifting,"Shipped"),Is.False);
        Assert.That(Value<bool>(returning,"Shipped"),Is.True);
        Assert.That(Value<bool>(returning,"ReturnTrip"),Is.True);
        Assert.That(Value<float>(returning,"TruckX"),Is.LessThan(Value<float>(stopped,"TruckX")));
    }
    [TestCase(.92f)]
    [TestCase(1f)]
    [TestCase(2.25f)]
    public void PortPanningKeepsTheGroundInsideTheViewport(float zoom)
    {
        var clamp=Assembly.Load("Assembly-CSharp").GetType("MoonRushConstruction",true)
            .GetMethod("ClampPortPan",BindingFlags.Static|BindingFlags.NonPublic);
        var lowerRight=(Vector2)clamp.Invoke(null,new object[]{new Vector2(99999,99999),zoom});
        var lowerLeft=(Vector2)clamp.Invoke(null,new object[]{new Vector2(-99999,99999),zoom});
        Assert.That(lowerRight.x+720f,Is.LessThanOrEqualTo(1330f*zoom+.001f));
        Assert.That(-lowerLeft.x+720f,Is.LessThanOrEqualTo(1330f*zoom+.001f));
        Assert.That(lowerRight.y+405f,Is.LessThan(1430f*zoom));
    }
}
