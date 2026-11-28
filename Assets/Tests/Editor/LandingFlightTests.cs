using System.Reflection;
using NUnit.Framework;

public sealed class LandingFlightTests
{
    [TestCase(0f, true, false, 229.9f, 230.1f)]
    [TestCase(11.95f, true, false, 0f, .01f)]
    [TestCase(12f, true, false, 0f, 0f)]
    [TestCase(30f, false, false, 0f, 0f)]
    [TestCase(4f, false, true, 20f, 50f)]
    [TestCase(10f, false, true, 279.9f, 280.1f)]
    public void LandingAndDepartureFollowMissionClock(float elapsed, bool descending, bool departing, float minHeight, float maxHeight)
    {
        var operations = Assembly.Load("Assembly-CSharp").GetType("LunarColonyOperations", true);
        MethodInfo evaluate = operations.GetMethod("DeliveryHeight", BindingFlags.Static | BindingFlags.NonPublic);
        float height = (float)evaluate.Invoke(null, new object[] { elapsed, descending, departing });
        Assert.That(height, Is.InRange(minHeight, maxHeight));
    }

    [TestCase(0f, 0f)]
    [TestCase(3f, 0f)]
    [TestCase(20.5f, 68.5f)]
    [TestCase(38f, 137f)]
    [TestCase(190f, 137f)]
    public void LandingGearTransitionsBetweenContactAndStowed(float height, float angle)
    {
        var operations = Assembly.Load("Assembly-CSharp").GetType("LunarColonyOperations", true);
        MethodInfo evaluate = operations.GetMethod("LandingGearAngle", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That((float)evaluate.Invoke(null, new object[] { height }), Is.EqualTo(angle).Within(.002f));
    }
}
