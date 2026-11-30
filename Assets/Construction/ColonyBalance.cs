using System;
using System.Collections.Generic;

[Serializable]
internal sealed class ColonyBalance
{
    public float secondsPerDay=120, expeditionDays=180;
    public float foodPerPerson=.8f, waterPerPerson=2f, oxygenPerPerson=.85f;
    public float foodReserve=144, waterReserve=360, oxygenReserve=153;
    public float greenhouseCapacity=12, waterCapacity=15, oxygenCapacity=15;
    public int roversPerOperator=2;
    public int smallMass=30000, largeMass=48000, smallModules=2, largeModules=4, smallSeats=2, largeSeats=6;
    public float roverBatteryKwh=12, padAssemblyKwh=6, commandAssemblyKwh=4;
    public int commandStaff=2, waterStaff=1, oxygenStaff=2, greenhouseStaff=3;
    public int miningStaff=2, refiningStaff=1, labStaff=2, moduleStaff=3, fuelStaff=2;
    public float researchModuleRate=1.4f;
    public float refineryPerMinute=2f, fuelPerMinute=1.25f;
    public float[] moduleEfficiency={0,.22f,.58f,1};
    public float[] greenhouseEfficiency={0,.15f,.55f,1};
    public float[] industrialEfficiency={0,.40f,1};
    public float[] researchEfficiency={0,.32f,1};
    public float[] commandEfficiency={0,.35f,1};
}

internal enum CrewProfession { Operator, Engineer, Scientist }

internal sealed class ColonyPersonnel
{
    internal sealed class Member
    {
        internal readonly string Name;
        internal readonly int Age;
        internal readonly CrewProfession Profession;
        internal double Arrival=-1;
        internal bool InFlight, Lost;
        internal string Assignment;
        internal Member(string name,int age,CrewProfession profession)
        { Name=name; Age=age; Profession=profession; }
        internal bool Available=>Arrival<0 && !InFlight && !Lost;
        internal string Role=>RoleName(Profession);
    }
    internal static string RoleName(CrewProfession profession) => profession switch
    {
        CrewProfession.Operator=>"Оператор миссии",
        CrewProfession.Engineer=>"Инженер жизнеобеспечения",
        _=>"Научный сотрудник"
    };
    internal static string Duties(CrewProfession profession) => profession switch
    {
        CrewProfession.Operator=>"Связь, командный центр, полёты и луноходы",
        CrewProfession.Engineer=>"Вода, кислород, пища, энергетика и добыча",
        _=>"Лаборатории, лунит и эксперименты"
    };
    internal readonly Member[] Members=
    {
        new Member("Эвелин Брукс",38,CrewProfession.Operator),new Member("Ной Беннетт",34,CrewProfession.Operator),
        new Member("Майя Чен",42,CrewProfession.Operator),new Member("Лиам Картер",31,CrewProfession.Operator),
        new Member("София Ривера",37,CrewProfession.Operator),new Member("Итан Уорд",46,CrewProfession.Operator),
        new Member("Ава Морган",33,CrewProfession.Engineer),new Member("Лукас Рид",40,CrewProfession.Engineer),
        new Member("Мила Патель",35,CrewProfession.Engineer),new Member("Оливер Хейс",44,CrewProfession.Engineer),
        new Member("Нора Ким",32,CrewProfession.Engineer),new Member("Элайджа Кинг",39,CrewProfession.Engineer),
        new Member("Харпер Скотт",28,CrewProfession.Engineer),new Member("Джулиан Форд",47,CrewProfession.Engineer),
        new Member("Амира Джексон",41,CrewProfession.Scientist),new Member("Лео Нгуен",36,CrewProfession.Scientist),
        new Member("Ханна Коул",30,CrewProfession.Scientist),new Member("Габриэль Сильва",43,CrewProfession.Scientist),
        new Member("Зои Паркер",34,CrewProfession.Scientist),new Member("Калеб Янг",49,CrewProfession.Scientist)
    };
}
