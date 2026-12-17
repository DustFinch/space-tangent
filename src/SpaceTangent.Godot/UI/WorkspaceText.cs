// SPDX-License-Identifier: GPL-2.0-or-later
using Godot;
using System.Globalization;
using SpaceTangent.Application;
using SpaceTangent.Core.World;
using SpaceTangent.Core.Observing;

namespace SpaceTangent.Godot.UI;

internal static class WorkspaceText
{
    internal static readonly bool Russian = TranslationServer.GetLocale().Split('_', '-')[0] == "ru";

    internal static string Choose(string english, string russian) => Russian ? russian : english;

    // Text fields allow either decimal mark. File formats and command-line options remain invariant.
    internal static bool TryNumber(string text, out double value) =>
        double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && double.IsFinite(value);

    internal static string Pilot(ShipPilot pilot) => pilot switch
    {
        ShipPilot.Manual => Choose("Manual", "ручное управление"),
        ShipPilot.Approach => Choose("Approach", "сближение"),
        ShipPilot.Orbit => Choose("Orbit", "орбита"),
        _ => pilot.ToString()
    };

    internal static string Event(ObservationCaption? caption, string fallback)
    {
        if (!Russian || caption is not { } item) return fallback;
        string eclipse = item.Eclipse switch
        {
            EclipseClass.Total => "Полное",
            EclipseClass.Annular => "Кольцеобразное",
            EclipseClass.Penumbral => "Полутеневое",
            _ => "Частное"
        };
        return item.Kind switch
        {
            ObservationKind.NewMoon => "Новолуние",
            ObservationKind.FirstQuarter => "Первая четверть",
            ObservationKind.FullMoon => "Полнолуние",
            ObservationKind.LastQuarter => "Последняя четверть",
            ObservationKind.Opposition => $"Противостояние · {item.Name}",
            ObservationKind.Elongation => $"Наибольшая элонгация · {item.Name} · {item.Degrees:F2}°",
            ObservationKind.Season => item.Degrees switch
            {
                0 => "Мартовское равноденствие", 90 => "Июньское солнцестояние",
                180 => "Сентябрьское равноденствие", _ => "Декабрьское солнцестояние"
            },
            ObservationKind.Approach => $"Сближение · {item.Name} / {item.Other ?? "цель"} · {item.Degrees:F3}°",
            ObservationKind.SolarEclipse => $"{eclipse} солнечное затмение" + (item.Local ? " · в месте наблюдения" : ""),
            ObservationKind.LunarEclipse => $"{eclipse} лунное затмение" + (item.Local ? " · Луна над горизонтом" : ""),
            ObservationKind.Shadow => $"Тень спутника {item.Name} на Юпитере · сферическая модель",
            ObservationKind.MeteorPeak => $"Максимум потока {item.Name} · только дата",
            ObservationKind.Flare => $"{item.Name} вспышка · блеск {item.Magnitude:F1} · высота {item.Degrees:F1}°",
            ObservationKind.Pass => $"Пролёт {item.Name} · максимальная высота {item.Degrees:F1}°",
            ObservationKind.Conjunction => $"Соединение {item.Name} и {item.Other} · расстояние {item.Degrees:F3}°",
            _ => fallback
        };
    }

    internal static string ObjectName(CatalogueObject item) => DemoWorlds.Find(item.Id) is null
        ? item.Name : item.Name + Choose(" · Fictional", " · Вымышленный мир");

