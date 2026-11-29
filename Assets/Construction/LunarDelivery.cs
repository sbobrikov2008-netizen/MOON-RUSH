using System;
using System.Collections.Generic;
using System.Text;

internal sealed class LunarDelivery
{
    internal const float LaunchDuration=10f;
    internal enum Stage { Planning, Loading, Ready, Countdown, Launch, Transit, Holding, Landing, Unloading, Departure }
    internal const float CargoCycleSeconds=10f;
    internal enum GroundPhase { Cargo, Boarding, Connect, Fuel, Checks, Evacuate, Complete }
    const float ConnectSeconds=2f, FuelSeconds=5f, CheckSeconds=2.5f;
    internal const float EvacuateSeconds=4f;
    internal enum Category { Crew, Modules, Supplies }
    internal sealed class Cargo
    {
        internal string Name, Description;
        internal Category Kind;
        internal int Kilograms, Count;
        internal UnityEngine.Texture Image;
    }

    internal readonly List<Cargo> Items=new List<Cargo>();
    internal Stage State { get; private set; }
    internal float Elapsed { get; private set; }
    internal int Number { get; private set; }
    readonly HashSet<Cargo> delivered=new HashSet<Cargo>();
    internal int Delivered => delivered.Count;
    internal int MassLimit=48000, SeatLimit=8;
    internal float Journey=26f;
    internal int Mass { get { int sum=0; foreach(var item in Items) sum+=item.Count*item.Kilograms; return sum; } }
    internal int Passengers { get { int sum=0; foreach(var item in Items) if(item.Kind==Category.Crew) sum+=item.Count; return sum; } }
    internal int Freight { get { int sum=0; foreach(var item in Items) if(item.Kind!=Category.Crew) sum+=item.Count; return sum; } }
    internal int Containers
    {
        get { int sum=0; foreach(var item in Items) if(item.Kind!=Category.Crew && item.Count>0) sum++; return sum; }
    }
    internal const float CrewBusDrive=5f, CrewLiftTrip=6f, CrewDoorPause=.55f;
    float BoardingTime => Passengers==0?0f:2f*(CrewBusDrive+CrewDoorPause)+Passengers*CrewLiftTrip;
    float FuelStarts => Containers*CargoCycleSeconds+BoardingTime+ConnectSeconds;
    internal float FuelFraction => State==Stage.Planning?0f:
        State==Stage.Loading?Math.Max(0f,Math.Min(1f,(Elapsed-FuelStarts)/FuelSeconds)):1f;
    internal float LoadingTime => Containers*CargoCycleSeconds+BoardingTime+
        ConnectSeconds+FuelSeconds+CheckSeconds+EvacuateSeconds;

    internal GroundPhase GroundOperation(out float progress,out int container)
    {
        progress=0f;
        container=-1;
        if(State!=Stage.Loading) return GroundPhase.Complete;
        float clock=Elapsed;
        float cargoTime=Containers*CargoCycleSeconds;
        if(clock<cargoTime)
        {
            container=(int)(clock/CargoCycleSeconds);
            progress=clock/CargoCycleSeconds-container;
            return GroundPhase.Cargo;
        }
        clock-=cargoTime;
        if(clock<BoardingTime) { progress=clock/BoardingTime; return GroundPhase.Boarding; }
        clock-=BoardingTime;
        if(clock<ConnectSeconds) { progress=clock/ConnectSeconds; return GroundPhase.Connect; }
        clock-=ConnectSeconds;
        if(clock<FuelSeconds) { progress=clock/FuelSeconds; return GroundPhase.Fuel; }
        clock-=FuelSeconds;
        if(clock<CheckSeconds) { progress=clock/CheckSeconds; return GroundPhase.Checks; }
        clock-=CheckSeconds;
        progress=Math.Min(1f,clock/EvacuateSeconds);
        return GroundPhase.Evacuate;
    }

    internal Cargo PackedCargo(int index)
    {
        foreach(var item in Items)
            if(item.Kind!=Category.Crew && item.Count>0 && index--==0) return item;
        return null;
    }
    internal float Progress => State==Stage.Transit?Math.Min(1f,Elapsed/Journey):State>=Stage.Holding?1f:0f;
    internal string Flight => $"ЗЛ-{Math.Max(1,Number+(State==Stage.Planning?1:0)):000}";

    internal bool Adjust(Cargo item,int delta)
    {
        if(State!=Stage.Planning || !Items.Contains(item) || (delta!=1 && delta!=-1) || item.Count+delta<0)
            return false;
        if(delta==1 && (item.Kilograms>MassLimit-Mass || (item.Kind==Category.Crew && Passengers>=SeatLimit))) return false;
        item.Count+=delta;
        return true;
    }

    internal bool Begin()
    {
        if(State!=Stage.Planning || Mass==0) return false;
        Number++;
        delivered.Clear();
        Enter(Stage.Loading);
        return true;
    }
    internal void Launch() { if(State==Stage.Ready && FuelFraction>=1f) Enter(Stage.Countdown); }

    internal void Tick(float dt)
    {
        Elapsed+=dt;
        switch(State)
        {
            case Stage.Loading: if(Elapsed>=LoadingTime && FuelFraction>=1f) Enter(Stage.Ready); break;
            case Stage.Countdown: if(Elapsed>=4f) Enter(Stage.Launch); break;
            case Stage.Launch: if(Elapsed>=LaunchDuration) Enter(Stage.Transit); break;
            case Stage.Transit: if(Elapsed>=Journey) Enter(Stage.Holding); break;
        }
    }

    internal void Land() { if(State==Stage.Holding) Enter(Stage.Landing); }
    internal void Touchdown() { if(State==Stage.Landing) Enter(Stage.Unloading); }
    internal void LosePad()
    {
        if(State==Stage.Landing || State==Stage.Unloading) Enter(Stage.Holding);
        else if(State==Stage.Departure) Complete();
    }

    internal Cargo NextCargo(Cargo reservedA=null,Cargo reservedB=null)
    {
        foreach(var item in Items)
            if(item.Kind!=Category.Crew && item.Count>0 && !delivered.Contains(item) &&
                item!=reservedA && item!=reservedB) return item;
        return null;
    }

    internal void Deposit(Cargo item)
    {
        if(State==Stage.Unloading && item!=null && item.Kind!=Category.Crew && item.Count>0)
            delivered.Add(item);
    }
    internal void Depart() { if(State==Stage.Unloading && Delivered>=Containers) Enter(Stage.Departure); }
    internal void Complete()
    {
        foreach(var item in Items) item.Count=0;
        Enter(Stage.Planning);
    }

    void Enter(Stage state) { State=state; Elapsed=0f; }

    internal string Manifest()
    {
        var text=new StringBuilder($"Селена · транспортный аппарат\nРейс: {Flight}\nОтправление: Земля\nНазначение: Луна\nПассажиры: {Passengers}\nМасса: {Mass:N0} кг\n\nГруз");
        foreach(var item in Items)
            if(item.Count>0) text.Append($"\n{item.Name} × {item.Count}");
        return text.ToString();
    }
}
