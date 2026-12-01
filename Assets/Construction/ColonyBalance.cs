using System;

[Serializable]
internal sealed class ColonyBalance
{
    public float secondsPerDay=120, expeditionDays=730;
    public float foodPerPerson=.8f, waterPerPerson=2f, oxygenPerPerson=.85f;
    public float greenhouseCapacity=12, waterCapacity=15, oxygenCapacity=15;
    public int roversPerDispatcher=2;
    public int smallMass=30000, largeMass=48000, smallModules=2, largeModules=4, smallSeats=2, largeSeats=6;
    public int startingFlightBudget=100000, flightCancellationPenalty=5000;
    public float roverBatteryKwh=12, padAssemblyKwh=6, commandAssemblyKwh=4;
    public float surveyStopSeconds=6, lunariteDiscoverySeconds=26, rawAnalysisSeconds=45, concentrateAnalysisSeconds=60;
    public float refineryPerMinute=2f, fuelPerMinute=1.25f;
}

internal enum CrewProfession { Dispatcher, Engineer, Scientist }

internal sealed class ColonyPersonnel
{
    internal sealed class Member
    {
        internal readonly string Name;
        internal readonly int Age;
        internal readonly string Home, University;
        internal string Profile=>$"{Age} лет · США\nРодной город: {Home}\nОбразование: {University}\n{Role}\n{Duties(Profession)}";
        internal readonly CrewProfession Profession;
        internal double Arrival=-1;
        internal bool InFlight, Lost;
        internal string DeathDate, DeathFlight, DeathCause;
        internal readonly double[] DaysWithoutSupply=new double[3];

