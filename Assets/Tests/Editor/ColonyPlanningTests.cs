using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

public sealed class ColonyPlanningTests
{
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
    static Assembly Game=>Assembly.Load("Assembly-CSharp");

    [Test]
    public void RosterHasEnoughUniquePeopleForTheFullIndustrialExpedition()
    {
        Type roster=Game.GetType("ColonyPersonnel",true);
        var instance=Activator.CreateInstance(roster,true);
        var members=(IEnumerable)roster.GetField("Members",Instance).GetValue(instance);
        var names=new HashSet<string>();

        foreach(var member in members)
        {
            Type type=member.GetType();
            Assert.That(names.Add((string)type.GetField("Name",Instance).GetValue(member)),Is.True);
            Assert.That(type.GetProperty("Role",Instance).GetValue(member),Is.EqualTo("Работник станции"));
            Assert.That(type.GetProperty("Available",Instance).GetValue(member),Is.True);
            Assert.That(type.GetField("Home",Instance).GetValue(member),Is.Not.Empty);
            Assert.That(type.GetField("University",Instance).GetValue(member),Is.Not.Empty);
        }
        Assert.That(names.Count,Is.EqualTo(61));
        for(int i=0;i<names.Count;i++)
            Assert.That(UnityEngine.Resources.Load<UnityEngine.Texture2D>("Flight/Portrait"+i),Is.Not.Null);
    }

    [TestCase(2,1)]
    [TestCase(4,2)]
    [TestCase(6,3)]
    [TestCase(10,5)]
    [TestCase(20,10)]
    public void RestLimitAndCommandCoverage(int workers,int restLimit)
    {
        const BindingFlags policy=BindingFlags.Static|BindingFlags.NonPublic;
        var operations=Game.GetType("LunarColonyOperations",true);
        Assert.That(operations.GetMethod("RestLimit",policy).Invoke(null,new object[]{workers}),Is.EqualTo(restLimit));
        Assert.That(operations.GetMethod("CommandCoverage",policy).Invoke(null,new object[]{workers}),Is.EqualTo(2));
    }

    [TestCase("CommandPost",1)]
    [TestCase("Greenhouse",1)]
    [TestCase("WaterStation",1)]
    [TestCase("OxygenStation",1)]
    [TestCase("MaterialsStation",4)]
    [TestCase("Refinery",4)]
    [TestCase("FuelWorks",4)]
    [TestCase("ScienceLab",6)]
    [TestCase("Habitat",0)]
    [TestCase("SolarStation",0)]
    [TestCase("LandingPad",0)]
    public void StaffRequirementUsesTheOriginalTotal(string name,int workers)
    {
        var kind=Enum.Parse(Game.GetType("BuildingKind",true),name);
        var method=Game.GetType("MoonRushConstruction",true).GetMethod("CrewRequirement",BindingFlags.Static|BindingFlags.NonPublic);
        Assert.That(method.Invoke(null,new[]{kind}),Is.EqualTo(workers));
    }

    [Test]
    public void StartingShipHasTwoModulesAndAChoiceOfRobotOrTwoPeople()
    {
        Type mission=Game.GetType("LunarDelivery",true);
        var flight=Activator.CreateInstance(mission,true);
        mission.GetField("SeatLimit",Instance).SetValue(flight,2);
        mission.GetField("ModuleLimit",Instance).SetValue(flight,2);
        var cargo=mission.GetNestedType("Cargo",BindingFlags.NonPublic);
        var category=mission.GetNestedType("Category",BindingFlags.NonPublic);
        var items=(IList)mission.GetField("Items",Instance).GetValue(flight);
        object Add(string kind,bool robot=false)
        {
            var item=Activator.CreateInstance(cargo,true);
            cargo.GetField("Kind",Instance).SetValue(item,Enum.Parse(category,kind));
            cargo.GetField("Kilograms",Instance).SetValue(item,100);
            cargo.GetField("Robot",Instance).SetValue(item,robot);
            items.Add(item);
            return item;
        }
        var adjust=mission.GetMethod("Adjust",Instance);
        bool Change(object item,int delta)=>(bool)adjust.Invoke(flight,new[]{item,(object)delta});
        var robot=Add("Supplies",true);
        var person=Add("Crew");
        var module=Add("Modules");
        Assert.That(Change(robot,1),Is.True);
        Assert.That(Change(person,1),Is.False);
        Assert.That(Change(module,1),Is.True);
        Assert.That(Change(module,1),Is.True);
        Assert.That(Change(module,1),Is.False);
        Assert.That(Change(robot,-1),Is.True);
        Assert.That(Change(person,1),Is.True);
        Assert.That(Change(person,1),Is.True);
        Assert.That(Change(robot,1),Is.False);
    }

    [Test]
    public void ResourceReservesFollowNetDailyProductionAndNeverBecomeNegative()
    {
        var forecast=Game.GetType("MoonRushConstruction",true).GetMethod("ForecastReserve",
            BindingFlags.Static|BindingFlags.NonPublic);
        double At(double stock,double net,double days)=>(double)forecast.Invoke(null,new object[]{stock,net,days});
        Assert.That(At(60,-2,10),Is.EqualTo(40));
        Assert.That(At(60,-2,40),Is.Zero);
        Assert.That(At(60,6,2),Is.EqualTo(72));
    }

    [TestCase(.8,4,16)]
    [TestCase(2,4,32)]
    [TestCase(.85,20,32)]
    public void SupplyMassIncludesPackagingAndPreservesFourteenPersonDays(double dailyRate,int tare,int expected)
    {
        var game=Game.GetType("MoonRushConstruction",true);
        var mass=game.GetMethod("SupplyPackageMass",BindingFlags.Static|BindingFlags.NonPublic);
        var duration=game.GetMethod("ResourceDays",BindingFlags.Static|BindingFlags.NonPublic);
        double stock=dailyRate*14;
        Assert.That(mass.Invoke(null,new object[]{stock,tare}),Is.EqualTo(expected));
        Assert.That(duration.Invoke(null,new object[]{stock*4,dailyRate,2}),Is.EqualTo(28d).Within(.001d));
    }

    [Test]
    public void PayloadDurationUsesSelectedContainersAndCrewSize()
    {
        var method=Game.GetType("MoonRushConstruction",true).GetMethod("ResourceDays",BindingFlags.Static|BindingFlags.NonPublic);
        double Days(double stock,double rate,int crew)=>(double)method.Invoke(null,new object[]{stock,rate,crew});
        Assert.That(Days(24,.8,1),Is.EqualTo(30).Within(.001));
        Assert.That(Days(24,.8,2),Is.EqualTo(15).Within(.001));
        Assert.That(Days(48,.8,6),Is.EqualTo(10).Within(.001));
        Assert.That(Days(24,.8,0),Is.Zero);
    }
}