    internal static string ObjectKind(CatalogueKind kind) => kind switch
    {
        CatalogueKind.Star => Choose("STAR", "ЗВЕЗДА"),
        CatalogueKind.Planet => Choose("PLANET", "ПЛАНЕТА"),
        CatalogueKind.Moon => Choose("MOON", "СПУТНИК"),
        CatalogueKind.Spacecraft => Choose("SPACECRAFT", "КОСМИЧЕСКИЙ АППАРАТ"),
        CatalogueKind.DwarfPlanet => Choose("DWARF PLANET", "КАРЛИКОВАЯ ПЛАНЕТА"),
        CatalogueKind.Asteroid => Choose("ASTEROID", "АСТЕРОИД"),
        CatalogueKind.Comet => Choose("COMET", "КОМЕТА"),
        CatalogueKind.Galaxy => Choose("GALAXY", "ГАЛАКТИКА"),
        CatalogueKind.Nebula => Choose("NEBULA", "ТУМАННОСТЬ"),
        CatalogueKind.Cluster => Choose("CLUSTER", "СКОПЛЕНИЕ"),
        CatalogueKind.SurfaceLocation => Choose("SURFACE LOCATION", "НА ПОВЕРХНОСТИ"),
        CatalogueKind.BlackHole => Choose("BLACK HOLE", "ЧЁРНАЯ ДЫРА"),
        _ => kind.ToString().ToUpperInvariant()
    };

    internal static (string Title, string Caption) Chapter(JourneyChapter chapter) =>
        Russian ? RussianChapter(chapter.Id) ?? (chapter.Title, chapter.Caption) : (chapter.Title, chapter.Caption);

