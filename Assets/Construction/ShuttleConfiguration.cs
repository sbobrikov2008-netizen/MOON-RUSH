internal static class ShuttleConfiguration
{
    internal const string Name="Space Shuttle";
    internal const string AirportRequired="Для посадки космического шаттла необходимо построить лунный аэропорт";
    internal const long AirportCost=110_000_000, FirstLaunch=120_000_000, ReturnLaunch=8_000_000;
    // Reuse currently uses the first launch tariff until the dedicated tariff is balanced.
    internal const long RepeatLaunch=FirstLaunch;
    internal const int PayloadKg=40_000;
    internal const float ApproachSeconds=22f, DepartureSeconds=18f;
    internal const float AirportRadius=95f, RunwayLength=172f, RunwayWidth=46f, ParkingX=13f, ParkingZ=72f, Deck=.50f;
}
