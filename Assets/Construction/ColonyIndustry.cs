using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class ColonyIndustry
{
    internal enum Resource { Ore, Water, Refined, Fuel }
    internal const double FuelCapacity=LunarEconomy.FuelTankCapacity, FactoryFuelCapacity=20d, HangarCapacity=80d;
    internal static bool IsSolid(Resource cargo) => cargo==Resource.Ore || cargo==Resource.Refined;
    internal sealed class Pipe
    {
        public BuildingInstance Source, Target;
        public GameObject Visual;
        public Resource Cargo;
        public Vector3[] Path;
        internal long PaidCost;
        internal ConveyorTransit Transit;
        internal IndustrialPipeVisual Belt;
    }

    [Serializable]
    internal sealed class Save
    {
        public StorageSave[] stores;
        public SampleSave[] samples;
        public SampleSave analyzing, lastDeposit;
        public Vector3[] surveyed;
        public int surveys, received, stage, experiments, analysisStage;
        public float research;
        public bool earthResearch, testing, raw, concentrate;
    }

    [Serializable]
    internal sealed class StorageSave
    {
        public int building;
        public double observed, ore, water, refined, fuel;
    }

    [Serializable]
    internal struct SampleSave
    {
        public bool hasPosition;
        public Vector3 position;
    }

    internal Save Capture(List<BuildingInstance> buildings)
    {
        var savedStores=new List<StorageSave>();
        foreach(var entry in stores)
        {
            int index=buildings.IndexOf(entry.Key);
            if(index<0) continue;
            var value=entry.Value;
            savedStores.Add(new StorageSave{building=index,observed=value.Observed,ore=value.Ore,
                water=value.Water,refined=value.Refined,fuel=value.Fuel});
        }
        var savedSamples=new List<SampleSave>();
        foreach(var sample in samples) savedSamples.Add(Pack(sample));
        return new Save{stores=savedStores.ToArray(),samples=savedSamples.ToArray(),analyzing=Pack(analyzingSample),
            lastDeposit=Pack(LastDeposit),surveyed=surveyedSites.ToArray(),surveys=Surveys,received=receivedSamples,
            stage=LunariteStage,experiments=LunariteExperiments,analysisStage=materialAnalysis,research=ResearchRemaining,earthResearch=EarthResearch,
            testing=TestingLunarite,raw=rawAvailable,concentrate=concentrateAvailable};

        static SampleSave Pack(Vector3? point)=>new SampleSave{hasPosition=point.HasValue,position=point.GetValueOrDefault()};
    }

    internal void Restore(Save save,List<BuildingInstance> buildings)
    {
        if(save==null) return;
        foreach(var value in save.stores??Array.Empty<StorageSave>())
        {
            if(value==null || value.building<0 || value.building>=buildings.Count) continue;
            var site=buildings[value.building];
            if(site==null) continue;
            stores[site]=new Store{Observed=site.ProducedUnits,Ore=value.ore,Water=value.water,
                Refined=value.refined,Fuel=value.fuel};
        }
        foreach(var sample in save.samples??Array.Empty<SampleSave>()) samples.Enqueue(Unpack(sample));
        analyzingSample=Unpack(save.analyzing);
        LastDeposit=Unpack(save.lastDeposit);
        if(save.surveyed!=null) surveyedSites.AddRange(save.surveyed);
        Surveys=save.surveys; receivedSamples=save.received; LunariteStage=save.stage; LunariteExperiments=save.experiments;
        ResearchRemaining=save.research; EarthResearch=save.earthResearch;
        materialAnalysis=save.analysisStage; TestingLunarite=save.testing; rawAvailable=save.raw; concentrateAvailable=save.concentrate;

        static Vector3? Unpack(SampleSave sample)=>sample.hasPosition?sample.position:(Vector3?)null;
    }

    sealed class Store
    {
        public double Observed, Ore, Water, Refined, Fuel, Rate;
        public string Block;
    }

    readonly Dictionary<BuildingInstance, Store> stores = new Dictionary<BuildingInstance, Store>();
    readonly List<Pipe> pipes = new List<Pipe>();
    readonly Dictionary<BuildingInstance,int> connectedInputs = new Dictionary<BuildingInstance,int>();
    public IReadOnlyList<Pipe> Pipes => pipes;
    readonly Queue<Vector3?> samples=new Queue<Vector3?>();
    Vector3? analyzingSample;
    readonly List<Vector3> surveyedSites=new List<Vector3>();
    internal Vector3? LastDeposit { get; private set; }
    public int Samples
    {
        get
        {
            int count=0;
            foreach(var sample in samples) if(sample.HasValue) count++;
            return count;
        }
    }
    public int Surveys { get; private set; }
    int receivedSamples;
    public float ResearchRemaining { get; private set; }
    public bool EarthResearch { get; private set; }
    internal bool TestingLunarite { get; private set; }
    internal int LunariteExperiments { get; private set; }
    internal int LunariteStage { get; private set; }
    internal float DiscoverySeconds=26f, RawAnalysisSeconds=45f, ConcentrateAnalysisSeconds=60f;
    internal bool RequireLunariteResearch;
    bool rawAvailable, concentrateAvailable;
    int materialAnalysis;

    internal bool CanOrder(BuildingKind kind) => !RequireLunariteResearch || kind switch
    {
        BuildingKind.MaterialsStation => LunariteStage>=1,
        BuildingKind.Refinery => LunariteStage>=2,
        BuildingKind.FuelWorks => LunariteStage>=3,
        _ => true
    };

    internal static string OrderRequirement(BuildingKind kind) => kind switch
    {
        BuildingKind.MaterialsStation => "Сначала откройте лунит в лаборатории.",
        BuildingKind.Refinery => "Сначала исследуйте добытый лунит.",
        BuildingKind.FuelWorks => "Сначала исследуйте очищенный лунит.",
        _ => ""
    };
    internal float ResearchModuleRate=1.4f, RefineryRate=2f, FuelRate=1.25f;
    internal double FactoryRate(BuildingInstance site) => stores.TryGetValue(site,out var state)?state.Rate:0;

    public bool BeginResearch(bool labPowered, bool labExists, bool hasLandingPad)
    {
        if(ResearchRemaining>0f || (labExists?!labPowered:!hasLandingPad)) return false;
        analyzingSample=null;
        while(samples.Count>0 && !analyzingSample.HasValue)
        {
            if(samples.Dequeue() is Vector3 candidate &&
                !surveyedSites.Exists(prior=>(prior-candidate).sqrMagnitude<144f)) analyzingSample=candidate;
        }
        if(!analyzingSample.HasValue) return false;
        EarthResearch = !labExists;
        ResearchRemaining = EarthResearch ? 95f : Math.Max(1f,DiscoverySeconds);
        return true;
    }

    public void Tick(float seconds, IReadOnlyList<BuildingInstance> buildings,bool commandAvailable=true)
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
            building.AdvanceProduction(seconds);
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
                        if(delta>0) rawAvailable=true;
                    }
                    else input.Water += delta;
                    break;
                case BuildingKind.FuelStorage:
                    Get(building).Rate=0d;
                    if(building.TryGetComponent(out LunarBaseModule storage)) storage.SetFuelReserve(Get(building).Fuel);
                    break;
                case BuildingKind.Refinery:
                case BuildingKind.FuelWorks:
                    int required=building.Kind==BuildingKind.Refinery ? 1<<(int)Resource.Ore :
                        (1<<(int)Resource.Refined) | (1<<(int)Resource.Water);
                    Store process = Get(building);
                    connectedInputs.TryGetValue(building,out int available);
                    if(RequireLunariteResearch)
                    {
                        if(process.Ore>.0001) available|=1<<(int)Resource.Ore;
                        if(process.Refined>.0001) available|=1<<(int)Resource.Refined;
                    }
                    bool connected=building.EffectiveWork>0f && (available & required)==required;
                    process.Rate=0;
                    double tankSpace=0d;
                    if(building.Kind==BuildingKind.FuelWorks)
                        foreach(var connection in pipes)
                            if(connection.Source==building && connection.Target!=null && connection.Target.Kind==BuildingKind.FuelStorage &&
                                connection.Cargo==Resource.Fuel && connection.Visual!=null)
                                tankSpace+=Math.Max(0d,FuelCapacity-Get(connection.Target).Fuel);
                    bool hasFeed=building.Kind==BuildingKind.Refinery ? process.Ore>.0001 :
                        process.Refined>.0001 && process.Water>.0001 && process.Fuel<FactoryFuelCapacity && tankSpace>0d;
                    process.Block=hasFeed?(connected?null:"Нет подключения для подачи сырья"):building.Kind==BuildingKind.Refinery?"Недостаточно добытого лунита":
                        tankSpace<=0d?"Нет свободной подключённой цистерны":
                        process.Fuel>=FactoryFuelCapacity?"Хранилище цеха заполнено":"Недостаточно очищенного лунита или воды";
                    if(building.TryGetComponent(out LunarBaseModule hall))
                    {
                        hall.SetProcessing(connected && hasFeed);
                        if(building.Kind==BuildingKind.FuelWorks) hall.SetFuelReserve(process.Fuel);
                    }
                    if (!connected || !hasFeed) break;
                    double capacity = seconds * building.EffectiveWork * (building.Kind == BuildingKind.Refinery ? RefineryRate : FuelRate) / 60d;
                    if (building.Kind == BuildingKind.Refinery)
                    {
                        double amount = Math.Min(capacity, process.Ore);
                        process.Rate=seconds>0?amount/seconds:0;
                        process.Ore -= amount;
                        process.Refined += amount;
                        if(amount>0) concentrateAvailable=true;
                    }
                    else
                    {
                        double amount = Math.Min(Math.Max(0d,Math.Min(FactoryFuelCapacity,tankSpace)-process.Fuel),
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
            bool powered=commandAvailable && pipe.Source.HasPower && pipe.Target.HasPower;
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
                case Resource.Fuel:
                    if(pipe.Target.Kind==BuildingKind.FuelStorage)
                    {
                        double before=b.Fuel;
                        Transfer(ref a.Fuel,ref b.Fuel,Math.Min(flow,Math.Max(0d,FuelCapacity-b.Fuel)));
                        b.Rate+=seconds>0f?(b.Fuel-before)/seconds:0d;
                    }
                    break;
            }
        }
        if(commandAvailable && researchRate>0f && ResearchRemaining<=0f)
        {
            if(RequireLunariteResearch && (LunariteStage==1 && rawAvailable || LunariteStage==2 && concentrateAvailable))
            {
                materialAnalysis=LunariteStage+1;
                EarthResearch=false;
                ResearchRemaining=Math.Max(1f,materialAnalysis==2?RawAnalysisSeconds:ConcentrateAnalysisSeconds);
            }
        }
        if (commandAvailable && ResearchRemaining > 0f && (EarthResearch || researchRate>0f))
        {
            ResearchRemaining = Mathf.Max(0f, ResearchRemaining - seconds*(EarthResearch?1f:researchRate));
            if(ResearchRemaining==0f)
            {
                LastDeposit=null;
                if(materialAnalysis>0)
                {
                    LunariteStage=materialAnalysis;
                    materialAnalysis=0;
                    LunariteExperiments++;
                    return;
                }
                if(!EarthResearch && LunariteStage==0) LunariteStage=1;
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

                    }
                }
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

    internal (BuildingInstance source,BuildingInstance target,Resource cargo) RoverFreight(IReadOnlyList<BuildingInstance> buildings)
    {
        foreach(var target in buildings)
        {
            if(target==null || target.EffectiveWork<=0) continue;
            if(target.Kind is not (BuildingKind.Refinery or BuildingKind.FuelWorks)) continue;
            bool concentrate=target.Kind==BuildingKind.FuelWorks;
            Resource cargo=concentrate?Resource.Refined:Resource.Ore;
            Store receiver=Get(target);
            if((concentrate?receiver.Refined:receiver.Ore)>=4 || pipes.Exists(link=>link.Target==target && link.Cargo==cargo)) continue;
            foreach(var source in buildings)
            {
                if(source==null || source.Kind!=(concentrate?BuildingKind.Refinery:BuildingKind.MaterialsStation)) continue;
                Store sender=Get(source);
                if((concentrate?sender.Refined:sender.Ore)>=1) return (source,target,cargo);
            }
        }
        return default;
    }

    internal double LoadRover(BuildingInstance source,Resource cargo)
    {
        Store stock=Get(source);
        ref double amount=ref (cargo==Resource.Refined?ref stock.Refined:ref stock.Ore);
        double loaded=Math.Min(amount,2);
        amount-=loaded;
        return loaded;
    }

    internal void UnloadRover(BuildingInstance target,Resource cargo,double amount)
    {
        Store stock=Get(target);
        if(cargo==Resource.Refined) stock.Refined+=amount;
        else stock.Ore+=amount;
    }

    internal string ProductionBlock(BuildingInstance site) =>
        stores.TryGetValue(site,out var state)?state.Block:null;

    public string Stock(BuildingInstance item)
    {
        Store stock = Get(item);
        switch (item.Kind)
        {
            case BuildingKind.MaterialsStation: return $"Лунит в буфере: {stock.Ore:F1}";
            case BuildingKind.WaterStation: return $"Вода в буфере: {stock.Water:F1}";
            case BuildingKind.Refinery: return $"Лунит: {stock.Ore:F1} · Концентрат: {stock.Refined:F1}";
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
                var outlet=pipes.Find(link=>link.Source==item && link.Cargo==Resource.Fuel &&
                    link.Target!=null && link.Target.Kind==BuildingKind.LandingPad && link.Visual!=null);
                int launches=outlet==null?0:(int)(ExportStock(Resource.Fuel,outlet.Target)/LunarEconomy.ReturnFuelKg);
                return $"Топливо: {stock.Fuel:F1} / {FuelCapacity:F0} кг ({stock.Fuel/FuelCapacity:P0})\n{inlet}"+
                    $"\nПосадочная площадка: {(outlet!=null?"подключена":"не подключена")}"+
                    $"\nПоступление: {stock.Rate*60d:0.##} кг/мин · заправок на подключённой площадке: {launches}";
            case BuildingKind.CargoHangar:
                return $"Материалы: {stock.Ore+stock.Refined:F1} / {HangarCapacity:F0} ед."+
                    $"\nЛунит: {stock.Ore:F1} · Концентрат: {stock.Refined:F1}";
            case BuildingKind.ScienceLab:
                string task=materialAnalysis>0?"Анализ материалов":"Исследование";
                string progress=ResearchRemaining>0f && !EarthResearch ?
                    (item.HasPower?$"{task}: {Mathf.CeilToInt(ResearchRemaining)} с":$"{task} приостановлено") :
                    (item.HasPower?"Ожидание образцов":"Лаборатория обесточена");
                return $"Получено образцов: {receivedSamples} · В очереди: {Samples}\nМесторождений: {Surveys} · {progress}";
            default: return string.Empty;
        }
    }

    public static bool TryCargo(BuildingKind from, BuildingKind to, out Resource cargo)
    {
        cargo=from==BuildingKind.WaterStation?Resource.Water:from==BuildingKind.Refinery?Resource.Refined:
            from is BuildingKind.FuelWorks or BuildingKind.FuelStorage?Resource.Fuel:Resource.Ore;
        return (from==BuildingKind.MaterialsStation && to==BuildingKind.Refinery) ||
            ((from==BuildingKind.WaterStation || from==BuildingKind.Refinery) && to==BuildingKind.FuelWorks) ||
            (from==BuildingKind.FuelWorks && to==BuildingKind.FuelStorage) ||
            (from==BuildingKind.FuelStorage && to==BuildingKind.LandingPad);
    }

    bool FeedsPad(BuildingInstance tank,BuildingInstance pad)
    {
        foreach(var link in pipes)
            if(link.Cargo==Resource.Fuel && link.Source==tank && link.Target==pad && link.Visual!=null) return true;
        return false;
    }

    internal double ExportStock(Resource resource,BuildingInstance pad=null)
    {
        double total=0d;
        foreach(var entry in stores)
        {
            if(entry.Key==null || !entry.Key.isActiveAndEnabled) continue;
            if(resource==Resource.Ore) total+=entry.Value.Ore;
            if(resource==Resource.Refined) total+=entry.Value.Refined;
            if(resource==Resource.Fuel && entry.Key.Kind==BuildingKind.FuelStorage &&
                (pad==null || FeedsPad(entry.Key,pad))) total+=entry.Value.Fuel;
        }
        return total;
    }

    internal void WithdrawExport(Resource resource,double quantity,BuildingInstance pad=null)
    {
        foreach(var entry in stores)
        {
            if(quantity<=0d) break;
            if(entry.Key==null || !entry.Key.isActiveAndEnabled) continue;
            if(resource==Resource.Ore) Take(ref entry.Value.Ore,ref quantity);
            if(resource==Resource.Refined) Take(ref entry.Value.Refined,ref quantity);
            if(resource==Resource.Fuel && entry.Key.Kind==BuildingKind.FuelStorage &&
                (pad==null || FeedsPad(entry.Key,pad))) Take(ref entry.Value.Fuel,ref quantity);
        }

        static void Take(ref double stock,ref double remaining)
        {
            double drawn=Math.Min(stock,remaining);
            stock-=drawn;
            remaining-=drawn;
        }
    }

    internal int ExportSamples=>Samples;
    internal void WithdrawSamples(int quantity)
    {
        int count=samples.Count;
        for(int i=0;i<count;i++)
        {
            var sample=samples.Dequeue();
            if(sample.HasValue && quantity>0) quantity--;
            else samples.Enqueue(sample);
        }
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
            if(pipe.Source==source && pipe.Target==destination && pipe.Cargo==cargo) return false;
            else if(cargo!=Resource.Fuel && (pipe.Source==source || pipe.Target==destination && pipe.Cargo==cargo)) return false;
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

    internal static float MiningEfficiency(Vector3 position,IReadOnlyList<Vector3> deposits)
    {
        foreach(var deposit in deposits)
        {
            float x=position.x-deposit.x,z=position.z-deposit.z;
            if(x*x+z*z<=18f*18f) return 1f;
        }
        return .1f;
    }

    public static bool HasOutput(BuildingKind kind) =>
        kind == BuildingKind.MaterialsStation || kind == BuildingKind.WaterStation || kind == BuildingKind.Refinery ||
        kind==BuildingKind.FuelWorks || kind==BuildingKind.FuelStorage;

    public static Vector3 Socket(BuildingKind kind, bool output, Resource cargo)
    {
        if (kind == BuildingKind.Refinery) return output ? new Vector3(10.05f, .86f, 2.9f) : new Vector3(-10.05f, .86f, 1.9f);
        if(kind==BuildingKind.FuelStorage) return output?new Vector3(18.03f,.86f,-6.9f):new Vector3(-18.03f,.86f,6.9f);
        if(kind==BuildingKind.LandingPad) return new Vector3(-18f,.86f,-11f);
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
