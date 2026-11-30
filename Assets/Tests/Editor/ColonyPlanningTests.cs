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
    public void RosterHasTwentyUniquePeopleInTheThreeRequiredProfessions()
    {
        Type roster=Game.GetType("ColonyPersonnel",true);
        var instance=Activator.CreateInstance(roster,true);
        var members=(IEnumerable)roster.GetField("Members",Instance).GetValue(instance);
        var names=new HashSet<string>();
        var counts=new int[3];
        foreach(var member in members)
        {
            Type type=member.GetType();
            Assert.That(names.Add((string)type.GetField("Name",Instance).GetValue(member)),Is.True);
            counts[Convert.ToInt32(type.GetField("Profession",Instance).GetValue(member))]++;
        }
        Assert.That(counts,Is.EqualTo(new[]{6,8,6}));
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
