using Terrace.Core;

namespace Terrace.Application;

/// <summary>Verified toponym variants. Aliases affect lookup only. The internal
/// routing zone does not attest citizenship or diplomatic recognition.</summary>
public static class CircuitNames
{
    private static readonly Dictionary<CityId,string> Search=new()
    {
        [Key(16,1)]="Casa الدار البيضاء Каса-Бланка Dar El Beida",
        [Key(16,2)]="أكادير Agadir",
        [Key(16,3)]="الرباط Rabat",
        [Key(16,4)]="Fès Fez فاس",
        [Key(16,5)]="Marrakech مراكش",
        [Key(16,6)]="Tanger Tánger طنجة",
        [Key(16,7)]="Meknès مكناس",
        [Key(16,8)]="وجدة",
        [Key(16,9)]="Kénitra القنيطرة",
        [Key(16,10)]="Tetouan تطوان",
        [Key(16,11)]="Sale سلا",
        [Key(16,28)]="Al Hoceima الحسيمة",
        [Key(15,1)]="Sao Paulo Sampa Сан Паулу",
        [Key(15,2)]="Porto Alegre POA Порту Алегри",
        [Key(15,3)]="Salvador Bahia Салвадор Баия",
        [Key(15,4)]="Rio de Janeiro RJ Рио де Жанейро",
        [Key(15,5)]="Belo Horizonte BH Белу Оризонти",
        [Key(15,10)]="Belem Pará Белем",
        [Key(15,26)]="Brasilia DF Бразилиа",
        [Key(14,1)]="Haifa Hefa Хайфа חיפה حيفا",
        [Key(14,2)]="Sakhnin Sakhnīn Sakhneen סכנין سخنين",
        [Key(14,3)]="Tel Aviv Yafo תל אביב تل أبيب",
        [Key(14,4)]="Beersheba Beer Sheva Be’er Sheva באר שבע بئر السبع",
        [Key(14,7)]="Tiberias Tveria",
        [Key(14,9)]="Petah Tikva Petaẖ Tiqva Petach Tikva",
        [Key(14,12)]="Acre Akko Akka עכו عكا",
        [Key(14,13)]="Nazareth Nazaret נצרת الناصرة",
        [Key(14,14)]="Umm al-Fahm Umm el Faḥm أم الفحم",
        [Key(14,15)]="Rishon LeZion Rishon LeTsiyyon",
        [Key(14,18)]="Raanana Ra’anana",
        [Key(14,19)]="Kafr Qasim Kafr Qāsim",
        [Key(13,1)]="Torino",
        [Key(13,2)]="Firenze",
        [Key(13,3)]="Milano",
        [Key(13,4)]="Roma",
        [Key(13,5)]="Genova",
        [Key(13,6)]="Napoli",
        [Key(13,17)]="Livorno Leghorn",
        [Key(13,20)]="Padova",
        [Key(13,32)]="Bolzano Bozen",
        [Key(12,1)]="Львів Lviv Lwow",
        [Key(12,2)]="Київ Kiev",
        [Key(12,3)]="Ужгород Ungvár",
        [Key(12,4)]="Чернівці Cernăuți",
        [Key(12,5)]="Івано-Франківськ",
        [Key(12,6)]="Тернопіль",
        [Key(12,7)]="Рівне Rovno",
        [Key(12,8)]="Луцьк",
        [Key(12,9)]="Вінниця Vinnytsia",
        [Key(12,10)]="Житомир",
        [Key(12,11)]="Хмельницький",
        [Key(12,12)]="Черкаси",
        [Key(12,13)]="Полтава",
        [Key(12,14)]="Мукачево Mukacheve",
        [Key(12,15)]="Дрогобич",
        [Key(12,16)]="Стрий",
        [Key(12,17)]="Коломия",
        [Key(12,18)]="Ковель",
        [Key(12,19)]="Дубно",
        [Key(12,20)]="Бердичів",
        [Key(12,21)]="Біла Церква",
        [Key(12,22)]="Бровари",
        [Key(12,23)]="Фастів",
        [Key(12,24)]="Умань",
        [Key(12,25)]="Кропивницький",
        [Key(12,26)]="Кременчук",
        [Key(12,27)]="Хуст",
        [Key(12,28)]="Калуш",
        [Key(12,29)]="Самбір",
        [Key(11,1)]="Amed Diyarbekir Diyarbakir Амед Диярбекир",
        [Key(11,2)]="Trebizond Трапезунд",
        [Key(11,3)]="İstanbul Istanbul Стамбул",
        [Key(11,5)]="Izmir İzmir Smyrna Смирна",
        [Key(11,15)]="Wan Ван",
        [Key(11,33)]="Urfa Sanliurfa Урфа",
        [Key(10,1)]="Lefkosia Lefkoşa Λευκωσία Никосия Лефкосия Лефкоша",
        [Key(10,2)]="Lemesos Lemessus Λεμεσός Лимассол",
        [Key(10,3)]="Larnaka Λάρνακα",
        [Key(10,4)]="Pafos Baf Πάφος",
        [Key(10,14)]="Pyla Pile Πύλα",
        [Key(8,1)]="Prishtinë Prishtina Priština Приштина",
        [Key(8,3)]="Gnjilane Gjilani Гњилане",
        [Key(8,4)]="Peja Peć Пећ",
        [Key(9,1)]="Tiranë",
        [Key(9,2)]="Shkodra Shkoder Skadar Скадар"
    };
    private static CityId Key(int code,int city) => new(Guid.Parse($"72000000-0000-0008-{code:x4}-{city:x12}"));
    public static string OtherNames(CityId city) => Search.GetValueOrDefault(city,"");
    public static string Context(Guid association,bool ru)
    {
        if(association==new Guid("76000000-0000-0008-0010-000000000001"))
            return ru ? "Zellij · вымышленная лига. 30 туров, затем стыки. При равной сумме важны голы в гостях."
                : "Zellij · fictional league. 30 rounds, then play-offs. Away goals break aggregate ties.";
        if(association==new Guid("76000000-0000-0008-000f-000000000001"))
            return ru ? "Várzea · вымышленная лига. 19 туров в 2026 году, затем 38. При равенстве очков важны победы."
                : "Várzea · fictional league. 19 rounds in 2026, then 38. Wins break points ties.";
        if(association==new Guid("76000000-0000-0008-000e-000000000001"))
            return ru ? "Carmel · вымышленная лига. Разделение на группы после 26 туров в A и 30 в B."
                : "Carmel · fictional league. Groups form after 26 rounds in A and 30 in B.";
        if(association==new Guid("76000000-0000-0008-000d-000000000001"))
            return ru ? "Filigrana · вымышленная лига. В дивизионе B при равенстве очков важны личные встречи."
                : "Filigrana · fictional league. Head-to-head results come first for level teams in division B.";
        if(association==new Guid("76000000-0000-0008-000c-000000000001"))
            return ru ? "Vatra · вымышленная лига. Клуб из Донецка играет во Львове. Поездки рассчитаны от места встреч."
                : "Vatra · fictional league. A Donetsk club plays in Lviv. Trips start from the meeting town.";
        if(association==new Guid("76000000-0000-0008-000b-000000000001"))
            return ru ? "Turna · вымышленная лига. Два дивизиона, две прямые путёвки и одна через плей-офф."
                : "Turna · fictional league. Two divisions, two automatic promotions and one through the playoffs.";
        if(association==new Guid("76000000-0000-0008-000a-000000000001"))
            return ru ? "Mesaoria · вымышленная лига. Маршруты условные, без моделирования пересечений буферной зоны."
                : "Mesaoria · fictional league. Travel estimates omit buffer-zone crossings.";
        if(association==new Guid("76000000-0000-0008-0008-000000000001"))
            return ru ? "Футбол · FFK, в УЕФА с 2016 года. Название на карте не выражает позицию о признании."
                : "Football · FFK joined UEFA in 2016. The map takes no position on recognition.";
        if(association==new Guid("76000000-0000-0008-0009-000000000001"))
            return ru ? "Футбол · FSHF. Вымышленные клубы и жеребьёвка." : "Football · FSHF. Fictional clubs and draw.";
        if(association==new Guid("76000000-0000-0008-0001-000000000001"))
            return ru ? "Футбол · FSS. Вымышленные клубы и жеребьёвка." : "Football · FSS. Fictional clubs and draw.";
        return "";
    }
}
