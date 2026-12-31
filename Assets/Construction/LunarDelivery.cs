using System;
using System.Collections.Generic;
using System.Text;

internal sealed class LunarDelivery
{
    internal const float CountdownDuration=10f, LaunchDuration=15.3f;
    internal const float BoostersRelease=11.7f, HoldDownRelease=1.15f;
    internal const float EvacuationHold=4.9f, GroundShelterTime=6.45f;
    internal bool HasTouchedDown { get; private set; }
    internal float GroundClock { get; private set; }
    internal float GroundRecoveryClock { get; private set; }
    internal bool CountdownHeld => State==Stage.Countdown && Elapsed>=EvacuationHold &&
        GroundClock<GroundShelterTime;
    internal enum Stage { Planning, Loading, Ready, Countdown, Launch, Transit, Holding, Landing, Unloading, Departure, Crashing }
    internal const float CargoCycleSeconds=16f;
    internal const int GroundTruckBatchSize=3;
    internal float CargoLoadingTime=>VisualContainers*CargoCycleSeconds;
    internal enum GroundPhase { Cargo, Boarding, Connect, Fuel, Checks, Evacuate, Complete }
    const float ConnectSeconds=2f, FuelSeconds=5f, CheckSeconds=2.5f;
    internal const float EvacuateSeconds=4f;
    internal enum Category { Crew, Modules, Supplies }
    internal sealed class Cargo
    {
        internal string Name, Description;
        internal Category Kind;
        internal int Kilograms, Count;
        internal double ResourceQuantity;
        internal UnityEngine.Texture Image;
        internal BuildingKind? Module;
        internal ColonyPersonnel.Member Person;
        internal bool Robot;
        internal int Supply=-1;
    }

    internal static string SupplyArtwork(int supply) => supply switch
    {
        0=>"FreightFood", 1=>"FreightWater", 2=>"FreightOxygen", _=>null
    };

    internal static UnityEngine.Color ContainerTint(Cargo cargo) => (cargo?.Supply ?? -1) switch
    {
        0 => new UnityEngine.Color(.97f,.68f,.30f),
        1 => new UnityEngine.Color(.39f,.75f,1f),
        2 => new UnityEngine.Color(.72f,.91f,.49f),
        _ => UnityEngine.Color.white
    };

    internal sealed class Container
    {
        internal readonly Cargo Contents;
        internal readonly int Number;
        internal readonly int Quantity;
        internal int Mass => Contents.Kilograms*Quantity;
        internal double ResourceQuantity { get; set; }
        internal double LandedDrawn;

        internal Container(Cargo contents,int number,int quantity=1)
        { Contents=contents; Number=number; Quantity=quantity; ResourceQuantity=contents.ResourceQuantity*quantity; }
    }

    internal sealed class CrashReport
    {
        internal readonly string Flight, Losses;
        internal CrashReport(string flight,string losses) { Flight=flight; Losses=losses; }
    }

