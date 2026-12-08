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

internal sealed class ColonyPersonnel
{
    internal sealed class Member
    {
        internal readonly string Name;
        internal readonly int Age;
        internal readonly string Home, University;
        internal string Profile=>$"{Age} лет · США\nРодной город: {Home}\nОбразование: {University}\n{Role}";
        internal double Arrival=-1, BodyUntil=-1;
        internal string ArrivalFlight;
        internal bool InFlight, Lost;
        internal string DeathDate, DeathFlight, DeathCause;
        internal readonly double[] Supplies=new double[3];
        internal readonly double[] DaysWithoutSupply=new double[3];

        internal bool RecordDeath(string cause,string flight=null)
        {
            if(Lost) return false;
            Lost=true;
            InFlight=false;
            Assignment=null;
            Workplace=null;
            Worksite=null;
            DeathDate=DateTime.UtcNow.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            DeathFlight=flight;
            DeathCause=cause;
            return true;
        }
        internal string Assignment;
        internal BuildingKind? Workplace;
        internal BuildingInstance Worksite;
        internal Member(string name,int age,string home,string university)
        { Name=name; Age=age; Home=home; University=university; }
        internal bool Available=>Arrival<0 && !InFlight && !Lost;
        internal string Role=>"Работник станции";
    }

    internal readonly Member[] Members=
    {
        new Member("Эвелин Брукс",38,"Хьюстон, Техас","Rice University"),new Member("Ной Беннетт",34,"Пасадина, Калифорния","Caltech"),
        new Member("Майя Чен",42,"Бостон, Массачусетс","MIT"),new Member("Лиам Картер",31,"Денвер, Колорадо","University of Colorado Boulder"),
        new Member("София Ривера",37,"Майами, Флорида","University of Miami"),new Member("Итан Уорд",46,"Сиэтл, Вашингтон","University of Washington"),
        new Member("Ава Морган",33,"Атланта, Джорджия","Georgia Tech"),new Member("Лукас Рид",40,"Остин, Техас","University of Texas at Austin"),
        new Member("Мила Патель",35,"Мэдисон, Висконсин","University of Wisconsin–Madison"),new Member("Оливер Хейс",44,"Тусон, Аризона","University of Arizona"),
        new Member("Нора Ким",32,"Анн-Арбор, Мичиган","University of Michigan"),new Member("Элайджа Кинг",39,"Питтсбург, Пенсильвания","Carnegie Mellon University"),
        new Member("Харпер Скотт",28,"Хьюстон, Техас","Rice University"),new Member("Джулиан Форд",47,"Пасадина, Калифорния","Caltech"),
        new Member("Амира Джексон",41,"Бостон, Массачусетс","MIT"),new Member("Лео Нгуен",36,"Денвер, Колорадо","University of Colorado Boulder"),
        new Member("Ханна Коул",30,"Майами, Флорида","University of Miami"),new Member("Габриэль Сильва",43,"Сиэтл, Вашингтон","University of Washington"),
        new Member("Зои Паркер",34,"Атланта, Джорджия","Georgia Tech"),new Member("Калеб Янг",49,"Остин, Техас","University of Texas at Austin"),
        new Member("Грейс Фостер",37,"Мэдисон, Висконсин","University of Wisconsin–Madison"),
        new Member("Дэниел Хейс",38,"Тусон, Аризона","University of Arizona"),
        new Member("Эмма Брукс",39,"Анн-Арбор, Мичиган","University of Michigan"),
        new Member("Исаак Рид",40,"Питтсбург, Пенсильвания","Carnegie Mellon University"),
        new Member("Лили Норт",41,"Хьюстон, Техас","Rice University"),
        new Member("Элиот Белл",42,"Пасадина, Калифорния","Caltech"),
        new Member("Элис Уэллс",43,"Бостон, Массачусетс","MIT"),
        new Member("Дилан Мур",44,"Денвер, Колорадо","University of Colorado Boulder"),
        new Member("Айви Фостер",45,"Майами, Флорида","University of Miami"),
        new Member("Эван Хейс",46,"Сиэтл, Вашингтон","University of Washington"),
        new Member("Сара Брукс",32,"Атланта, Джорджия","Georgia Tech"),
        new Member("Итан Рид",33,"Остин, Техас","University of Texas at Austin"),
        new Member("Клэр Норт",34,"Мэдисон, Висконсин","University of Wisconsin–Madison"),
        new Member("Оуэн Белл",35,"Тусон, Аризона","University of Arizona"),
        new Member("Лина Уэллс",36,"Анн-Арбор, Мичиган","University of Michigan"),
        new Member("Адам Мур",37,"Питтсбург, Пенсильвания","Carnegie Mellon University"),
        new Member("Морган Фостер",38,"Хьюстон, Техас","Rice University"),
        new Member("Райан Хейс",39,"Пасадина, Калифорния","Caltech"),
        new Member("Скай Брукс",40,"Бостон, Массачусетс","MIT"),
        new Member("Логан Рид",41,"Денвер, Колорадо","University of Colorado Boulder"),
        new Member("Джулия Коул",41,"Норфолк, Виргиния","Virginia Tech"),
        new Member("Адриан Кларк",36,"Колумбус, Огайо","Ohio State University"),
        new Member("Сэмюэл Райт",43,"Роли, Северная Каролина","North Carolina State University"),
        new Member("Рейчел Стоун",39,"Вест-Лафейетт, Индиана","Purdue University"),
        new Member("Клэр Грант",35,"Ноксвилл, Теннесси","University of Tennessee"),
        new Member("Нейтан Росс",38,"Беркли, Калифорния","University of California, Berkeley"),
        new Member("Изабель Мендес",34,"Сан-Антонио, Техас","University of Texas at San Antonio"),
        new Member("Мэттью Харт",41,"Бойсе, Айдахо","Boise State University"),
        new Member("Наоми Бэнкс",33,"Сакраменто, Калифорния","UC Davis"),
        new Member("Кевин Лин",32,"Сан-Хосе, Калифорния","San José State University"),
        new Member("Эбигейл Блейк",45,"Портленд, Мэн","University of Maine"),
        new Member("Маркус Эллис",37,"Детройт, Мичиган","Wayne State University"),
        new Member("Эйми Накамура",36,"Гонолулу, Гавайи","University of Hawaiʻi at Mānoa"),
        new Member("Хавьер Ортега",43,"Эль-Пасо, Техас","University of Texas at El Paso"),
        new Member("Прия Шах",30,"Джерси-Сити, Нью-Джерси","Rutgers University"),
        new Member("Эрик Ларсен",49,"Фарго, Северная Дакота","North Dakota State University"),
        new Member("Камила Рохас",39,"Орландо, Флорида","University of Central Florida"),
        new Member("Джейсон Тран",35,"Сан-Диего, Калифорния","UC San Diego"),
        new Member("Джордан Прайс",31,"Балтимор, Мэриленд","Johns Hopkins University"),
        new Member("Колин Флетчер",44,"Рино, Невада","University of Nevada, Reno"),
        new Member("Алана Рид",33,"Анкоридж, Аляска","University of Alaska Anchorage")
    };
}
