using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;

public sealed class LunarDeliveryTests
{
    [Test]
    public void ManifestLocksForFlightAndDeliveryIsCountedOnce()
    {
        const BindingFlags instance=BindingFlags.Instance|BindingFlags.NonPublic;
        var missionType=Assembly.Load("Assembly-CSharp").GetType("LunarDelivery",true);
        var payloadType=missionType.GetNestedType("Cargo",BindingFlags.NonPublic);
        var categories=missionType.GetNestedType("Category",BindingFlags.NonPublic);
        var mission=Activator.CreateInstance(missionType,true);
        missionType.GetField("MassLimit",instance).SetValue(mission,1000);
        missionType.GetField("Journey",instance).SetValue(mission,2f);

        var payload=Activator.CreateInstance(payloadType,true);
        payloadType.GetField("Name",instance).SetValue(payload,"Полевое оборудование");
        payloadType.GetField("Kilograms",instance).SetValue(payload,600);
        payloadType.GetField("Kind",instance).SetValue(payload,Enum.Parse(categories,"Supplies"));
        ((IList)missionType.GetField("Items",instance).GetValue(mission)).Add(payload);

        object Call(string name,params object[] args)=>missionType.GetMethod(name,instance).Invoke(mission,args);
        object Value(string name)=>missionType.GetProperty(name,instance).GetValue(mission);
        string Stage()=>Value("State").ToString();

        Assert.That(Call("Adjust",payload,1),Is.True);
        Assert.That(Call("Adjust",payload,1),Is.False);
        Assert.That(Call("Begin"),Is.True);
        Assert.That(Call("Adjust",payload,-1),Is.False);
        Call("Launch");
        Assert.That(Stage(),Is.EqualTo("Loading"));
        float duration=(float)Value("LoadingTime");
        Call("Tick",16f);
        Assert.That(Value("FuelFraction"),Is.EqualTo(.8f).Within(.01f));
        Call("Launch");
        Assert.That(Stage(),Is.EqualTo("Loading"));
        Call("Tick",duration-16f);
        Assert.That(Value("FuelFraction"),Is.EqualTo(1f));
        Call("Launch");
        Call("Tick",4f);
        Call("Tick",10f);
        Call("Tick",2f);
        Assert.That(Stage(),Is.EqualTo("Holding"));
        Assert.That(Call("Manifest").ToString(),Does.Contain("Полевое оборудование × 1"));
        Call("Land");
        Call("Touchdown");
        Call("Depart");
        Assert.That(Stage(),Is.EqualTo("Unloading"));
        Call("Deposit",payload);
        Call("Deposit",payload);
        Assert.That(Value("Delivered"),Is.EqualTo(1));
        Call("Depart");
        Assert.That(Stage(),Is.EqualTo("Departure"));
        Call("Complete");
        Assert.That(Stage(),Is.EqualTo("Planning"));
    }
}