        internal bool RecordDeath(string cause,string flight=null)
        {
            if(Lost) return false;
            Lost=true;
            InFlight=false;
            Assignment=null;
            Workplace=null;
            DeathDate=DateTime.UtcNow.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            DeathFlight=flight;
            DeathCause=cause;
            return true;
        }
        internal string Assignment;
        internal BuildingKind? Workplace;
        internal Member(string name,int age,CrewProfession profession,string home,string university)
        { Name=name; Age=age; Profession=profession; Home=home; University=university; }
        internal bool Available=>Arrival<0 && !InFlight && !Lost;
        internal string Role=>RoleName(Profession);
    }
    internal static string RoleName(CrewProfession profession) => profession switch
    {
        CrewProfession.Dispatcher=>"Диспетчер",
        CrewProfession.Engineer=>"Инженер",
        _=>"Учёный"
    };
    internal static string Duties(CrewProfession profession) => profession switch
    {
        CrewProfession.Dispatcher=>"Связь, командный центр, полёты и луноходы",
        CrewProfession.Engineer=>"Вода, кислород, пища, энергетика и добыча",
        _=>"Лаборатории, лунит и эксперименты"
    };
    internal readonly Member[] Members=
    {
        new Member("Эвелин Брукс",38,CrewProfession.Dispatcher,"Хьюстон, Техас","Rice University"),new Member("Ной Беннетт",34,CrewProfession.Dispatcher,"Пасадина, Калифорния","Caltech"),
        new Member("Майя Чен",42,CrewProfession.Dispatcher,"Бостон, Массачусетс","MIT"),new Member("Лиам Картер",31,CrewProfession.Dispatcher,"Денвер, Колорадо","University of Colorado Boulder"),
        new Member("София Ривера",37,CrewProfession.Dispatcher,"Майами, Флорида","University of Miami"),new Member("Итан Уорд",46,CrewProfession.Dispatcher,"Сиэтл, Вашингтон","University of Washington"),
        new Member("Ава Морган",33,CrewProfession.Engineer,"Атланта, Джорджия","Georgia Tech"),new Member("Лукас Рид",40,CrewProfession.Engineer,"Остин, Техас","University of Texas at Austin"),
        new Member("Мила Патель",35,CrewProfession.Engineer,"Мэдисон, Висконсин","University of Wisconsin–Madison"),new Member("Оливер Хейс",44,CrewProfession.Engineer,"Тусон, Аризона","University of Arizona"),
        new Member("Нора Ким",32,CrewProfession.Engineer,"Анн-Арбор, Мичиган","University of Michigan"),new Member("Элайджа Кинг",39,CrewProfession.Engineer,"Питтсбург, Пенсильвания","Carnegie Mellon University"),
        new Member("Харпер Скотт",28,CrewProfession.Engineer,"Хьюстон, Техас","Rice University"),new Member("Джулиан Форд",47,CrewProfession.Engineer,"Пасадина, Калифорния","Caltech"),
        new Member("Амира Джексон",41,CrewProfession.Scientist,"Бостон, Массачусетс","MIT"),new Member("Лео Нгуен",36,CrewProfession.Scientist,"Денвер, Колорадо","University of Colorado Boulder"),
        new Member("Ханна Коул",30,CrewProfession.Scientist,"Майами, Флорида","University of Miami"),new Member("Габриэль Сильва",43,CrewProfession.Scientist,"Сиэтл, Вашингтон","University of Washington"),
        new Member("Зои Паркер",34,CrewProfession.Scientist,"Атланта, Джорджия","Georgia Tech"),new Member("Калеб Янг",49,CrewProfession.Scientist,"Остин, Техас","University of Texas at Austin"),
        new Member("Грейс Фостер",37,CrewProfession.Engineer,"Мэдисон, Висконсин","University of Wisconsin–Madison"),
        new Member("Дэниел Хейс",38,CrewProfession.Engineer,"Тусон, Аризона","University of Arizona"),
        new Member("Эмма Брукс",39,CrewProfession.Engineer,"Анн-Арбор, Мичиган","University of Michigan"),
        new Member("Исаак Рид",40,CrewProfession.Engineer,"Питтсбург, Пенсильвания","Carnegie Mellon University"),
        new Member("Лили Норт",41,CrewProfession.Engineer,"Хьюстон, Техас","Rice University"),
        new Member("Элиот Белл",42,CrewProfession.Engineer,"Пасадина, Калифорния","Caltech"),
        new Member("Элис Уэллс",43,CrewProfession.Engineer,"Бостон, Массачусетс","MIT"),
        new Member("Дилан Мур",44,CrewProfession.Engineer,"Денвер, Колорадо","University of Colorado Boulder"),
        new Member("Айви Фостер",45,CrewProfession.Scientist,"Майами, Флорида","University of Miami"),
        new Member("Эван Хейс",46,CrewProfession.Scientist,"Сиэтл, Вашингтон","University of Washington"),
        new Member("Сара Брукс",32,CrewProfession.Scientist,"Атланта, Джорджия","Georgia Tech"),
        new Member("Итан Рид",33,CrewProfession.Scientist,"Остин, Техас","University of Texas at Austin"),
        new Member("Клэр Норт",34,CrewProfession.Scientist,"Мэдисон, Висконсин","University of Wisconsin–Madison"),
        new Member("Оуэн Белл",35,CrewProfession.Scientist,"Тусон, Аризона","University of Arizona"),
        new Member("Лина Уэллс",36,CrewProfession.Scientist,"Анн-Арбор, Мичиган","University of Michigan"),
        new Member("Адам Мур",37,CrewProfession.Scientist,"Питтсбург, Пенсильвания","Carnegie Mellon University"),
        new Member("Морган Фостер",38,CrewProfession.Dispatcher,"Хьюстон, Техас","Rice University"),
        new Member("Райан Хейс",39,CrewProfession.Dispatcher,"Пасадина, Калифорния","Caltech"),
        new Member("Скай Брукс",40,CrewProfession.Dispatcher,"Бостон, Массачусетс","MIT"),
        new Member("Логан Рид",41,CrewProfession.Dispatcher,"Денвер, Колорадо","University of Colorado Boulder"),
        new Member("Джулия Коул",41,CrewProfession.Engineer,"Норфолк, Виргиния","Virginia Tech"),
        new Member("Адриан Кларк",36,CrewProfession.Engineer,"Колумбус, Огайо","Ohio State University"),
        new Member("Сэмюэл Райт",43,CrewProfession.Engineer,"Роли, Северная Каролина","North Carolina State University"),
        new Member("Рейчел Стоун",39,CrewProfession.Engineer,"Вест-Лафейетт, Индиана","Purdue University"),
        new Member("Клэр Грант",35,CrewProfession.Engineer,"Ноксвилл, Теннесси","University of Tennessee"),
        new Member("Нейтан Росс",38,CrewProfession.Engineer,"Беркли, Калифорния","University of California, Berkeley")
    };
}
