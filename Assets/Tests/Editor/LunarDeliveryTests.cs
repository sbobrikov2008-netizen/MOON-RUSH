using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;

public sealed class LunarDeliveryTests
{
    [Test]
    public void ShuttleRejectsRoversAndOverweightSupplies()
    {
        const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
        var assembly=Assembly.Load("Assembly-CSharp");
        var type=assembly.GetType("LunarDelivery",true);
        var cargoType=type.GetNestedType("Cargo",BindingFlags.NonPublic);
        var mission=Activator.CreateInstance(type,true);
        type.GetField("Shuttle",fields).SetValue(mission,true);
        type.GetField("MassLimit",fields).SetValue(mission,40_000);
        var stock=(IList)type.GetField("Items",fields).GetValue(mission);
        var supply=AddCargo(21_000,1,false);
        var rover=AddCargo(950,-1,true);
        var adjust=type.GetMethod("Adjust",fields);

        Assert.That(adjust.Invoke(mission,new[]{rover,(object)1}),Is.False);
        Assert.That(adjust.Invoke(mission,new[]{supply,(object)1}),Is.True);
        Assert.That(adjust.Invoke(mission,new[]{supply,(object)1}),Is.False);
        Assert.That(type.GetProperty("VehicleName",fields).GetValue(mission),Is.EqualTo("Space Shuttle"));

        object AddCargo(int mass,int resource,bool robot)
        {
            var item=Activator.CreateInstance(cargoType,true);
            cargoType.GetField("Kilograms",fields).SetValue(item,mass);
            cargoType.GetField("Supply",fields).SetValue(item,resource);
            cargoType.GetField("Robot",fields).SetValue(item,robot);
            var category=type.GetNestedType("Category",BindingFlags.NonPublic);
            cargoType.GetField("Kind",fields).SetValue(item,Enum.Parse(category,"Supplies"));
            stock.Add(item);
            return item;
        }
    }

