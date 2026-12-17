using Terrace.Core;

namespace Terrace.Application;

/// <summary>Verified toponym variants. Aliases affect lookup only. The internal
/// routing zone does not attest citizenship or diplomatic recognition.</summary>
public static class CircuitNames
{
    private static readonly Dictionary<CityId,string> Search=new()
    {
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
