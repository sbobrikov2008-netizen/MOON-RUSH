using UnityEngine;

internal enum ExpeditionObject { Crew, Astronaut, Rover, Rocket, Arrival, Wreck }

internal readonly struct ExpeditionSelection
{
    internal readonly ExpeditionObject Kind;
    internal readonly int Index;
    internal readonly Transform Root;
    internal readonly LunarDelivery.Passenger Passenger;

    internal ExpeditionSelection(ExpeditionObject kind, int index, Transform root,LunarDelivery.Passenger passenger=null)
    {
        Kind = kind;
        Index = index;
        Root = root;
        Passenger = passenger;
    }

    internal bool Active => Root != null && Root.gameObject.activeInHierarchy;
}

internal static class ExpeditionDossier
{
    internal sealed class Person
    {
        internal readonly string Name, Details;

        internal Person(string name,int age,string home,string university,CrewProfession profession)
        {
            Name=name;
            Details=$"{age} лет · США\nРодной город: {home}\nОбразование: {university}\n"+
                $"{ColonyPersonnel.RoleName(profession)}\n{ColonyPersonnel.Duties(profession)}";
        }
    }

    internal static readonly Person[] Crew =
    {
        new Person("Роуэн Хьюз",37,"Дейтон, Огайо","Ohio State University",CrewProfession.Scientist),
        new Person("Хелен Прайс",32,"Портленд, Орегон","Oregon State University",CrewProfession.Engineer),
        new Person("Тейлор Уолш",41,"Сан-Диего, Калифорния","University of California San Diego",CrewProfession.Dispatcher)
    };
    internal static readonly Person[] Astronauts =
    {
        new Person("Джордан Рейес",35,"Санта-Фе, Нью-Мексико","University of New Mexico",CrewProfession.Scientist),
        new Person("Джессика Ли",39,"Даллас, Техас","University of Texas at Austin",CrewProfession.Engineer),
        new Person("Фрэнсис Кинг",33,"Рино, Невада","University of Nevada, Reno",CrewProfession.Scientist)
    };

    internal static string Title(ExpeditionSelection selection)
    {
        switch (selection.Kind)
        {
            case ExpeditionObject.Arrival: return selection.Passenger.Name;
            case ExpeditionObject.Crew: return Crew[selection.Index].Name;
            case ExpeditionObject.Astronaut: return Astronauts[selection.Index].Name;
            case ExpeditionObject.Rover: return $"VIPER-{selection.Index+1:00}";
            default: return "Starship";
        }
    }

    internal static string Description(ExpeditionSelection selection)
    {
        switch (selection.Kind)
        {
            case ExpeditionObject.Arrival:
                var passenger=selection.Passenger;
                return $"Профессия: {passenger.Role}\nРейс: {passenger.Flight}\nМесто на борту: {passenger.Seat}\nЗадача: развёртывание лунной базы";
            case ExpeditionObject.Crew: return Crew[selection.Index].Details;
            case ExpeditionObject.Astronaut: return Astronauts[selection.Index].Details;
            case ExpeditionObject.Rover:
                return "Исследовательский луноход VIPER · 4 колеса";
            default:
                return "Модель: СЛ-3\nРейс: ЗЛ-001\nТип: многоразовый грузовой космический аппарат\n" +
                    "Отправление: Земля\nНазначение: Луна\n\nМиссия: снабжение лунной базы. Корабль выполняет управляемое торможение " +
                    "и садится вертикально на выдвижные опоры.\n\nГруз\n• Строительные материалы\n• Научное оборудование" +
                    "\n• Запасные детали\n• Продовольствие\n• Оборудование жизнеобеспечения";
        }
    }
}
