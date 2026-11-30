using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class ColonyIndustry
{
    internal enum Resource { Ore, Water, Refined, Fuel }
    internal const double FuelCapacity=120d, FactoryFuelCapacity=20d, HangarCapacity=80d;
    internal static bool IsSolid(Resource cargo) => cargo==Resource.Ore || cargo==Resource.Refined;
    internal sealed class Pipe
    {
        public BuildingInstance Source, Target;
        public GameObject Visual;
        public Resource Cargo;
        public Vector3[] Path;
        internal ConveyorTransit Transit;
        internal IndustrialPipeVisual Belt;
    }

    sealed class Store
    {
        public double Observed, Ore, Water, Refined, Fuel, Rate;
    }

    readonly Dictionary<BuildingInstance, Store> stores = new Dictionary<BuildingInstance, Store>();
    readonly List<Pipe> pipes = new List<Pipe>();
    readonly Dictionary<BuildingInstance,int> connectedInputs = new Dictionary<BuildingInstance,int>();
    public IReadOnlyList<Pipe> Pipes => pipes;
    readonly Queue<Vector3?> samples=new Queue<Vector3?>();
    Vector3? analyzingSample;
    readonly List<Vector3> surveyedSites=new List<Vector3>();
    internal Vector3? LastDeposit { get; private set; }
    public int Samples => samples.Count;
    public int Surveys { get; private set; }
    int receivedSamples;
    public float ResearchRemaining { get; private set; }
    public bool EarthResearch { get; private set; }
    internal bool TestingLunarite { get; private set; }
    internal int LunariteExperiments { get; private set; }
    double sampleProgress;
    internal float ResearchModuleRate=1.4f, RefineryRate=2f, FuelRate=1.25f;
    internal double FactoryRate(BuildingInstance site) => stores.TryGetValue(site,out var state)?state.Rate:0;

    public bool BeginResearch(bool labPowered, bool labExists, bool hasLandingPad)
    {
        if (Samples == 0 || ResearchRemaining > 0f || (labExists ? !labPowered : !hasLandingPad)) return false;
        analyzingSample=samples.Dequeue();
        EarthResearch = !labExists;
        ResearchRemaining = EarthResearch ? 95f : 26f;
        return true;
    }

    public void Tick(float seconds, IReadOnlyList<BuildingInstance> buildings)
    {
        float researchRate=0f;
        connectedInputs.Clear();
        foreach(Pipe link in pipes)
        {
            if (link.Source==null || link.Target==null || link.Visual==null) continue;
            connectedInputs.TryGetValue(link.Target,out int flags);
            connectedInputs[link.Target]=flags | (1<<(int)link.Cargo);
        }
        foreach (BuildingInstance building in buildings)
        {
            if (building == null || !building.isActiveAndEnabled) continue;
            switch (building.Kind)
            {
                case BuildingKind.ResearchModule:
                case BuildingKind.ScienceLab:
                    researchRate+=building.EffectiveWork*(building.Kind==BuildingKind.ResearchModule?ResearchModuleRate:1f);
                    if(building.TryGetComponent(out LunarBaseModule observatory))
                        observatory.SetObservation(ResearchRemaining>0f && !EarthResearch && building.EffectiveWork>0f);
                    break;
                case BuildingKind.MaterialsStation:
                case BuildingKind.WaterStation:
                    Store input = Get(building);
                    double delta = Math.Max(0d, building.ProducedUnits - input.Observed);
                    input.Observed = building.ProducedUnits;
                    if (building.Kind == BuildingKind.MaterialsStation)
                    {
                        input.Ore += delta;
                        sampleProgress += delta;
                        int found = (int)sampleProgress;
                        for(int i=0;i<found;i++) CollectSample(building.transform.position);
                        sampleProgress -= found;
                    }
                    else input.Water += delta;
                    break;
                case BuildingKind.FuelStorage:
                    if(building.TryGetComponent(out LunarBaseModule storage)) storage.SetFuelReserve(Get(building).Fuel);
                    break;
                case BuildingKind.Refinery:
                case BuildingKind.FuelWorks:
                    int required=building.Kind==BuildingKind.Refinery ? 1<<(int)Resource.Ore :
                        (1<<(int)Resource.Refined) | (1<<(int)Resource.Water);
                    bool connected=building.EffectiveWork>0f && connectedInputs.TryGetValue(building,out int available) &&
                        (available & required)==required;
                    Store process = Get(building);
                    process.Rate=0;
                    bool hasFeed=building.Kind==BuildingKind.Refinery ? process.Ore>.0001 :
                        process.Refined>.0001 && process.Water>.0001 && process.Fuel<FactoryFuelCapacity;
                    if(building.TryGetComponent(out LunarBaseModule hall))
                    {
                        hall.SetProcessing(connected && hasFeed);
                        if(building.Kind==BuildingKind.FuelWorks) hall.SetFuelReserve(process.Fuel);
                    }
                    if (!connected) break;
                    double capacity = seconds * building.EffectiveWork * (building.Kind == BuildingKind.Refinery ? RefineryRate : FuelRate) / 60d;
                    if (building.Kind == BuildingKind.Refinery)
                    {
                        double amount = Math.Min(capacity, process.Ore);
                        process.Rate=seconds>0?amount/seconds:0;
                        process.Ore -= amount;
                        process.Refined += amount;
                    }
                    else
                    {
                        double amount = Math.Min(Math.Max(0d,FactoryFuelCapacity-process.Fuel),
                            Math.Min(capacity, Math.Min(process.Refined, process.Water)));
                        process.Refined -= amount;
                        process.Water -= amount;
                        process.Rate=seconds>0?amount/seconds:0;
                        process.Fuel += amount;
                    }
                    break;
            }
        }
        foreach (Pipe pipe in pipes)
        {
            if (pipe.Source == null || pipe.Target == null || pipe.Visual == null) continue;
            bool powered=pipe.Source.HasPower && pipe.Target.HasPower;
            if(pipe.Transit!=null)
            {
                Store sender=Get(pipe.Source),receiver=Get(pipe.Target);
                if(pipe.Cargo==Resource.Ore)
                    MoveSolid(ref sender.Ore,ref receiver.Ore);
                else MoveSolid(ref sender.Refined,ref receiver.Refined);
                void MoveSolid(ref double from,ref double to)
                {
                    to+=pipe.Transit.Tick(seconds,powered,from,out double loaded);
                    from-=loaded;
                }
                if(pipe.Belt!=null) pipe.Belt.SyncCargo();
                continue;
            }
            if (!powered) continue;
            Store a = Get(pipe.Source), b = Get(pipe.Target);
            double flow = 4d * seconds / 60d;
            switch (pipe.Cargo)
            {
                case Resource.Water: Transfer(ref a.Water, ref b.Water, flow); break;
                case Resource.Fuel: Transfer(ref a.Fuel,ref b.Fuel,Math.Min(flow,Math.Max(0d,FuelCapacity-b.Fuel))); break;
            }
        }
        if(researchRate>0f && ResearchRemaining<=0f) BeginResearch(true,true,false);
        if (ResearchRemaining > 0f && (EarthResearch || researchRate>0f))
        {
            ResearchRemaining = Mathf.Max(0f, ResearchRemaining - seconds*(EarthResearch?1f:researchRate));
            if(ResearchRemaining==0f)
            {
                LastDeposit=null;
                if(TestingLunarite)
                {
                    LunariteExperiments++;
                    TestingLunarite=false;
                    return;
                }
                if(analyzingSample is Vector3 site)
                {
                    site.y=0f;
                    if(!surveyedSites.Exists(prior=>(prior-site).sqrMagnitude<144f))
                    {
                        surveyedSites.Add(site);
                        LastDeposit=site;
                        Surveys++;
                        if(!EarthResearch)
                        {
                            TestingLunarite=true;
                            ResearchRemaining=12f;
                        }
                    }
                }
                else Surveys++;
                analyzingSample=null;
            }
        }

        static void Transfer(ref double a, ref double b, double maximum)
        {
            double amount = Math.Min(a, maximum);
            a -= amount;
            b += amount;
        }
    }

    public string Stock(BuildingInstance item)
    {
        Store stock = Get(item);
        switch (item.Kind)
        {
            case BuildingKind.MaterialsStation: return $"Реголит в буфере: {stock.Ore:F1}";
            case BuildingKind.WaterStation: return $"Вода в буфере: {stock.Water:F1}";
            case BuildingKind.Refinery: return $"Реголит: {stock.Ore:F1} · Концентрат: {stock.Refined:F1}";
            case BuildingKind.FuelWorks: return $"Концентрат: {stock.Refined:F1} · Вода: {stock.Water:F1}\nГотовое топливо: {stock.Fuel:F1} / {FactoryFuelCapacity:F0} ед."+
                (stock.Fuel>=FactoryFuelCapacity ? "\nБуфер заполнен. Производство приостановлено." : "");
            case BuildingKind.FuelStorage:
                string inlet="Трубопровод не подключён";
                foreach(var connection in pipes)
                    if(connection.Target==item && connection.Cargo==Resource.Fuel && connection.Visual!=null && connection.Source!=null)
                    {
                        inlet=connection.Source.HasPower && item.HasPower?"Трубопровод подключён":
                            "Трубопровод подключён · перекачка остановлена";
                        break;
                    }
                return $"Топливо: {stock.Fuel:F1} / {FuelCapacity:F0} ед. ({stock.Fuel/FuelCapacity:P0})\n{inlet}";
            case BuildingKind.CargoHangar:
                return $"Материалы: {stock.Ore+stock.Refined:F1} / {HangarCapacity:F0} ед."+
                    $"\nРеголит: {stock.Ore:F1} · Концентрат: {stock.Refined:F1}";
            case BuildingKind.ScienceLab:
                string progress=ResearchRemaining>0f && !EarthResearch ?
                    (item.HasPower?$"Анализ образца: {Mathf.CeilToInt(ResearchRemaining)} с":"Исследование приостановлено") :
                    (item.HasPower?"Ожидание образцов":"Лаборатория обесточена");
                return $"Получено образцов: {receivedSamples} · В очереди: {Samples}\nМесторождений: {Surveys} · {progress}";
            default: return string.Empty;
        }
    }

    public static bool TryCargo(BuildingKind from, BuildingKind to, out Resource cargo)
    {
        cargo=from==BuildingKind.WaterStation?Resource.Water:from==BuildingKind.Refinery?Resource.Refined:
            from==BuildingKind.FuelWorks?Resource.Fuel:Resource.Ore;
        return (from==BuildingKind.MaterialsStation && to==BuildingKind.Refinery) ||
            ((from==BuildingKind.WaterStation || from==BuildingKind.Refinery) && to==BuildingKind.FuelWorks) ||
            (from==BuildingKind.FuelWorks && to==BuildingKind.FuelStorage);
    }

    internal double StoreMaterials(BuildingInstance hangar,IReadOnlyList<BuildingInstance> buildings)
    {
        if(hangar==null || hangar.Kind!=BuildingKind.CargoHangar) return 0d;
        Store cargo=Get(hangar);
        var available=Math.Max(0d,HangarCapacity-cargo.Ore-cargo.Refined);
        double moved=0d;
        foreach(BuildingInstance building in buildings)
        {
            if(available<=0d) break;
            if(building==null || (building.Kind!=BuildingKind.MaterialsStation && building.Kind!=BuildingKind.Refinery)) continue;
            if(pipes.Exists(link=>link.Source==building && IsSolid(link.Cargo))) continue;
            Store origin=Get(building);
            bool raw=building.Kind==BuildingKind.MaterialsStation;
            double amount=Math.Min(available,raw?origin.Ore:origin.Refined);
            if(raw) { origin.Ore-=amount; cargo.Ore+=amount; }
            else { origin.Refined-=amount; cargo.Refined+=amount; }
            available-=amount;
            moved+=amount;
        }
        return moved;
    }

    public bool Free(BuildingInstance source, BuildingInstance destination, Resource cargo)
    {
        foreach (Pipe pipe in pipes)
            if (pipe.Source == source || (pipe.Target == destination && pipe.Cargo == cargo)) return false;
        return true;
    }

    public void Add(BuildingInstance source, BuildingInstance destination, Resource cargo, GameObject visual, Vector3[] path)
    {
        var pipe=new Pipe { Source=source,Target=destination,Cargo=cargo,Visual=visual,Path=path };
        if(IsSolid(cargo))
        {
            pipe.Transit=new ConveyorTransit(path);
            if(visual!=null && visual.TryGetComponent(out pipe.Belt)) pipe.Belt.BindCargo(pipe.Transit);
        }
        pipes.Add(pipe);
    }

    public void SyncPower()
    {
        foreach(Pipe pipe in pipes)
        {
            if(pipe.Transit==null || pipe.Belt==null) continue;
            bool available=pipe.Source!=null && pipe.Target!=null && pipe.Source.HasPower && pipe.Target.HasPower;
            if(available || !pipe.Transit.Moving) continue;
            pipe.Transit.SetPower(false);
            pipe.Belt.SyncCargo();
        }
    }

    public void Remove(Pipe pipe)
    {
        if(!pipes.Remove(pipe)) return;
        if(pipe.Transit==null || pipe.Source==null) return;
        Store source=Get(pipe.Source);
        if(pipe.Cargo==Resource.Ore) source.Ore+=pipe.Transit.Recover();
        else source.Refined+=pipe.Transit.Recover();
    }
    public void Forget(BuildingInstance building) => stores.Remove(building);
    public void CollectSample()
    {
        samples.Enqueue(null);
        receivedSamples++;
    }
    public void CollectSample(Vector3 site)
    {
        site.y=0f;
        if(analyzingSample is Vector3 active && (active-site).sqrMagnitude<144f) return;
        if(surveyedSites.Exists(prior=>(prior-site).sqrMagnitude<144f)) return;
        foreach(var pending in samples)
            if(pending is Vector3 point && (point-site).sqrMagnitude<144f) return;
        samples.Enqueue(site);
        receivedSamples++;
    }

    public static bool HasOutput(BuildingKind kind) =>
        kind == BuildingKind.MaterialsStation || kind == BuildingKind.WaterStation || kind == BuildingKind.Refinery || kind==BuildingKind.FuelWorks;

    public static Vector3 Socket(BuildingKind kind, bool output, Resource cargo)
    {
        if (kind == BuildingKind.Refinery) return output ? new Vector3(10.05f, .86f, 2.9f) : new Vector3(-10.05f, .86f, 1.9f);
        if(kind==BuildingKind.FuelStorage) return new Vector3(-18.03f,.86f,6.9f);
        if(kind==BuildingKind.FuelWorks && output) return new Vector3(15.23f,.86f,-1.9f);
        if (kind == BuildingKind.FuelWorks) return cargo == Resource.Water ?
            new Vector3(15.23f, .86f, 3.8f) : new Vector3(-15.23f, .86f, 1.9f);
        return new Vector3(9.04f, .86f, -4.5f);
    }

    Store Get(BuildingInstance building)
    {
        if (!stores.TryGetValue(building, out Store store))
        {
            store = new Store();
            stores.Add(building, store);
        }
        return store;
    }
}
