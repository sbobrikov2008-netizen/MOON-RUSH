internal static class ShuttleConfiguration
{
    internal const string Name="Space Shuttle";
    internal const string AirportRequired="Для посадки космического шаттла необходимо построить лунный аэропорт";
    internal const long AirportCost=110_000_000, FirstLaunch=120_000_000, ReturnLaunch=8_000_000;
    // Reuse currently uses the first launch tariff until the dedicated tariff is balanced.
    internal const long RepeatLaunch=FirstLaunch;
    internal const int PayloadKg=40_000;
    internal const float ApproachSeconds=22f, DepartureSeconds=18f, DepartureRollStart=8f;
    internal const float RunwayLength=92f, RunwayWidth=34f, HangarLength=26f, HangarWidth=22f;
    internal const float HangarEntrance=RunwayLength*.5f, ParkingZ=HangarEntrance+13f, Deck=.50f;
    internal const float AirportRadius=75f;
    internal static readonly UnityEngine.Rect AirportFootprint=new UnityEngine.Rect(
        -RunwayWidth*.5f,-RunwayLength*.5f,RunwayWidth,RunwayLength+HangarLength);
}