    internal static (string Title, string Caption)? RussianChapter(string id) => id switch
    {
        "dark-sky" => ("Комета в южном небе",
            "Ясное небо возвращения 1986 года. Положение ядра определяется импортированной орбитой; форма и яркость хвоста иллюстративные."),
        "tracking" => ("Слежение за кометой",
            "Земля вращается под кометой. Слежение удерживает ядро в центре, а окружающие звёзды перемещаются."),
        "best-view" => ("Лучший вид этой ночью",
            "Пылевой и ионный хвосты направлены от Солнца. Они не просто тянутся позади кометы вдоль её орбиты."),
        "departure" => ("Меняющееся небо",
            "Поставьте просмотр на паузу, переместите ползунок времени или сравните вид из космоса. Escape останавливает просмотр, сохраняя другую камеру."),
        "nh-departure" => ("Покидая Землю",
            "Камера рядом с аппаратом после старта. Положение — из установленной траектории. Направление камеры иллюстративное, а не восстановленная ориентация аппарата."),
        "nh-cruise" => ("Через внутреннюю систему",
            "До Юпитера проходит больше года. Секунды просмотра и физическое время UTC — разные часы."),
        "nh-jupiter-approach" => ("Приближение к Юпитеру",
            "Просмотр замедляется перед гравитационным манёвром. Настоящий пролёт проходит более чем в двух миллионах километров от Юпитера."),
        "nh-jupiter" => ("Гравитационный манёвр у Юпитера",
            "28 февраля 2007 года: Юпитер изгибает траекторию и увеличивает скорость удаления аппарата от Солнца. Размер планеты физический."),
        "nh-jupiter-departure" => ("Юпитер остаётся позади",
            "Посмотрите назад на удаляющийся Юпитер. Аппарат следует реконструированной траектории."),
        "nh-outer-cruise" => ("Восемь лет к Плутону",
            "Долгий перелёт сжат во времени. Это настоящая траектория, а не прямая линия между планетами."),
        "nh-pluto-approach" => ("Приближение к Плутону",
            "Камера поворачивается к Плутону, просмотр замедляется. Отдельные данные центра Плутона позволяют не спутать его с барицентром системы."),
        "nh-pluto-inbound" => ("Последние часы",
            "Плутон превращается из далёкой точки в целый мир. Поле зрения меняется, сохраняя физический размер планеты."),
        "nh-pluto" => ("Пролёт Плутона",
            "14 июля 2015 года: около 12 500 километров над поверхностью Плутона. Поставьте на паузу или перемотайте назад."),
        "nh-pluto-outbound" => ("За Плутоном",
            "Вид назад с удаляющегося аппарата. Направление камеры иллюстративное, траектория — из данных."),
        "nh-end" => ("В пояс Койпера",
            "Первый пролёт Плутона завершён. Остановитесь здесь, начните заново или сравните общий вид Солнечной системы."),
        "lg-solar" => ("Окрестности Солнца",
            "Начните иллюстративный полёт из Солнечной системы. Физические часы остановлены; расстояния следуют установленной системе пространственных координат."),
        "lg-stars" => ("Ближайшие звёзды",
            "На расстоянии нескольких световых лет звёздное поле меняется из-за параллакса. Камера летит быстрее света: это не моделирование космического аппарата."),
        "lg-disk" => ("Внутри Млечного Пути",
            "Сотни парсеков открывают новый вид на диск и пылевые полосы. Крупномасштабная структура звёзд и пыли иллюстративная."),
        "lg-outside" => ("За пределами Млечного Пути",
            "Посмотрите назад на диск, спиральную структуру и центральную перемычку Галактики. Ближайшие звёзды остались позади."),
        "lg-halo" => ("Галактическое гало",
            "Млечный Путь целиком помещается в поле зрения. Соседние облака и далёкие галактики сохраняют каталожный масштаб."),
        "lg-group" => ("Местная группа",
            "Широкая дуга полёта позволяет увидеть Млечный Путь и Андромеду вместе. Их разделяют миллионы световых лет. Это полёт камеры, а не космологическая эволюция."),
        "lg-andromeda" => ("Приближение к Андромеде",
            "Подлёт к тому же трёхмерному объёму Андромеды, что используется каталогом неба. Наклонный диск, яркое ядро и пылевое кольцо приобретают глубину при смене ракурса."),
        "lg-arrival" => ("В диске Андромеды",
            "Камера внутри внешнего объёма галактики, рядом со звёздным диском. Поставьте на паузу, осмотритесь или вернитесь к предыдущей главе. Дата симуляции не изменилась."),
        "ev-present" => ("Солнечная система сегодня",
            "Размеры планет и скорость движения увеличены для наглядности. Дата и камера основного вида сохраняются."),
        "ev-one" => ("Через миллиард лет",
            "Солнце постепенно меняется. Выберите «Земля и Луна», чтобы увидеть, как в этой модели отдаляется Луна."),
        "ev-three" => ("Земля и Луна меняются",
            "Расстояние до Луны растёт с замедлением. Модель упрощена и не рассчитывает приливы и климат."),
        "ev-subgiant" => ("Солнце становится субгигантом",
            "Солнце расширяется и остывает. Возраст, радиус и положение планет на орбитах показаны приближённо."),
        "ev-giant" => ("Рост красного гиганта",
            "Фотосфера достигает планетных масштабов. В этой модели Солнце теряет массу, а орбиты уцелевших планет расширяются."),
        "ev-peak" => ("Судьба внутренних планет",
            "В этом варианте Солнце поглощает Землю. Её реальная судьба зависит от приливов и потери массы звездой."),
        "ev-dwarf" => ("Белый карлик",
            "Солнце сбросило оболочку. Осталось маленькое горячее ядро, а внешние планеты движутся по более широким орбитам."),
        "ev-end" => ("Остывающий остаток",
            "Белый карлик остывает. Нажмите «Стоп», чтобы вернуться к прежней камере и дате. Этот далёкий век показан по условной модели."),
        "pn-front" => ("Светящаяся оболочка звезды",
            "Положение и размер взяты из каталога. Цвет газа, форма облака и яркость остатка звезды показаны условно."),
        "pn-side" => ("Вид сбоку",
            "Сбоку видны слои газовой оболочки и полость внутри неё. Сравните этот ракурс с начальным."),
        "pn-back" => ("Вокруг облака",
            "Красные края и бирюзовое свечение обозначают слои водорода и кислорода. Форма отдельных сгустков создана процедурно."),
        "pn-enter" => ("Сквозь оболочку",
            "Камера пересекает внешний край. Взгляните на свет звёзд сквозь газ, который одновременно светится и поглощает свет."),
        "pn-inside" => ("Внутри туманности",
            "Теперь между нами и звёздами меньше газа. Яркая точка в центре обозначает горячий остаток звезды, увеличенный для наглядности."),
        "pn-leave" => ("Выход из облака",
            "С этой стороны газ ложится на другой участок неба. Остановите показ и переместите ползунок, чтобы сравнить виды."),
        "pn-end" => ("С обратной стороны",
            "Время наблюдения осталось прежним. Можно исследовать облако самостоятельно, выбрать другую туманность или начать сначала."),
        "bh-approach" => ("Подлёт к чёрной дыре",
            "Масса и расстояние взяты из каталога. Камера летит по заданному пути при фиксированной дате. Масштаб дан в радиусах Шварцшильда."),
        "bh-disk" => ("Над аккреционным диском",
            "В физической модели задан темп падения вещества. В иллюстрации цвет, корона и джеты помогают различить структуру диска."),
        "bh-ring" => ("Световое кольцо",
            "Искривление света открывает дальнюю сторону диска. Тень выглядит больше горизонта событий. На паузе сравните режимы излучения."),
        "bh-close" => ("Близкий пролёт",
            "Камера остаётся как минимум в восьми радиусах Шварцшильда от центра. Приливные силы, излучение и тяга корабля здесь не учитываются."),
        "bh-polar" => ("Вид сверху",
            "Над диском видны горячая корона и два джета. В иллюстрации их цвета условны, а при неизвестном наклоне диска выбран примерный ракурс."),
        "bh-far-side" => ("За чёрной дырой",
            "Сравните вещество, движущееся к нам и от нас. Ось диска остаётся фиксированной. Вращение чёрной дыры учитывается по данным каталога."),
        "bh-end" => ("Снова общий план",
            "Остановитесь здесь, вернитесь к предыдущей главе или выберите другую чёрную дыру. Настройки излучения хранятся отдельно для каждого вида."),
        _ => null
    };

