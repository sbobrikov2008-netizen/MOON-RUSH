using System;
using System.Collections.Generic;
using System.Text;

internal sealed class LunarDelivery
{
    internal const float CountdownDuration=8f, LaunchDuration=15.3f;
    internal const float BoostersRelease=11.7f, HoldDownRelease=1.15f;
    internal const float EvacuationHold=4.9f, GroundShelterTime=6.45f;
    internal float GroundClock { get; private set; }
    internal float GroundRecoveryClock { get; private set; }
    internal bool CountdownHeld => State==Stage.Countdown && Elapsed>=EvacuationHold &&
        GroundClock<GroundShelterTime;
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

    internal sealed class Passenger
    {
        internal readonly string Name, Role, Flight;
        internal readonly int Seat;
        internal Passenger(string name,string role,string flight,int seat)
        {
            Name=name; Role=role; Flight=flight; Seat=seat;
        }
    }

    internal readonly List<Passenger> CrewManifest=new List<Passenger>();
    static readonly string[] GivenNames={"Ирина","Арман","Лина","София","Даниэль","Эми","Виктор","Мари","Надир","Алекс"};
    static readonly string[] FamilyNames={"Коваль","Чен","Рейес","Патель","Морган","Браун","Танака","Диас","Исаев","Халиль"};

    void AssignCrew()
    {
        CrewManifest.Clear();
        foreach(var item in Items)
        {
            if(item.Kind!=Category.Crew) continue;
            for(int i=0;i<item.Count;i++)
            {
                int seat=CrewManifest.Count;
                string name=GivenNames[(Number*3+seat)%GivenNames.Length]+" "+
                    FamilyNames[(Number+seat*3)%FamilyNames.Length];
                CrewManifest.Add(new Passenger(name,item.Name,Flight,seat+1));
            }
        }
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
        AssignCrew();
        return true;
    }
    internal void Launch() { if(State==Stage.Ready && FuelFraction>=1f) Enter(Stage.Countdown); }

    internal void Tick(float dt)
    {
        if(State==Stage.Countdown)
        {
            // The evacuation clock keeps running while the launch clock is stopped.
            float clearTime=Math.Max(0f,GroundShelterTime-GroundClock);
            float beforeClear=Math.Min(dt,clearTime);
            GroundClock+=dt;
            Elapsed=(beforeClear>0f?Math.Min(EvacuationHold,Elapsed+beforeClear):Elapsed)+(dt-beforeClear);
            if(Elapsed>=CountdownDuration) Enter(Stage.Launch);
            return;
        }
        if(State>=Stage.Transit)
            GroundRecoveryClock=Math.Min(20f,GroundRecoveryClock+dt);
        Elapsed+=dt;
        switch(State)
        {
            case Stage.Loading: if(Elapsed>=LoadingTime && FuelFraction>=1f) Enter(Stage.Ready); break;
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
        CrewManifest.Clear();
        Enter(Stage.Planning);
    }

    void Enter(Stage state)
    {
        State=state;
        Elapsed=0f;
        if(state==Stage.Countdown) GroundClock=GroundRecoveryClock=0f;
        if(state==Stage.Transit) GroundRecoveryClock=0f;
    }

    internal string Manifest()
    {
        var text=new StringBuilder($"Селена · транспортный аппарат\nРейс: {Flight}\nОтправление: Земля\nНазначение: Луна\nПассажиры: {Passengers}\nМасса: {Mass:N0} кг\n\nГруз");
        foreach(var item in Items)
            if(item.Count>0) text.Append($"\n{item.Name} × {item.Count}");
        if(CrewManifest.Count>0)
        {
            text.Append("\n\nЭкипаж");
            foreach(var passenger in CrewManifest) text.Append($"\n{passenger.Name} — {passenger.Role}");
        }
        return text.ToString();
    }
}
