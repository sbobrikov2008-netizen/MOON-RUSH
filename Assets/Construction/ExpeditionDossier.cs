using UnityEngine;

internal enum ExpeditionObject { Crew, Astronaut, Rover, Rocket, Arrival }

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

        internal Person(string name, int age, string country, string profession, string specialty, string role,
            int experience, string biography, string duties, string goal)
        {
            Name = name;
            Details = $"Возраст: {age}\nСтрана: {country}\nПрофессия: {profession}\nСпециализация: {specialty}\n" +
                $"Должность: {role}\nОпыт работы: {experience} лет\n\n{biography}\n\nОбязанности: {duties}\nЦель экспедиции: {goal}";
        }
    }

    internal static readonly Person[] Crew =
    {
        new Person("Амина Халиль", 37, "Египет", "Геохимик", "Анализ минералов", "Руководитель лаборатории", 13,
            "Разрабатывала методы анализа пород в полевых лабораториях.", "Проверка проб и картирование месторождений.", "Определить состав реголита вокруг базы."),
        new Person("Наоми Сато", 32, "Япония", "Биолог", "Гидропоника", "Оператор теплицы", 9,
            "Выращивала пищевые культуры на изолированных исследовательских станциях.", "Контроль растений и питательных растворов.", "Подобрать устойчивые культуры для колонии."),
        new Person("Лукас Вебер", 41, "Германия", "Инженер", "Герметичные системы", "Техник модуля", 16,
            "Обслуживал установки жизнеобеспечения во время длительных полевых экспедиций.", "Осмотр переходов и жилых помещений.", "Составить регламент обслуживания базы.")
    };
    internal static readonly Person[] Astronauts =
    {
        new Person("София Рейес", 35, "Чили", "Геолог", "Полевое пробоотборное оборудование", "Начальник разведки", 12,
            "Проводила съёмку вулканических районов и руководила отбором пород.", "Сбор проб и обследование кратеров.", "Сравнить образцы из долины и кратеров."),
        new Person("Александр Ким", 39, "Казахстан", "Инженер", "Дистанционная диагностика", "Инженер внешних работ", 14,
            "Занимался диагностикой автономного промышленного оборудования.", "Осмотр внешних установок и полевые замеры.", "Оценить износ оборудования от лунной пыли."),
        new Person("Майя Оконкво", 33, "Нигерия", "Планетолог", "Лунная геоморфология", "Специалист по съёмке поверхности", 10,
            "Сопоставляла спутниковые карты с результатами наземных обследований.", "Разведка маршрутов и сбор контрольных образцов.", "Уточнить карту районов вокруг базы.")
    };

    internal static string Title(ExpeditionSelection selection)
    {
        switch (selection.Kind)
        {
            case ExpeditionObject.Arrival: return selection.Passenger.Name;
            case ExpeditionObject.Crew: return Crew[selection.Index].Name;
            case ExpeditionObject.Astronaut: return Astronauts[selection.Index].Name;
            case ExpeditionObject.Rover: return selection.Index == 0 ? "Пионер-01" : "Горизонт-02";
            default: return "Селена";
        }
    }

    internal static string Description(ExpeditionSelection selection)
    {
        switch (selection.Kind)
        {
            case ExpeditionObject.Arrival:
                var passenger=selection.Passenger;
                return $"Специальность: {passenger.Role}\nРейс: {passenger.Flight}\nМесто на борту: {passenger.Seat}\nЗадача: развёртывание лунной базы";
            case ExpeditionObject.Crew: return Crew[selection.Index].Details;
            case ExpeditionObject.Astronaut: return Astronauts[selection.Index].Details;
            case ExpeditionObject.Rover:
                return $"Модель: ЛР-8\nСерийный номер: ЛР8-{selection.Index + 1:000}\nТип: автономный исследовательский луноход\n\n" +
                    "Исследует поверхность, отбирает образцы и осматривает оборудование. Независимая подвеска сохраняет контакт колёс с неровным грунтом. " +
                    "Передний гидравлический манипулятор с двухпальцевым захватом поднимает камни, а камеры контролируют рабочую зону.\n\nХодовая часть: 8 колёс";
            default:
                return "Модель: СЛ-3\nРейс: ЗЛ-001\nТип: многоразовый грузовой космический аппарат\n" +
                    "Отправление: Земля\nНазначение: Луна\n\nМиссия: снабжение лунной базы. Корабль выполняет управляемое торможение " +
                    "и садится вертикально на выдвижные опоры.\n\nГруз\n• Строительные материалы\n• Научное оборудование" +
                    "\n• Запасные детали\n• Продовольствие\n• Оборудование жизнеобеспечения";
        }
    }
}
