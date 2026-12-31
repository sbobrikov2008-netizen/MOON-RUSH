using UnityEngine;

public enum BuildingStatus
{
    Preview,
    Built
}

public enum BuildingPowerStatus
{
    Disconnected,
    Unpowered,
    Powered,
    SwitchedOff
}

public sealed class BuildingInstance : MonoBehaviour
{
    [SerializeField] BuildingDefinition definition;
    [SerializeField] BuildingStatus status;

    public BuildingPowerStatus PowerStatus { get; private set; }
    public bool HasPower => PowerStatus == BuildingPowerStatus.Powered;
    internal float AssemblyEnergySpent;
    internal long PaidCost;
    internal int AssignedWorkers, RequiredWorkers;
    internal bool DispatcherMissing;
    internal float StaffEfficiency=1f;
    internal bool MissingLaboratory, CommandUnavailable;
    internal float EffectiveWork=>HasPower && !MissingLaboratory && !CommandUnavailable?StaffEfficiency:0f;
    internal static bool NeedsLaboratory(BuildingKind kind) =>
        kind is BuildingKind.MaterialsStation or BuildingKind.Refinery or BuildingKind.FuelWorks;
    public bool IsProducing => EffectiveWork>0f && definition.productionPerMinute > 0f;
    internal float ProductionMultiplier { get; set; } = 1f;
    public double ProducedUnits { get; private set; }
    public float RequiredKw { get; private set; }
    public float ReceivedKw { get; private set; }
    float restoredAt=float.NegativeInfinity;
    bool appliedPower, everPowered;
    public bool RecentlyRestored => HasPower && Time.unscaledTime-restoredAt<7f;

    public BuildingDefinition Definition => definition;
    internal string AirportId;
    public BuildingKind Kind => definition.kind;
    public int Capacity => definition.capacity;
    public BuildingStatus Status => status;

    internal void Initialize(BuildingDefinition building, BuildingStatus state)
    {
        definition = building;
        status = state;
        if (state == BuildingStatus.Built) SetPower(building.kind is BuildingKind.LandingPad or BuildingKind.UnitedStatesFlag or BuildingKind.LunarAirport ?
            BuildingPowerStatus.Powered : BuildingPowerStatus.Disconnected);
    }

    internal void SetPower(BuildingPowerStatus state,float requiredKw=-1f)
    {
        RequiredKw=requiredKw>=0f?requiredKw:definition.powerDemandKw;
        ReceivedKw=state==BuildingPowerStatus.Powered?RequiredKw:0f;
        if (appliedPower && state == PowerStatus) return;
        bool wasPowered = HasPower;
        PowerStatus = state;
        if(HasPower)
        {
            if(!wasPowered && everPowered) restoredAt=Time.unscaledTime;
            everPowered=true;
        }
        if (appliedPower && wasPowered == HasPower) return;
        appliedPower = true;
        if (TryGetComponent(out LunarBaseModule module)) module.SetPowered(HasPower);
        if (TryGetComponent(out PressureCorridor corridor)) corridor.SetPowered(HasPower);
        if (TryGetComponent(out LunarLandingPad pad)) pad.SetPowered(HasPower);
    }

    internal void AdvanceProduction(float seconds)
    {
        if (status == BuildingStatus.Built && IsProducing)
            ProducedUnits += definition.productionPerMinute * ProductionMultiplier * EffectiveWork * seconds / 60d;
    }
}