    internal static string JourneyError(string message)
    {
        if (!Russian) return message;
        const string suffix = " in the planet data directory for a correctly centred flyby.";
        if (message.StartsWith("Install ", StringComparison.Ordinal) && message.EndsWith(suffix, StringComparison.Ordinal))
            return $"Для точного пролёта установите {message[8..^suffix.Length]} в каталог данных планет.";
        return message switch
        {
            "The compact object is absent from the catalogue." => "В каталоге нет выбранной чёрной дыры.",
            "The compact object's spatial state is unavailable." => "Не удалось определить положение чёрной дыры.",
            "This date is outside the installed ephemeris coverage." => "Дата за пределами установленных эфемерид.",
            "Install an original Halley comet catalogue to start this journey." => "Установите каталог с орбитой кометы Галлея.",
            "The imported comet is not above 15° in a dark sky at this site on this UTC date. Try 8 April 1986 at Siding Spring or La Silla." => "На этой площадке в выбранную ночь комета не поднимается выше 15° на тёмном небе. Попробуйте 8 апреля 1986 года в Сайдинг-Спринг или Ла-Силье.",
            "The dark-sky interval is too short for this journey. Try another date or site." => "Период темноты слишком короткий. Выберите другую дату или площадку.",
            "The imported comet has no state at this time." => "Для этого момента нет данных о комете.",
            "The comet direction is unavailable." => "Не удалось определить направление на комету.",
            "The selected catalogue object has no supported planetary-nebula profile." => "Для выбранной туманности нет модели.",
            "Install the New Horizons reconstructed SPICE catalogue to start this journey." => "Установите каталог SPICE с восстановленной траекторией New Horizons.",
            "The installed ephemeris does not cover this mission interval." => "Эфемериды не охватывают этот этап полёта.",
            "The imported trajectory or encounter body has no state at this time. Install the complete reconstructed mission data." => "Нет данных о положении аппарата или цели. Установите полный комплект данных миссии.",
            "The mission camera would be inside the encounter body." => "В этой точке камера оказалась бы внутри небесного тела.",
            "An encounter body is unavailable during the camera turn." => "Во время поворота камеры нет данных о цели.",
            _ => message
        };
    }

    internal static string PlanetName(string name) => Russian ? name switch
    {
        "Mercury" => "Меркурий", "Venus" => "Венера", "Earth" => "Земля", "Mars" => "Марс",
        "Jupiter" => "Юпитер", "Saturn" => "Сатурн", "Uranus" => "Уран", "Neptune" => "Нептун",
        _ => name
    } : name;
}
