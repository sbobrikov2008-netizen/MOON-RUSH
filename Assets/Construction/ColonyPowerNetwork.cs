using System;
using System.Collections.Generic;

internal static class ColonyPowerNetwork
{
    internal readonly struct Balance
    {
        public readonly float Generation, Demand, Served;

        public Balance(float generation, float demand, float served)
        {
            Generation = generation;
            Demand = demand;
            Served = served;
        }

        public float Deficit => Math.Max(0f, Demand - Generation);
    }

    internal static bool NeedsCommand(BuildingKind kind) =>
        kind is not (BuildingKind.LandingPad or BuildingKind.AirlockCapsule or BuildingKind.UnitedStatesFlag or BuildingKind.LunarAirport or BuildingKind.FuelStorage);

    internal sealed class Topology
    {
        internal BuildingInstance Command;
        internal bool Dirty=true;
        internal readonly HashSet<BuildingInstance> Connected=new();
        internal readonly List<BuildingInstance> Consumers=new();
        internal HashSet<BuildingInstance> Pressurized=new();
        internal readonly Dictionary<PressureCorridor,float> CorridorMeters=new();
    }

    public static Balance Recalculate(BuildingInstance command, IReadOnlyList<BuildingInstance> buildings,
        IReadOnlyList<PressureNetwork.Edge> edges, IReadOnlyDictionary<BuildingInstance, SolarPowerCable> sources,
        IEnumerable<(BuildingInstance a, BuildingInstance b)> peers = null,
        Func<BuildingInstance, float> sunlight = null, ISet<BuildingInstance> disabled = null, Topology topology = null)
    {
        if(command==null || !command.isActiveAndEnabled)
        {
            foreach(var site in buildings)
                if(site!=null && site.isActiveAndEnabled)
                    site.SetPower(NeedsCommand(site.Kind)?BuildingPowerStatus.Disconnected:BuildingPowerStatus.Powered,
                        NeedsCommand(site.Kind)?site.Definition.powerDemandKw:0f);
            return new Balance(0f,0f,0f);
        }

        topology??=new Topology();
        if(topology.Dirty || topology.Command!=command)
            RebuildTopology(topology,command,edges,sources,peers);

        var connected=topology.Connected;
        var pressure=topology.Pressurized;
        float supply = 0f, demand = 0f, served = 0f;
        var consumers=topology.Consumers;
        consumers.Clear();
        foreach (BuildingInstance building in buildings)
        {
            if (building == null || !building.isActiveAndEnabled) continue;
            if (building.Kind is BuildingKind.LandingPad or BuildingKind.UnitedStatesFlag or BuildingKind.LunarAirport or BuildingKind.FuelStorage)
            {
                building.SetPower(BuildingPowerStatus.Powered);
                continue;
            }
            bool inGrid = connected.Contains(building) || pressure.Contains(building);
            if (building.Kind == BuildingKind.MaterialsStation || building.Kind == BuildingKind.Refinery ||
                (building.Kind == BuildingKind.FuelWorks || building.Kind==BuildingKind.FuelStorage)) inGrid = pressure.Contains(building);
            if (building.TryGetComponent(out PressureCorridor corridor))
                inGrid = PressureNetwork.IsConnected(corridor) && pressure.Contains(corridor.First);
            if (!inGrid)
            {
                building.SetPower(BuildingPowerStatus.Disconnected,Load(building));
                continue;
            }
            bool off = building.Kind == BuildingKind.SolarStation && disabled != null && disabled.Contains(building);
            if (off)
            {
                building.SetPower(BuildingPowerStatus.SwitchedOff,Load(building));
                continue;
            }
            if (building.Kind == BuildingKind.SolarStation)
                supply += building.Definition.solarCapacityKw * Clamp01(sunlight?.Invoke(building) ?? 1f);
            consumers.Add(building);
            demand += Load(building);
        }
        consumers.Sort((a, b) =>
        {
            if (a == command) return b == command ? 0 : -1;
            if (b == command) return 1;
            int priority = a.Definition.powerPriority.CompareTo(b.Definition.powerPriority);
            return priority != 0 ? priority : a.GetInstanceID().CompareTo(b.GetInstanceID());
        });

        bool higherPriorityShed = false;
        int shedPriority = int.MaxValue;
        foreach (BuildingInstance consumer in consumers)
        {
            float watts = Load(consumer);
            bool powered = (consumer == command || (command != null && command.HasPower)) && supply > 0f && served + watts <= supply + .0001f &&
                (!higherPriorityShed || consumer.Definition.powerPriority <= shedPriority);
            if (powered) served += watts;
            else
            {
                higherPriorityShed = true;
                shedPriority = Math.Min(shedPriority, consumer.Definition.powerPriority);
            }
            consumer.SetPower(powered ? BuildingPowerStatus.Powered : BuildingPowerStatus.Unpowered,watts);
        }
        return new Balance(supply, demand, served);

        float Load(BuildingInstance building)
        {
            float load = building.Definition.powerDemandKw;
            if (building.TryGetComponent(out PressureCorridor corridor) && topology.CorridorMeters.TryGetValue(corridor, out float meters))
                load *= Math.Max(1f, meters / 20f);
            return load;
        }

        static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
    }

    static void RebuildTopology(Topology topology,BuildingInstance command,IReadOnlyList<PressureNetwork.Edge> edges,
        IReadOnlyDictionary<BuildingInstance,SolarPowerCable> sources,IEnumerable<(BuildingInstance a,BuildingInstance b)> peers)
    {
        var electric=new Dictionary<BuildingInstance,List<BuildingInstance>>();
        foreach(var source in sources)
            if(source.Value!=null && source.Value.IsTransmitting) Link(source.Key,source.Value.Command);
        if(peers!=null) foreach(var peer in peers) Link(peer.a,peer.b);

        var connected=topology.Connected;
        connected.Clear();
        var queue=new Queue<BuildingInstance>();
        connected.Add(command);
        queue.Enqueue(command);
        while(queue.Count>0)
        {
            var node=queue.Dequeue();
            if(!electric.TryGetValue(node,out var neighbors)) continue;
            foreach(var neighbor in neighbors)
                if(connected.Add(neighbor)) queue.Enqueue(neighbor);
        }
        topology.Pressurized=PressureNetwork.BuildingsReachableFrom(command,edges);
        topology.CorridorMeters.Clear();
        foreach(var edge in edges)
        {
            if(edge.Corridor==null) continue;
            topology.CorridorMeters.TryGetValue(edge.Corridor,out float length);
            topology.CorridorMeters[edge.Corridor]=length+UnityEngine.Vector3.Distance(edge.From,edge.To);
        }
        topology.Command=command;
        topology.Dirty=false;

        void Link(BuildingInstance a, BuildingInstance b)
        {
            if (a == null || b == null || !a.isActiveAndEnabled || !b.isActiveAndEnabled) return;
            Add(a, b);
            Add(b, a);
        }

        void Add(BuildingInstance a, BuildingInstance b)
        {
            if (!electric.TryGetValue(a, out var neighbors))
            {
                neighbors = new List<BuildingInstance>();
                electric.Add(a, neighbors);
            }
            neighbors.Add(b);
        }

    }
}