    [Test]
    public void TouchdownReleasesEarthPlanningWithoutLosingLandedBuildingStock()
    {
        const BindingFlags access=BindingFlags.Instance|BindingFlags.NonPublic;
        var game=Assembly.Load("Assembly-CSharp");
        var missionType=game.GetType("LunarDelivery",true);
        var earth=Activator.CreateInstance(missionType,true);
        var cargoType=missionType.GetNestedType("Cargo",BindingFlags.NonPublic);
        var cargo=Activator.CreateInstance(cargoType,true);
        var building=Enum.Parse(game.GetType("BuildingKind",true),"Habitat");
        cargoType.GetField("Name",access).SetValue(cargo,"Жилой комплекс");
        cargoType.GetField("Kilograms",access).SetValue(cargo,100);
        cargoType.GetField("Module",access).SetValue(cargo,building);
        var category=missionType.GetNestedType("Category",BindingFlags.NonPublic);
        cargoType.GetField("Kind",access).SetValue(cargo,Enum.Parse(category,"Modules"));
        ((IList)missionType.GetField("Items",access).GetValue(earth)).Add(cargo);
        object Call(object target,string name,params object[] args)=>missionType.GetMethod(name,access).Invoke(target,args);

        Assert.That(Call(earth,"Adjust",cargo,1),Is.True);
        Assert.That(Call(earth,"Begin"),Is.True);
        Call(earth,"Tick",missionType.GetProperty("LoadingTime",access).GetValue(earth));
        Call(earth,"Launch");
        Call(earth,"Tick",12f);
        Call(earth,"Tick",16f);
        Call(earth,"Tick",30f);
        Call(earth,"Land");
        Call(earth,"Touchdown");
        var landed=Call(earth,"DetachLandedMission");

        Assert.That(Call(earth,"Adjust",cargo,1),Is.True);
        Assert.That(Call(earth,"Begin"),Is.True);
        var box=Call(landed,"PackedCargo",0);
        Call(landed,"Deposit",box);
        Call(landed,"Deposit",box);
        Assert.That(Call(earth,"ModuleStock",building),Is.EqualTo(1));
        Assert.That(Call(earth,"UseModule",building),Is.True);
        Assert.That(Call(earth,"UseModule",building),Is.False);
        Call(earth,"ReturnModule",building,0f);
        Assert.That(Call(earth,"ModuleStock",building),Is.EqualTo(1));
    }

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
        Call("Tick",22f);
        Assert.That(Value("FuelFraction"),Is.EqualTo(.8f).Within(.01f));
        Call("Launch");
        Assert.That(Stage(),Is.EqualTo("Loading"));
        Call("Tick",duration-22f);
        Assert.That(Value("FuelFraction"),Is.EqualTo(1f));
        Call("Launch");
        Call("Tick",5.5f);
        Assert.That(Stage(),Is.EqualTo("Countdown"));
        Assert.That(Value("CountdownHeld"),Is.True);
        Assert.That(Value("Elapsed"),Is.EqualTo(4.9f).Within(.001f));
        Call("Tick",1.5f);
        Assert.That(Value("CountdownHeld"),Is.False);
        Call("Tick",5f);
        Assert.That(Stage(),Is.EqualTo("Launch"));
        Call("Tick",15f);
        Assert.That(Stage(),Is.EqualTo("Launch"));
        Call("Tick",.31f);
        Assert.That(Stage(),Is.EqualTo("Transit"));
        Call("Tick",2f);
        Assert.That(Stage(),Is.EqualTo("Holding"));
        Assert.That(Call("Manifest").ToString(),Does.Contain("Полевое оборудование × 1"));
        Call("Land");
        Call("Touchdown");
        Call("Depart");
        Assert.That(Stage(),Is.EqualTo("Unloading"));
        var box=Call("PackedCargo",0);
        Call("Deposit",box);
        Call("Deposit",box);
        Assert.That(Value("Delivered"),Is.EqualTo(1));
        Call("Depart");
        Assert.That(Stage(),Is.EqualTo("Departure"));
        Call("Complete");
        Assert.That(Stage(),Is.EqualTo("Planning"));
    }
    [Test]
    public void PassengerIdentitiesAreAssignedOncePerSeat()
    {
        const BindingFlags instance=BindingFlags.Instance|BindingFlags.NonPublic;
        var missionType=Assembly.Load("Assembly-CSharp").GetType("LunarDelivery",true);
        var payloadType=missionType.GetNestedType("Cargo",BindingFlags.NonPublic);
        var categories=missionType.GetNestedType("Category",BindingFlags.NonPublic);
        var mission=Activator.CreateInstance(missionType,true);
        var slot=Activator.CreateInstance(payloadType,true);
        payloadType.GetField("Name",instance).SetValue(slot,"Пилот");
        payloadType.GetField("Kilograms",instance).SetValue(slot,160);
        payloadType.GetField("Kind",instance).SetValue(slot,Enum.Parse(categories,"Crew"));
        ((IList)missionType.GetField("Items",instance).GetValue(mission)).Add(slot);
        var adjust=missionType.GetMethod("Adjust",instance);
        Assert.That(adjust.Invoke(mission,new object[]{slot,1}),Is.True);
        Assert.That(adjust.Invoke(mission,new object[]{slot,1}),Is.True);
        Assert.That(missionType.GetMethod("Begin",instance).Invoke(mission,null),Is.True);
        var manifest=(IList)missionType.GetField("CrewManifest",instance).GetValue(mission);
        Assert.That(manifest.Count,Is.EqualTo(2));
        var name=manifest[0].GetType().GetField("Name",instance);
        Assert.That(name.GetValue(manifest[0]),Is.Not.EqualTo(name.GetValue(manifest[1])));
        var first=manifest[0];
        missionType.GetMethod("Tick",instance).Invoke(mission,new object[]{1f});
        Assert.That(ReferenceEquals(manifest[0],first),Is.True);
    }

    [Test]
    public void GroupedSuppliesKeepTheirQuantityAndDuplicateModulesUnlockIndividually()
    {
        const BindingFlags instance=BindingFlags.Instance|BindingFlags.NonPublic;
        var assembly=Assembly.Load("Assembly-CSharp");
        var missionType=assembly.GetType("LunarDelivery",true);
        var itemType=missionType.GetNestedType("Cargo",BindingFlags.NonPublic);
        var categories=missionType.GetNestedType("Category",BindingFlags.NonPublic);
        var kind=Enum.Parse(assembly.GetType("BuildingKind",true),"Habitat");
        var mission=Activator.CreateInstance(missionType,true);
        var items=(IList)missionType.GetField("Items",instance).GetValue(mission);
        object Call(string name,params object[] args)=>missionType.GetMethod(name,instance).Invoke(mission,args);
        object Value(string name)=>missionType.GetProperty(name,instance).GetValue(mission);

        object Add(string name,string category,int quantity)
        {
            var item=Activator.CreateInstance(itemType,true);
            itemType.GetField("Name",instance).SetValue(item,name);
            itemType.GetField("Kilograms",instance).SetValue(item,100);
            itemType.GetField("Kind",instance).SetValue(item,Enum.Parse(categories,category));
            items.Add(item);
            for(int i=0;i<quantity;i++) Assert.That(Call("Adjust",item,1),Is.True);
            return item;
        }

        void AddResource(string name,int supply,int quantity,double net)
        {
            var item=Add(name,"Supplies",quantity);
            itemType.GetField("Supply",instance).SetValue(item,supply);
            itemType.GetField("ResourceQuantity",instance).SetValue(item,net);
        }

        void Arrive()
        {
            Assert.That(Call("Begin"),Is.True);
            Call("Tick",Value("LoadingTime"));
            Call("Launch");
            Call("Tick",12f);
            Call("Tick",16f);
            Call("Tick",30f);
            Assert.That(Value("State").ToString(),Is.EqualTo("Holding"));
        }

        var habitat=Add("Жилой комплекс","Modules",2);
        itemType.GetField("Module",instance).SetValue(habitat,kind);
        AddResource("Вода",1,6,80);
        AddResource("Продовольствие",0,6,30);
        AddResource("Кислород",2,6,20);
        Assert.That(Value("VisualContainers"),Is.EqualTo(3));
        Assert.That(Value("Containers"),Is.EqualTo(5));
        Assert.That(Value("SupplyContainers"),Is.EqualTo(3));
        Assert.That(Value("Mass"),Is.EqualTo(2000));
        Arrive();
        Assert.That(Value("VisualContainers"),Is.EqualTo(3));
        Assert.That(Value("VisualSupplyContainers"),Is.EqualTo(1));
        Assert.That(Call("VisualPackedCargo",2),Is.SameAs(Call("PackedCargo",2)));
        Assert.That(Call("VisualPackedCargo",3),Is.Null);
        Assert.That(Value("Containers"),Is.EqualTo(5));
        Assert.That(Value("SupplyContainers"),Is.EqualTo(3));
        Assert.That(Call("ModuleStock",kind),Is.EqualTo(0));
        var first=Call("PackedCargo",0);
        var second=Call("PackedCargo",1);
        Assert.That(first,Is.Not.SameAs(second));
        Call("Land");
        Call("Touchdown");
        Call("Deposit",first);
        Call("Deposit",first);
        Assert.That(Call("ModuleStock",kind),Is.EqualTo(1));
        Assert.That(Call("UseModule",kind),Is.True);
        Assert.That(Call("UseModule",kind),Is.False);
        Call("Deposit",second);
        Assert.That(Call("ModuleStock",kind),Is.EqualTo(1));
        var water=Call("PackedCargo",2);
        Assert.That(water.GetType().GetField("Quantity",instance).GetValue(water),Is.EqualTo(6));
        Assert.That(water.GetType().GetProperty("ResourceQuantity",instance).GetValue(water),Is.EqualTo(480d));
        Assert.That(water.GetType().GetProperty("Mass",instance).GetValue(water),Is.EqualTo(600));
        Call("Deposit",water);
        Call("Deposit",water);
        Assert.That(Value("Delivered"),Is.EqualTo(3));
        Call("Deposit",Call("PackedCargo",3));
        Call("Deposit",Call("PackedCargo",4));
        Call("Depart");
        Call("Complete");

        Call("Adjust",habitat,1);
        Call("Adjust",habitat,1);
        var waterItem=items[1];
        for(int i=0;i<6;i++) Assert.That(Call("Adjust",waterItem,1),Is.True);
        Add("Учёный","Crew",1);
        var rover=Add("Луноход","Supplies",1);
        itemType.GetField("Robot",instance).SetValue(rover,true);
        Arrive();
        string name=Call("Manifest").ToString().Split('\n')[^1].Split('—')[0].Trim();
        Call("BeginCrash");
        var report=Call("RecordCrash");
        string losses=(string)report.GetType().GetField("Losses",instance).GetValue(report);
        Assert.That(losses,Does.Contain("Жилой комплекс × 2").And.Contain("Вода × 6 (480 л)").And.Contain("Уничтожено контейнеров: 4"));
        Assert.That(losses,Does.Contain("Потерянные луноходы: 1").And.Not.Contain("Луноход ×"));
        Assert.That(losses,Does.Contain("Погибших членов экипажа: 1").And.Contain(name));
        Assert.That(((IList)missionType.GetField("CrewManifest",instance).GetValue(mission)).Count,Is.Zero);
        Assert.That(Call("ModuleStock",kind),Is.EqualTo(1));
        Assert.That(Call("RecordCrash"),Is.Null);
    }
}