    internal sealed class Passenger
    {
        internal readonly string Name, Role, Flight;
        internal readonly int Seat;
        internal ColonyPersonnel.Member Person;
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
                if(item.Person!=null && !item.Person.Lost) item.Person.InFlight=true;
                CrewManifest.Add(new Passenger(item.Person?.Name??name,item.Person?.Role??"Работник станции",Flight,seat+1){Person=item.Person});
            }
        }
    }

    internal readonly List<Cargo> Items=new List<Cargo>();
    internal Stage State { get; private set; }
    internal float Elapsed { get; private set; }
    internal int Number { get; private set; }
    readonly List<Container> manifest=new List<Container>();
    readonly HashSet<Container> delivered=new HashSet<Container>();
    sealed class ColonyStock
    {
        internal readonly Dictionary<BuildingKind,int> Modules=new Dictionary<BuildingKind,int>();
        internal int ConstructionRobots;
        internal float Battery;
    }

    ColonyStock stock=new ColonyStock();
    Dictionary<BuildingKind,int> unloadedModules=>stock.Modules;
    internal event Action StockChanged;
    internal event Action<LunarDelivery> CargoDelivered, SuppliesLanded;
    internal long ArrivalUtcTicks { get; private set; }
    internal event Action<BuildingKind> ModuleUsed;
    internal int Delivered => delivered.Count;
    internal int MassLimit=48000, SeatLimit=8, ModuleLimit=int.MaxValue;
    internal bool Small, Shuttle;
    internal string ShuttleId;
    internal LunarEconomy.Vehicle Vehicle=>Shuttle?LunarEconomy.Vehicle.Shuttle:Small?LunarEconomy.Vehicle.Falcon9:LunarEconomy.Vehicle.Starship;
    internal string VehicleName=>LunarEconomy.Vehicles[(int)Vehicle].label;
    internal bool CanBegin=>Mass>0;
    internal int ConstructionRobots=>stock.ConstructionRobots;
    internal float RoverBatteryKwh=12;
    internal float BootstrapBattery=>stock.Battery;
    internal void UseAssemblyEnergy(float amount)=>stock.Battery=Math.Max(0f,stock.Battery-amount);
    internal void ReturnModule(BuildingKind kind,float assemblyEnergy)
    {
        unloadedModules[kind]=ModuleStock(kind)+1;
        stock.Battery+=assemblyEnergy;
        StockChanged?.Invoke();
    }
    internal double ColonyDay;
    internal event Action<Container> CargoUnloaded;
    internal int ModuleCount { get { int n=0; foreach(var item in Items) if(item.Kind==Category.Modules) n+=item.Count; return n; } }
    internal int Robots
    {
        get { int count=0; foreach(var item in Items) if(item.Robot) count+=item.Count; return count; }
    }
    internal bool CanAdd(Cargo item)
    {
        if(Shuttle && (item.Robot || item.Supply<0)) return false;
        if(State!=Stage.Planning || item.Kilograms>MassLimit-Mass) return false;
        if(item.Person!=null && (!item.Person.Available || item.Count>0)) return false;
        if((item.Robot || item.Kind==Category.Crew) && Passengers+Robots*2+(item.Robot?2:1)>SeatLimit) return false;
        if(item.Kind==Category.Modules)
        {
            int count=0;
            foreach(var entry in Items) if(entry.Kind==Category.Modules) count+=entry.Count;
            if(count>=ModuleLimit) return false;
        }
        return true;
    }
    internal float Journey=26f;
    internal int Mass { get { int sum=0; foreach(var item in Items) sum+=item.Count*item.Kilograms; return sum; } }
    internal int Passengers { get { int sum=0; foreach(var item in Items) if(item.Kind==Category.Crew) sum+=item.Count; return sum; } }
    internal int Freight { get { int sum=0; foreach(var item in Items) if(item.Kind!=Category.Crew) sum+=item.Count; return sum; } }
    internal int Containers => State==Stage.Planning?CountContainers():manifest.Count;
    internal int SupplyContainers
    {
        get
        {
            int count=0;
            foreach(var cargo in Items) if(cargo.Supply>=0 && cargo.Count>0) count++;
            return count;
        }
    }

    int CountContainers()
    {
        int count=0;
        foreach(var item in Items)
            if(item.Kind!=Category.Crew && item.Count>0)
                count+=item.Supply>=0?1:item.Count;
        return count;
    }

    internal int ModuleStock(BuildingKind kind) => unloadedModules.TryGetValue(kind,out int count)?count:0;

    internal bool UseModule(BuildingKind kind)
    {
        int quantity=ModuleStock(kind);
        if(quantity==0) return false;
        unloadedModules[kind]=quantity-1;
        ModuleUsed?.Invoke(kind);
        StockChanged?.Invoke();
        return true;
    }

    internal const float CrewBusDrive=8f, CrewLiftTrip=6f, CrewDoorPause=.55f;
    float BoardingTime => Passengers==0?0f:2f*(CrewBusDrive+CrewDoorPause)+Passengers*CrewLiftTrip;
    float FuelStarts => CargoLoadingTime+BoardingTime+ConnectSeconds;
    internal float FuelFraction => State==Stage.Planning?0f:
        State==Stage.Loading?Math.Max(0f,Math.Min(1f,(Elapsed-FuelStarts)/FuelSeconds)):1f;
    internal float LoadingTime => CargoLoadingTime+BoardingTime+
        ConnectSeconds+FuelSeconds+CheckSeconds+EvacuateSeconds;

    internal GroundPhase GroundOperation(out float progress,out int container)
    {
        progress=0f;
        container=-1;
        if(State!=Stage.Loading) return GroundPhase.Complete;
        float clock=Elapsed;
        float cargoTime=CargoLoadingTime;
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

    internal int VisualContainers
    {
        get
        {
            if(State!=Stage.Planning)
            {
                int count=0, seen=0;
                foreach(var box in manifest)
                    if(IncludeVisualCargo(box.Contents,ref seen)) count++;
                return count;
            }
            int planned=0, groups=0;
            foreach(var cargo in Items)
                if(cargo.Kind!=Category.Crew && cargo.Count>0 && IncludeVisualCargo(cargo,ref groups))
                    planned+=cargo.Robot || cargo.Supply>=0?1:cargo.Count;
            return planned;
        }
    }

    static bool IncludeVisualCargo(Cargo cargo,ref int seen)
    {
        int group=cargo.Robot?2:cargo.Supply is >=0 and <3?1:0;
        if(group==0) return true;
        if((seen&group)!=0) return false;
        seen|=group;
        return true;
    }

    internal int VisualSupplyContainers =>
        Items.Exists(cargo=>cargo.Supply is >=0 and <3 && cargo.Count>0)?1:0;

    internal Container VisualPackedCargo(int index)
    {
        if(index<0) return null;
        int seen=0;
        foreach(var box in manifest)
            if(IncludeVisualCargo(box.Contents,ref seen) && index--==0) return box;
        return null;
    }

    internal Container PackedCargo(int index) => index>=0 && index<manifest.Count?manifest[index]:null;
    internal float Progress => State==Stage.Transit?Math.Min(1f,Elapsed/Journey):State>=Stage.Holding?1f:0f;
    internal string Flight => $"ЗЛ-{Math.Max(1,Number+(State==Stage.Planning?1:0)):000}";

    internal bool Adjust(Cargo item,int delta)
    {
        if(State!=Stage.Planning || !Items.Contains(item) || (delta!=1 && delta!=-1) || item.Count+delta<0)
            return false;
        if(delta==1 && !CanAdd(item)) return false;
        item.Count+=delta;
        return true;
    }

    internal bool Begin()
    {
        if(State!=Stage.Planning || !CanBegin) return false;
        Number++;
        HasTouchedDown=false;
        delivered.Clear();
        manifest.Clear();
        foreach(var item in Items)
        {
            if(item.Kind==Category.Crew || item.Count==0) continue;
            if(item.Supply>=0)
                manifest.Add(new Container(item,manifest.Count+1,item.Count));
            else
                for(int unit=0;unit<item.Count;unit++)
                    manifest.Add(new Container(item,manifest.Count+1));
        }
        Enter(Stage.Loading);
        AssignCrew();
        return true;
    }
    internal void Launch() { if(State==Stage.Ready && FuelFraction>=1f) Enter(Stage.Countdown); }

    internal double SupplySecondsPerDay;
    internal Func<int,double> Ration;
    internal Action<ColonyPersonnel.Member,string,int> FlightCasualty;

    internal double DrawUndeliveredSupply(int resource,double requested)
    {
        double remaining=requested, total=0d;
        foreach(var box in manifest)
        {
            if(box.Contents.Supply!=resource || delivered.Contains(box)) continue;
            double drawn=Math.Min(remaining,box.ResourceQuantity);
            box.ResourceQuantity-=drawn;
            if(HasTouchedDown) box.LandedDrawn+=drawn;
            remaining-=drawn;
            total+=drawn;
            if(remaining<=0d) break;
        }
        return total;
    }

    void ConsumeFlightSupplies(float dt)
    {
        if(Ration==null || SupplySecondsPerDay<=0 || HasTouchedDown || CrewManifest.Count==0) return;
        int alive=LivingPassengers();
        if(alive==0) return;
        double days=dt/SupplySecondsPerDay;
        for(int resource=1;resource>=0;resource--)
        {
            double rate=Ration(resource);
            if(rate<=0d) continue;
            double amount=DrawUndeliveredSupply(resource,days*rate*alive);
            double covered=amount/(rate*alive);
            foreach(var passenger in CrewManifest)
            {
                var member=passenger.Person;
                if(member==null || member.Lost) continue;
                if(covered>0d) member.DaysWithoutSupply[resource]=0d;
                if(covered>=days-1e-8) continue;
                member.DaysWithoutSupply[resource]+=days-covered;
                if(member.DaysWithoutSupply[resource]+1e-8>=(resource==2?0:resource==1?2:6))
                    FlightCasualty?.Invoke(member,Flight,resource);
            }
            alive=LivingPassengers();
            if(alive==0) break;
        }
    }

    internal int LivingPassengers()
    {
        int count=0;
        foreach(var passenger in CrewManifest)
            if(passenger.Person!=null && !passenger.Person.Lost) count++;
        return count;
    }

    internal void Tick(float dt)
    {
        if(dt>0f && State is Stage.Transit or Stage.Holding or Stage.Landing) ConsumeFlightSupplies(dt);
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
    internal void Touchdown()
    {
        if(State!=Stage.Landing) return;
        HasTouchedDown=true;
        ArrivalUtcTicks=DateTime.UtcNow.Ticks;
        foreach(var passenger in CrewManifest)
            if(passenger.Person!=null && !passenger.Person.Lost)
            {
                if(passenger.Person.Arrival<0 && Ration!=null)
                    for(int resource=0;resource<3;resource++)
                    {
                        if(resource==2) passenger.Person.Supplies[resource]+=Ration(resource)*.5d;
                        passenger.Person.DaysWithoutSupply[resource]=0d;
                    }
                passenger.Person.Arrival=ColonyDay;
                passenger.Person.ArrivalFlight=Flight;
                passenger.Person.InFlight=false;
            }
        Enter(Stage.Unloading);
        SuppliesLanded?.Invoke(this);
    }
    // Earth keeps the roster objects bound to its UI. The landed flight owns its frozen manifest.
    internal LunarDelivery DetachTransitMission()
    {
        if(State!=Stage.Transit) return null;
        return DetachLandedMission();
    }

    internal LunarDelivery DetachLandedMission()
    {
        if(State is not (Stage.Unloading or Stage.Transit)) return null;
        var landed=new LunarDelivery
        {
            State=State, Number=Number, Small=Small, Shuttle=Shuttle, ShuttleId=ShuttleId, Elapsed=Elapsed, HasTouchedDown=HasTouchedDown, Journey=Journey,
            stock=stock, RoverBatteryKwh=RoverBatteryKwh, ColonyDay=ColonyDay,
            SupplySecondsPerDay=SupplySecondsPerDay,Ration=Ration,FlightCasualty=FlightCasualty,
            CargoUnloaded=CargoUnloaded, CargoDelivered=CargoDelivered, SuppliesLanded=SuppliesLanded,
            ArrivalUtcTicks=ArrivalUtcTicks, StockChanged=StockChanged
        };
        foreach(var item in Items)
            if(item.Count>0) landed.Items.Add(new Cargo
            {
                Name=item.Name, Kilograms=item.Kilograms, Kind=item.Kind, Count=item.Count,
                Person=item.Person, Robot=item.Robot, Module=item.Module, Supply=item.Supply, ResourceQuantity=item.ResourceQuantity, Image=item.Image
            });
        landed.manifest.AddRange(manifest);
        landed.CrewManifest.AddRange(CrewManifest);
        Complete();
        return landed;
    }

    internal void LosePad()
    {
        if(State==Stage.Landing || State==Stage.Unloading) Enter(Stage.Holding);
        else if(State==Stage.Departure) Complete();
    }

    internal Container NextCargo(Container reservedA=null,Container reservedB=null)
    {
        foreach(var box in manifest)
            if(!delivered.Contains(box) && box!=reservedA && box!=reservedB) return box;
        return null;
    }

    internal void Deposit(Container box)
    {
        if(State!=Stage.Unloading || box==null || !manifest.Contains(box) || !delivered.Add(box)) return;
        if(box.Contents.Robot)
        {
            stock.ConstructionRobots++;
            stock.Battery+=RoverBatteryKwh;
        }
        CargoUnloaded?.Invoke(box);
        if(box.Contents.Module is BuildingKind kind)
        {
            unloadedModules[kind]=ModuleStock(kind)+1;
        }
        StockChanged?.Invoke();
    }

    internal CrashReport RecordShuttleCrash()=>RecordLosses(false,null,"Нет доступного лунного аэропорта для завершения посадки");

    internal void BeginCrash()
    {
        if(!HasTouchedDown && (State==Stage.Holding || State==Stage.Landing))
            Enter(Stage.Crashing);
    }

    internal CrashReport RecordCrash() => RecordLosses(false,null);

    internal CrashReport RecordCollisionLosses(Predicate<Passenger> stillAboard=null) => RecordLosses(true,stillAboard);

    internal CrashReport RecordPadImpactLosses() => RecordLosses(true,null,"Разрушение посадочной площадки во время финального спуска");

    CrashReport RecordLosses(bool collision,Predicate<Passenger> stillAboard,string cause=null)
    {
        if(!collision && State!=Stage.Crashing) return null;
        var modules=new Dictionary<string,int>();
        var supplies=new Dictionary<string,int>();
        var netResources=new Dictionary<string,(double amount,string unit)>();
        int destroyed=0, lostRovers=0;
        foreach(var box in manifest)
        {
            if(delivered.Contains(box)) continue;
            destroyed++;
            if(box.Contents.Robot) { lostRovers+=box.Quantity; continue; }
            var losses=box.Contents.Kind==Category.Modules?modules:supplies;
            string name=box.Contents.Name;
            losses[name]=losses.TryGetValue(name,out int count)?count+box.Quantity:box.Quantity;
            if(box.Contents.Supply>=0)
            {
                netResources.TryGetValue(name,out var previous);
                netResources[name]=(previous.amount+box.ResourceQuantity,box.Contents.Supply==1?"л":"кг");
            }
        }
        bool IsNewCasualty(Passenger passenger) =>
            passenger.Person?.Lost!=true && (stillAboard==null || stillAboard(passenger));
        var lossesText=new StringBuilder($"Рейс {Flight} · Сутки {(int)Math.Floor(ColonyDay)+1}\nРакета: «{VehicleName}»\nПогибших членов экипажа: {CrewManifest.FindAll(IsNewCasualty).Count}");
        if(cause!=null) lossesText.Append("\nПричина: ").Append(cause);
        foreach(var passenger in CrewManifest)
            if(IsNewCasualty(passenger)) lossesText.Append($"\n• {passenger.Name} — {passenger.Role}");
        lossesText.Append($"\nУничтожено контейнеров: {destroyed}\nПотерянные здания: {Format(modules)}\nПотерянные ресурсы: {Format(supplies,netResources)}\nПотерянные луноходы: {lostRovers}");
        foreach(var passenger in CrewManifest)
            if(passenger.Person!=null && IsNewCasualty(passenger))
            {
                passenger.Person.RecordDeath(cause??(collision?"Столкновение на посадочной площадке":
                    "Крушение при посадке без свободной площадки"),Flight);
                passenger.Person.DeathDate=$"Сутки {(int)Math.Floor(ColonyDay)+1}";
            }
        var report=new CrashReport(Flight,lossesText.ToString());
        Complete();
        return report;

        static string Format(Dictionary<string,int> quantities,Dictionary<string,(double amount,string unit)> resources=null)
        {
            if(quantities.Count==0) return "нет";
            var values=new List<string>(quantities.Count);
            foreach(var loss in quantities)
            {
                string amount=resources!=null && resources.TryGetValue(loss.Key,out var resource)?
                    $" ({resource.amount:N0} {resource.unit})":"";
                values.Add($"{loss.Key} × {loss.Value}{amount}");
            }
            return string.Join(", ",values);
        }
    }

    internal void Depart()
    {
        if(State!=Stage.Unloading || Delivered<Containers) return;
        Enter(Stage.Departure);
        if(Delivered>0 || CrewManifest.Count>0) CargoDelivered?.Invoke(this);
    }
    internal string DeliverySummary()
    {
        var modules=new Dictionary<string,int>();
        var equipment=new Dictionary<string,int>();
        var resources=new double[3];
        foreach(var box in manifest)
        {
            if(!delivered.Contains(box)) continue;
            var cargo=box.Contents;
            if(cargo.Supply>=0 && cargo.Supply<resources.Length)
                resources[cargo.Supply]+=box.ResourceQuantity+box.LandedDrawn;
            else
            {
                var group=cargo.Kind==Category.Modules?modules:equipment;
                group.TryGetValue(cargo.Name,out int count);
                group[cargo.Name]=count+box.Quantity;
            }
        }

        var text=new StringBuilder($"Рейс {Flight} · {VehicleName}");
        if(CrewManifest.Exists(Arrived)) text.Append("\n\nПрибывшие сотрудники:");
        foreach(var passenger in CrewManifest)
            if(Arrived(passenger)) text.Append($"\n• {passenger.Name} — {passenger.Role}");
        AppendCargo("Сооружения",modules);
        string[] names={"Продовольствие","Вода","Кислород"};
        for(int resource=0;resource<resources.Length;resource++)
            if(resources[resource]>0d)
                text.Append($"\n• {names[resource]} — {resources[resource]:0.##} {(resource==1?"л":"кг")}");
        AppendCargo("Техника",equipment);
        return text.ToString();

        bool Arrived(Passenger passenger) =>
            passenger.Person?.ArrivalFlight==Flight || passenger.Person?.Lost!=true;

        void AppendCargo(string title,Dictionary<string,int> group)
        {
            if(group.Count==0) return;
            text.Append($"\n\n{title}:");
            foreach(var entry in group) text.Append($"\n• {entry.Key} × {entry.Value}");
        }
    }

    [Serializable]
    internal sealed class FlightSave
    {
        public int number, stage, seats, modules, mass;
        public float elapsed, journey, ground, recovery;
        public bool small, shuttle;
        public string shuttleId;
        public int[] counts;
        public double[] remaining;
    }

    internal FlightSave CaptureFlight(List<Cargo> catalog)
    {
        var save=new FlightSave
        {
            number=Number,stage=(int)State,seats=SeatLimit,modules=ModuleLimit,mass=MassLimit,
            elapsed=Elapsed,journey=Journey,ground=GroundClock,recovery=GroundRecoveryClock,small=Small,shuttle=Shuttle,shuttleId=ShuttleId,
            counts=new int[catalog.Count],remaining=new double[manifest.Count]
        };
        foreach(var item in Items)
        {
            int index=catalog.FindIndex(candidate=>item.Person!=null?candidate.Person==item.Person:
                candidate.Person==null && candidate.Name==item.Name);
            if(index>=0) save.counts[index]=item.Count;
        }
        for(int i=0;i<manifest.Count;i++) save.remaining[i]=manifest[i].ResourceQuantity;
        return save;
    }

    internal LunarDelivery RestoreFlight(FlightSave save,bool detached)
    {
        var flight=detached?new LunarDelivery():this;
        if(detached)
        {
            flight.stock=stock;
            flight.RoverBatteryKwh=RoverBatteryKwh;
            flight.CargoUnloaded=CargoUnloaded;
            flight.CargoDelivered=CargoDelivered;
            flight.SuppliesLanded=SuppliesLanded;
            flight.StockChanged=StockChanged;
            flight.Ration=Ration;
            flight.SupplySecondsPerDay=SupplySecondsPerDay;
            flight.FlightCasualty=FlightCasualty;
            foreach(var item in Items)
                flight.Items.Add(new Cargo{Name=item.Name,Person=item.Person,Supply=item.Supply,Module=item.Module,
                    Robot=item.Robot,Kind=item.Kind,Kilograms=item.Kilograms,ResourceQuantity=item.ResourceQuantity,Image=item.Image});
        }
        for(int i=0;i<flight.Items.Count && i<(save.counts?.Length??0);i++) flight.Items[i].Count=save.counts[i];
        flight.Number=save.number; flight.Small=save.small; flight.Shuttle=save.shuttle; flight.ShuttleId=save.shuttleId; flight.SeatLimit=save.seats;
        flight.MassLimit=save.mass; flight.ModuleLimit=save.modules; flight.Journey=save.journey;
        flight.State=(Stage)save.stage; flight.Elapsed=save.elapsed; flight.GroundClock=save.ground;
        flight.GroundRecoveryClock=save.recovery;
        if(flight.State==Stage.Planning) return flight;
        foreach(var item in flight.Items)
        {
            if(item.Kind==Category.Crew || item.Count==0) continue;
            if(item.Supply>=0) flight.manifest.Add(new Container(item,flight.manifest.Count+1,item.Count));
            else for(int i=0;i<item.Count;i++) flight.manifest.Add(new Container(item,flight.manifest.Count+1));
        }
        for(int i=0;i<(save.remaining?.Length??0) && i<flight.manifest.Count;i++)
            flight.manifest[i].ResourceQuantity=save.remaining[i];
        flight.AssignCrew();
        return flight;
    }

    internal void RestoreStock(BuildingKind kind,int count) => unloadedModules[kind]=count;
    internal void RestoreRoverStock(int count,float battery)
    {
        stock.ConstructionRobots=count;
        stock.Battery=battery;
    }

    internal bool TryCancel()
    {
        if(State>Stage.Ready) return false;
        foreach(var passenger in CrewManifest)
            if(passenger.Person!=null) passenger.Person.InFlight=false;
        Complete();
        return true;
    }

    internal void Complete()
    {
        foreach(var item in Items) item.Count=0;
        CrewManifest.Clear();
        manifest.Clear();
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
        var text=new StringBuilder( $"{VehicleName} · {(Small?"лёгкий":"тяжёлый")} транспортный аппарат\nРейс: {Flight}\nОтправление: Земля\nНазначение: Луна\nПассажиры: {Passengers}\nМасса: {Mass:N0} кг\n\nГруз");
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
