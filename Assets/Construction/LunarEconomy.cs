using System;
using System.Collections.Generic;
using System.Globalization;

internal static class LunarEconomy
{
    internal const long InitialBudget=500_000_000, LegacyDollarsPerCredit=5_000;
    internal const long CorridorPerMeter=100_000, CablePerMeter=10_000, PipePerMeter=50_000, ConveyorPerMeter=75_000;
    internal const int ScrapPercent=25, FuelTankCapacity=5_000, ReturnFuelKg=10_000, OpenSampleDemand=500, ContractSampleKg=50;
    internal const long ReturnPreparation=10_000_000, ReturnFuelPerKg=1_000, CancellationFee=500_000;
    internal static readonly long[] SalePerKg={50_000,120_000,200_000};
    internal static readonly long[] CargoPrices={50_000,40_000,100_000}; // food, water, oxygen per package
    internal const long RoverPrice=8_000_000;
    internal const int FullSupportDays=10;
    internal enum Vehicle { Falcon9, Starship, Shuttle }
    internal enum Category { Construction, Launch, Fuel, Grant, Commerce, Salvage }
    internal static readonly (string label,long preparation,long fuel)[] Vehicles={
        ("Falcon 9",50_000_000,15_000_000),("Starship",100_000_000,50_000_000),
        (ShuttleConfiguration.Name,ShuttleConfiguration.FirstLaunch,0)
    };
    internal static readonly (string title,long amount)[] Grants={
        ("Первая высадка",20_000_000),("Запуск командного пункта",10_000_000),
        ("Самообеспечение кислородом",15_000_000),("Самообеспечение водой",15_000_000),
        ("Самообеспечение продовольствием",20_000_000),("10 суток полного самообеспечения",50_000_000),
        ("Запуск лаборатории",25_000_000),("10 жителей",30_000_000),
        ("Запуск промышленного комплекса",60_000_000),("Первое ракетное топливо",40_000_000),
        ("50 жителей",100_000_000),("100 жителей",200_000_000)
    };

    // Temporary playtest switch. The published economy tables stay available for normal play.
    internal static readonly bool FreeConstructionForPlaytests=true;
    internal static long ConstructionPrice(BuildingKind kind) =>
        FreeConstructionForPlaytests?0L:Structure(kind);
    internal static long ConstructionRate(long normalRate) =>
        FreeConstructionForPlaytests?0L:normalRate;

    internal static long Structure(BuildingKind kind) => kind switch
    {
        BuildingKind.LandingPad=>15_000_000, BuildingKind.CommandPost=>25_000_000,
        BuildingKind.SolarStation=>8_000_000, BuildingKind.Habitat=>20_000_000,
        BuildingKind.WaterStation=>15_000_000, BuildingKind.OxygenStation=>12_000_000,
        BuildingKind.Greenhouse=>18_000_000, BuildingKind.AirlockCapsule=>5_000_000,
        BuildingKind.CargoHangar=>15_000_000, BuildingKind.ScienceLab or BuildingKind.ResearchModule=>30_000_000,
        BuildingKind.MaterialsStation=>25_000_000, BuildingKind.Refinery=>35_000_000,
        BuildingKind.FuelWorks=>45_000_000, BuildingKind.FuelStorage=>8_000_000,
        BuildingKind.LunarAirport=>ShuttleConfiguration.AirportCost, BuildingKind.DockingNode=>2_000_000, _=>0
    };

    internal static string Dollars(long amount) =>
        (amount<0?"−":"")+"$"+Math.Abs(amount).ToString("N0",CultureInfo.GetCultureInfo("ru-RU"));

    internal static long Refund(long paid) => paid*ScrapPercent/100;
    internal static long ReturnCost(int ownFuel) => ReturnPreparation+(ReturnFuelKg-ownFuel)*ReturnFuelPerKg;

    [Serializable] internal sealed class Entry
    {
        public string title, detail;
        public Category category;
        public long amount, balance, utcTicks, savings;
    }

    [Serializable] internal sealed class ReturnFlight
    {
        public string id;
        public int samples, refined, fuel, ore;
        public string shuttleId, airportId;
        public long revenue;
        public float elapsed, duration;
        public UnityEngine.Vector2 origin;
        public UnityEngine.Vector3 launchPosition;
        public UnityEngine.Quaternion launchRotation;
    }

    [Serializable] internal sealed class Save
    {
        public long balance=InitialBudget, grants, launchPreparation;
        public double supportedDays;
        public int samplesSold, nextReturn;
        public Entry[] entries;
        public ReturnFlight[] flights;
        public List<string> reusableShuttles=new();
    }
}
