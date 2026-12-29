using System;
using System.Collections.Generic;
using Godot;
using Terrace.Core;

internal static class TerracePresentation
{
    public static string TravelDuration(int minutes, bool ru)
    {
        string Local(string english,string russian) => ru ? russian : english;
        if (minutes < 60) return Local($"{minutes} min", $"{minutes} мин");
        int hours = minutes / 60, part = minutes % 60;
        return Local($"{hours} h", $"{hours} ч")
            + (part == 0 ? "" : Local($" {part} min", $" {part} мин"));
    }

    public static string StandTitle(StandPosition value, bool ru) => value switch
    {
        StandPosition.Boycotting=>ru?"Бойкот трибуны":"Stand boycott",
        StandPosition.Dormant=>ru?"Пауза в выездах и матчах":"Stand on hold",
        StandPosition.Divided=>ru?"Совет разделился":"Council divided",
        StandPosition.Recovering=>ru?"Сбор добровольцев":"Calling volunteers",
        StandPosition.DiasporaBased=>ru?"Зарубежная группа":"Diaspora group",
        StandPosition.Merged=>ru?"Группа объединилась":"Association merged",
        StandPosition.Dissolved=>ru?"Группа распущена":"Group dissolved",
        StandPosition.New=>ru?"Новая группа":"New group",
        _=>ru?"Группа на трибуне":"Back in the stand"
    };

    internal static readonly Color Graphite = TerraceDesign.Base;
    internal static readonly Color Panel = TerraceDesign.Panel;
    internal static readonly Color Hover = TerraceDesign.PanelHover;
    internal static readonly Color Text = TerraceDesign.Text;
    internal static readonly Color QuietText = TerraceDesign.Muted;
    internal static readonly Color Rule = TerraceDesign.Rule;
    internal static readonly Color Focus = TerraceDesign.Focus;
    internal static readonly Color NeutralAccent = new("AAB8C0");

    // Kit 3 field inks mark bindings and garment trims. In-frame lettering uses
    // lighter club inks below so both text and keyboard focus stay legible.
    private static readonly (string Key, string Ink)[] FieldInks =
    {
        ("red", "b54438"), ("blue", "497bb7"), ("black_white", "c3c4bd"),
        ("green", "49865b"), ("yellow", "c5a344"), ("burgundy", "92516b")
    };

    internal static void RegisterInks(Theme theme)
    {
        foreach (var (key, ink) in FieldInks)
        {
            var pigment = new Color(ink);
            theme.SetColor(key, "TerraceClub", pigment);
            theme.SetColor(key, "TerraceClubText", TerraceDesign.EnsureContrast(pigment, TerraceDesign.Panel));
        }
        TerraceDesign.RegisterStates(theme);
        theme.SetColor("information", "TerraceState", NeutralAccent);
        theme.SetColor("disabled", "TerraceState", QuietText);
    }

    // Authored palettes follow the fictional club ID through division and roster changes.
    private static readonly IReadOnlyDictionary<ClubId,(string Field,Color Label)> CircuitInks =
        new Dictionary<ClubId,(string,Color)>
    {
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000001"))] = ("blue", new Color("90C6EF")), // Nicosia Platanos
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000002"))] = ("yellow", new Color("E7B449")), // Nicosia Keras
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000003"))] = ("red", new Color("D98576")), // Limassol Kymatismos
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000004"))] = ("blue", new Color("80D1CF")), // Larnaca Alyki
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000005"))] = ("yellow", new Color("E5BC6F")), // Paphos Votsalo
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000006"))] = ("red", new Color("D87787")), // Stróvolos Argalios
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000007"))] = ("yellow", new Color("DA9654")), // Káto Polemídia Keramos
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000008"))] = ("blue", new Color("70BED8")), // Aradíppou Aera
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000009"))] = ("red", new Color("DF8390")), // Aglantziá Skala
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-00000000000a"))] = ("yellow", new Color("F2CC77")), // Paralímni Armi
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-00000000000b"))] = ("red", new Color("DE7295")), // Geroskipou Pergola
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-00000000000c"))] = ("blue", new Color("7BBED7")), // Ayia Napa Fyki
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-00000000000d"))] = ("yellow", new Color("E4B662")), // Dáli Kypello
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-00000000000e"))] = ("red", new Color("CD8981")), // Ýpsonas Metallo
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-00000000000f"))] = ("blue", new Color("70B3D5")), // Pýla Gefyra
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000010"))] = ("red", new Color("D09283")), // Kolossi Vareli
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000011"))] = ("yellow", new Color("E6BA75")), // Athíenou Lefko
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000012"))] = ("blue", new Color("89CDD8")), // Kíti Kentima
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000013"))] = ("blue", new Color("85BAD5")), // Limassol Galazia
        [new ClubId(Guid.Parse("10000000-0000-0008-000a-000000000014"))] = ("yellow", new Color("EABC63")), // Larnaca Pharos
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000001"))] = ("blue", new Color("64BAAF")), // Diyarbakır Kemer
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000002"))] = ("gold", new Color("ECBA60")), // Trabzon Yelken
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000003"))] = ("red", new Color("D98570")), // İstanbul Çark
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000004"))] = ("blue", new Color("81B7E2")), // İstanbul Yaka
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000005"))] = ("green", new Color("86B894")), // İstanbul Gürgen
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000006"))] = ("yellow", new Color("EDCA6F")), // Ankara Pusula
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000007"))] = ("blue", new Color("8FAADB")), // Ankara Köprü
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000008"))] = ("red", new Color("DF887D")), // İzmir Çapa
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000009"))] = ("blue", new Color("7CBFD0")), // İzmir Kırlangıç
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000000a"))] = ("green", new Color("8EB980")), // Bursa Mekik
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000000b"))] = ("gold", new Color("E4AB64")), // Samsun Çıpa
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000000c"))] = ("blue", new Color("89B2DE")), // Rize Damla
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000000d"))] = ("red", new Color("CF8373")), // Gaziantep Örs
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000000e"))] = ("green", new Color("85BEAB")), // Konya Daire
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000000f"))] = ("gold", new Color("E7B56A")), // Antalya Gölgelik
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000010"))] = ("blue", new Color("84A7DA")), // Kayseri Kanat
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000011"))] = ("red", new Color("DD817E")), // Eskişehir Makas
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000012"))] = ("gold", new Color("E5BC79")), // Adana Pamuk
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000013"))] = ("blue", new Color("77B4D4")), // Van Ufuk
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000014"))] = ("gold", new Color("D9AD70")), // Mardin Basamak
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000015"))] = ("red", new Color("D58286")), // Kars Kar
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000016"))] = ("blue", new Color("80ACE2")), // Sivas Vagon
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000017"))] = ("blue", new Color("8EBACB")), // Erzurum Kristal
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000018"))] = ("green", new Color("7CB38B")), // Bolu Kozalak
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000019"))] = ("gold", new Color("E7B665")), // İzmit Kıvılcım
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000001a"))] = ("red", new Color("D98C82")), // Adapazarı Jant
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000001b"))] = ("green", new Color("89AD8C")), // Denizli Desen
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000001c"))] = ("gold", new Color("DFBA74")), // Aydın Zeytin
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000001d"))] = ("blue", new Color("86B0DA")), // Balıkesir Rüzgâr
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000001e"))] = ("red", new Color("D88978")), // Elazığ Perde
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-00000000001f"))] = ("gold", new Color("DEB26D")), // Zonguldak Fener
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000020"))] = ("blue", new Color("7FA9D2")), // Mersin Sandal
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000021"))] = ("green", new Color("8AB784")), // Manisa Salkım
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000022"))] = ("red", new Color("DA847B")), // Ordu Dalga
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000023"))] = ("gold", new Color("E6BA75")), // Edirne Kemerli
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000024"))] = ("blue", new Color("84ADD6")), // Çorum Toka
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000025"))] = ("green", new Color("82B58D")), // Şanlıurfa Kuyu
        [new ClubId(Guid.Parse("10000000-0000-0008-000b-000000000026"))] = ("red", new Color("D58383")), // Batman Çember
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000001"))] = ("blue", new Color("77ACBC")), // Ліхтар Донецьк
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000002"))] = ("green", new Color("86B675")), // Львівська Брама
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000003"))] = ("blue", new Color("82BCDB")), // Київський Перевіз
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000004"))] = ("red", new Color("DA786F")), // Київ Веретено
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000005"))] = ("green", new Color("94C68C")), // Ужгородський Сад
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000006"))] = ("gold", new Color("E8B360")), // Чернівці Друк
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000007"))] = ("blue", new Color("88ADD6")), // Франківськ Струна
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000008"))] = ("blue", new Color("72B7BF")), // Тернопіль Плесо
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000009"))] = ("red", new Color("CE746C")), // Рівне Полотно
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000000a"))] = ("gold", new Color("E2B451")), // Луцьк Вежа
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000000b"))] = ("green", new Color("7BAA67")), // Вінниця Гілка
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000000c"))] = ("blue", new Color("8599C8")), // Житомир Камінь
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000000d"))] = ("yellow", new Color("ECC86A")), // Хмельницький Торг
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000000e"))] = ("red", new Color("E88670")), // Черкаси Парус
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000000f"))] = ("green", new Color("76BA91")), // Полтава Глина
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000010"))] = ("red", new Color("C87376")), // Мукачево Міст
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000011"))] = ("blue", new Color("86B2D0")), // Дрогобич Сіль
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000012"))] = ("green", new Color("86B383")), // Стрий Вагон
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000013"))] = ("gold", new Color("ECBA60")), // Київ Субота
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000014"))] = ("red", new Color("D7816B")), // Коломия Барва
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000015"))] = ("blue", new Color("70BED7")), // Ковель Розклад
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000016"))] = ("green", new Color("8EC18F")), // Дубно Скеля
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000017"))] = ("gold", new Color("CFA252")), // Бердичів Шкіра
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000018"))] = ("green", new Color("7BC1A4")), // Біла Церква Гай
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000019"))] = ("blue", new Color("88C1DD")), // Бровари Рампа
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000001a"))] = ("yellow", new Color("DAB562")), // Фастів Ключ
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000001b"))] = ("green", new Color("8AAE72")), // Умань Алея
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000001c"))] = ("red", new Color("D37276")), // Кропивницький Сцена
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000001d"))] = ("blue", new Color("78BED1")), // Кременчук Поріг
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000001e"))] = ("gold", new Color("DFAC60")), // Хуст Гончар
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-00000000001f"))] = ("yellow", new Color("D5BC5D")), // Калуш Дзвін
        [new ClubId(Guid.Parse("10000000-0000-0008-000c-000000000020"))] = ("red", new Color("C57F6B")), // Самбір Пошта
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000001"))] = ("red", new Color("AD5C66")), // Torino Telaio
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000002"))] = ("blue", new Color("AE89CC")), // Firenze Navetta
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000003"))] = ("blue", new Color("709FD0")), // Milano Anello
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000004"))] = ("red", new Color("D2795C")), // Roma Laterizio
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000005"))] = ("blue", new Color("74AFC8")), // Genova Vela
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000006"))] = ("blue", new Color("6DC7E0")), // Napoli Gradini
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000007"))] = ("red", new Color("DC756A")), // Bologna Arcata
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000008"))] = ("gold", new Color("DEBC68")), // Bergamo Gradone
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000009"))] = ("yellow", new Color("EECE6B")), // Verona Pietra
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000000a"))] = ("blue", new Color("929CDC")), // Parma Leggio
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000000b"))] = ("green", new Color("83BA87")), // Udine Ramo
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000000c"))] = ("gold", new Color("D9AA56")), // Lecce Rosone
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000000d"))] = ("red", new Color("DC6961")), // Bari Molo
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000000e"))] = ("blue", new Color("79B5D9")), // Como Tela
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000000f"))] = ("yellow", new Color("E6C965")), // Modena Ruota
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000010"))] = ("red", new Color("C16C73")), // Salerno Brezza
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000011"))] = ("gold", new Color("D3B880")), // Torino Volta
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000012"))] = ("green", new Color("7CB89D")), // Milano Tram
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000013"))] = ("green", new Color("83BD73")), // Roma Quercia
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000014"))] = ("red", new Color("D98274")), // Genova Salita
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000015"))] = ("red", new Color("C36B68")), // Livorno Darsena
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000016"))] = ("blue", new Color("7098CF")), // Pisa Argine
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000017"))] = ("blue", new Color("85BCCB")), // Brescia Pressa
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000018"))] = ("red", new Color("D37E6A")), // Padova Aula
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000019"))] = ("red", new Color("CD7070")), // Monza Ago
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000001a"))] = ("gold", new Color("E7BA79")), // Vicenza Loggia
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000001b"))] = ("red", new Color("E07B75")), // Perugia Arco
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000001c"))] = ("gold", new Color("D9AC63")), // Ravenna Tessera
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000001d"))] = ("blue", new Color("71B9D2")), // Pescara Corrente
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000001e"))] = ("blue", new Color("96B9CC")), // Ferrara Catena
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-00000000001f"))] = ("green", new Color("76BA91")), // Empoli Vetro
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000020"))] = ("green", new Color("7AAA72")), // Terni Maglio
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000021"))] = ("red", new Color("DE726B")), // Rimini Ombra
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000022"))] = ("red", new Color("C46C62")), // Foggia Spiga
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000023"))] = ("blue", new Color("77A5CE")), // Trieste Bora
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000024"))] = ("green", new Color("71B697")), // Bolzano Ponte
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000025"))] = ("gold", new Color("D5BD81")), // Siena Contrada
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000026"))] = ("green", new Color("93B97B")), // Lucca Mura
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000027"))] = ("red", new Color("C87972")), // Cosenza Valle
        [new ClubId(Guid.Parse("10000000-0000-0008-000d-000000000028"))] = ("blue", new Color("7CAAD2")), // Ancona Gru
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000001"))] = ("blue", new Color("589CCC")), // Haifa Ropewalk
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000002"))] = ("red", new Color("CE5754")), // Sakhnin Orchard
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000003"))] = ("gold", new Color("ECBB62")), // Tel Aviv Tram
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000004"))] = ("red", new Color("B24B44")), // Beersheba Wells
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000005"))] = ("yellow", new Color("DDCB62")), // Netanya Strand
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000006"))] = ("blue", new Color("5092CA")), // Ashdod Freight
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000007"))] = ("blue", new Color("649EC7")), // Tiberias Wake
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000008"))] = ("green", new Color("72AA73")), // Hadera Paper
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000009"))] = ("gold", new Color("D59454")), // Petah Tikva Grove
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000000a"))] = ("red", new Color("B9566A")), // Herzliya Dunes
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000000b"))] = ("green", new Color("69AA96")), // Ramat Gan Lamps
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000000c"))] = ("blue", new Color("6096B0")), // Akko Steps
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000000d"))] = ("green", new Color("66B388")), // Haifa Switch
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000000e"))] = ("red", new Color("DB6566")), // Tel Aviv Frames
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000000f"))] = ("blue", new Color("6F9BCD")), // Nazareth Courtyard
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000010"))] = ("red", new Color("CA7560")), // Umm al Fahm Kiln
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000011"))] = ("gold", new Color("D59A5D")), // Rishon Press
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000012"))] = ("green", new Color("6BA06A")), // Kfar Saba Field
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000013"))] = ("yellow", new Color("E1BF54")), // Afula Loop
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000014"))] = ("blue", new Color("729AD1")), // Raanana Spokes
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000015"))] = ("red", new Color("B55961")), // Kafr Qasim Hill
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000016"))] = ("green", new Color("5D9977")), // Ramla Market
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000017"))] = ("blue", new Color("6081C9")), // Lod Junction
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000018"))] = ("blue", new Color("63ABC8")), // Bat Yam Tide
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-000000000019"))] = ("green", new Color("5DA08D")), // Nahariya Stream
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000001a"))] = ("blue", new Color("598DB9")), // Ashkelon Sand
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000001b"))] = ("gold", new Color("DEA057")), // Rehovot Citrus
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000001c"))] = ("red", new Color("CA6471")), // Karmiel Rings
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000001d"))] = ("green", new Color("5DAA7E")), // Yavne Mosaic
        [new ClubId(Guid.Parse("10000000-0000-0008-000e-00000000001e"))] = ("blue", new Color("6897D4")), // Petah Tikva Valve
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000001"))] = ("blue", new Color("559BC7")), // São Paulo Linotipo
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000002"))] = ("red", new Color("C25441")), // Porto Alegre Remo Sul
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000003"))] = ("blue", new Color("48A9C6")), // Porto Alegre Travessia
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000004"))] = ("gold", new Color("D9AC52")), // Salvador Azulejo
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000005"))] = ("red", new Color("C76055")), // Rio Oficina
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000006"))] = ("blue", new Color("4D94CE")), // Rio Passarela
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000007"))] = ("gold", new Color("D4A553")), // Belo Horizonte Viaduto
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000008"))] = ("blue", new Color("63A6D7")), // Fortaleza Renda
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000009"))] = ("red", new Color("C14F57")), // Recife Ponte Alta
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000000a"))] = ("green", new Color("4E9A68")), // Curitiba Pinhal
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000000b"))] = ("blue", new Color("559AB8")), // Santos Guindaste
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000000c"))] = ("gold", new Color("DEA549")), // Belém Mercado
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000000d"))] = ("red", new Color("AD6586")), // Goiânia Violeta
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000000e"))] = ("green", new Color("629E5A")), // Campinas Trilho
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000000f"))] = ("gold", new Color("DB964E")), // Mirassol Laranja
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000010"))] = ("red", new Color("B76149")), // Bragança Cerâmica
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000011"))] = ("blue", new Color("508EB8")), // Caxias do Sul Pipa
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000012"))] = ("gold", new Color("CAA757")), // São Paulo Tear
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000013"))] = ("blue", new Color("458CAB")), // Salvador Rampa
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000014"))] = ("red", new Color("BA514C")), // Belo Horizonte Forja
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000015"))] = ("blue", new Color("519BC2")), // São Luís Sobrado
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000016"))] = ("gold", new Color("D9A954")), // Florianópolis Vela
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000017"))] = ("red", new Color("D26159")), // João Pessoa Alvorada
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000018"))] = ("green", new Color("579E78")), // Natal Dunas
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000019"))] = ("gold", new Color("D8B344")), // Cuiabá Ipê
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000001a"))] = ("blue", new Color("4487BD")), // Maceió Lagoa
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000001b"))] = ("red", new Color("CE5754")), // Aracaju Cajueiro
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000001c"))] = ("blue", new Color("478EB9")), // Anápolis Oficina
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000001d"))] = ("gold", new Color("D3A14C")), // Londrina Café
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000001e"))] = ("green", new Color("52945B")), // Ribeirão Oficina
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-00000000001f"))] = ("blue", new Color("588FB1")), // Brasília Pilotis
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000020"))] = ("red", new Color("BB5748")), // São Bernardo Prensa
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000021"))] = ("green", new Color("66975A")), // Novo Horizonte Sombra
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000022"))] = ("gold", new Color("D7AA44")), // Criciúma Galeria
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000023"))] = ("blue", new Color("4991B3")), // Ponta Grossa Vento
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000024"))] = ("red", new Color("B85152")), // Juiz de Fora Fio
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000025"))] = ("green", new Color("509966")), // Chapecó Semente
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000026"))] = ("gold", new Color("D29B39")), // Teresina Encontro
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000027"))] = ("blue", new Color("4D8EC5")), // Pelotas Açúcar
        [new ClubId(Guid.Parse("10000000-0000-0008-000f-000000000028"))] = ("red", new Color("B95764")), // Feira de Santana Barraca
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000001"))] = ("blue", new Color("55B6C7")), // Casa Bobine
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000002"))] = ("green", new Color("48B694")), // Agadir Abrid
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000003"))] = ("red", new Color("D26159")), // Rabat Navette
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000004"))] = ("red", new Color("BB4446")), // Casa Balcon
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000005"))] = ("blue", new Color("5E98B8")), // Fès Équerre
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000006"))] = ("green", new Color("8CB462")), // Marrakech Verger
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000007"))] = ("blue", new Color("619BCA")), // Tanger Traversée
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000008"))] = ("red", new Color("BC5D51")), // Meknès Ressort
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000009"))] = ("blue", new Color("3899C6")), // Oujda Passage
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000000a"))] = ("green", new Color("479577")), // Kénitra Sillage
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000000b"))] = ("red", new Color("D16A5D")), // Tétouan Encre
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000000c"))] = ("green", new Color("9DBA73")), // Salé Aviron
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000000d"))] = ("blue", new Color("74ACCA")), // Safi Émail
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000000e"))] = ("red", new Color("B5424B")), // Mohammedia Jonction
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000000f"))] = ("blue", new Color("519CCD")), // El Jadida Cabestan
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000010"))] = ("green", new Color("63AC7C")), // Beni Mellal Source
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000011"))] = ("blue", new Color("559AC3")), // Rabat Calque
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000012"))] = ("red", new Color("D07054")), // Agadir Ficelle
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000013"))] = ("green", new Color("76AB90")), // Nador Carnet
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000014"))] = ("blue", new Color("6195A6")), // Taza Écho
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000015"))] = ("green", new Color("589267")), // Settat Balancier
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000016"))] = ("red", new Color("C0635F")), // Berrechid Relais
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000017"))] = ("blue", new Color("5EABCB")), // Larache Courant
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000018"))] = ("green", new Color("78A960")), // Berkane Ramure
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000019"))] = ("red", new Color("BE5949")), // Taroudant Maillet
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000001a"))] = ("blue", new Color("8EBBD0")), // Essaouira Brise
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000001b"))] = ("red", new Color("D57258")), // Ouarzazate Cadre
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000001c"))] = ("green", new Color("6DA785")), // Khouribga Étai
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000001d"))] = ("blue", new Color("4D8FAD")), // Khénifra Traverses
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000001e"))] = ("red", new Color("C05263")), // Sefrou Feuillet
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-00000000001f"))] = ("blue", new Color("70ABCE")), // Al Hoceïma Corniche
        [new ClubId(Guid.Parse("10000000-0000-0008-0010-000000000020"))] = ("green", new Color("5D9367")), // Fès Lisière
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000001"))] = ("blue", new Color("77B7E5")), // Pristina Shtypshkronja
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000002"))] = ("red", new Color("E88679")), // Pristina Kulla
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000003"))] = ("yellow", new Color("F2C878")), // Prizren Ura e Drurit
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000004"))] = ("burgundy", new Color("CB93A8")), // Gjilan Furra
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000005"))] = ("green", new Color("9ED1AD")), // Pejë Shtegu
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000006"))] = ("red", new Color("EB977F")), // Gjakovë Çarshia
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000007"))] = ("blue", new Color("94C6E6")), // Ferizaj Shina
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000008"))] = ("yellow", new Color("E5BA75")), // Mitrovicë Harku
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-000000000009"))] = ("green", new Color("91CFAB")), // Vushtrri Rrota
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-00000000000a"))] = ("blue", new Color("A4BDDF")), // Podujeva Dritaret
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-00000000000b"))] = ("blue", new Color("90CBE1")), // Dragash Bora
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-00000000000c"))] = ("green", new Color("96CE91")), // Deçan Pisha
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-00000000000d"))] = ("red", new Color("F7877E")), // Shtime Fije
        [new ClubId(Guid.Parse("10000000-0000-0008-0008-00000000000e"))] = ("yellow", new Color("F2D183")), // Kosovo Polje Signal
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000001"))] = ("burgundy", new Color("D38A9F")), // Tirana Daktilografi
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000002"))] = ("green", new Color("9ACFAE")), // Tirana Oborri
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000003"))] = ("blue", new Color("91BDE4")), // Shkodër Biçikleta
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000004"))] = ("yellow", new Color("E4C57D")), // Durrës Dallga
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000005"))] = ("blue", new Color("65BDCB")), // Vlorë Direku
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000006"))] = ("yellow", new Color("ECC874")), // Elbasan Ora
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000007"))] = ("red", new Color("DE8A8D")), // Korçë Nota
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000008"))] = ("burgundy", new Color("CF93AA")), // Berat Dritarja
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-000000000009"))] = ("green", new Color("B8D38E")), // Fier Gruri
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-00000000000a"))] = ("blue", new Color("8CC9E0")), // Pogradec Barka
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-00000000000b"))] = ("yellow", new Color("F3C979")), // Krujë Tezgjahu
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-00000000000c"))] = ("green", new Color("85C8AE")), // Gjirokastër Rasa
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-00000000000d"))] = ("red", new Color("DC927B")), // Kavajë Balta
        [new ClubId(Guid.Parse("10000000-0000-0008-0009-00000000000e"))] = ("blue", new Color("8CBCD9")), // Lezhë Kallami
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000001"))] = ("burgundy", new Color("E4A2AC")), // Glasgow Riveters
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000002"))] = ("yellow", new Color("F2C572")), // Glasgow Loom
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000003"))] = ("blue", new Color("93C6DF")), // Edinburgh Lantern
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000004"))] = ("red", new Color("F29776")), // Edinburgh Pend
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000005"))] = ("blue", new Color("93C6DF")), // Paisley Spools
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000006"))] = ("green", new Color("ADD187")), // Dundee Beacon
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000007"))] = ("green", new Color("9FD5A7")), // Perth Orchard
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000008"))] = ("burgundy", new Color("E4A2AC")), // Aberdeen Granite
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000009"))] = ("yellow", new Color("F2C572")), // Inverness Oars
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-00000000000a"))] = ("red", new Color("F29776")), // Kilmarnock Jar
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-00000000000b"))] = ("blue", new Color("93C6DF")), // Motherwell Plate
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-00000000000c"))] = ("green", new Color("ADD187")), // Falkirk Lock
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-00000000000d"))] = ("red", new Color("F29776")), // Ayr Tidemark
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-00000000000e"))] = ("blue", new Color("93C6DF")), // Kirkcaldy Roll
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-00000000000f"))] = ("yellow", new Color("F2C572")), // Dunfermline Keys
        [new ClubId(Guid.Parse("10000000-0000-0008-0006-000000000010"))] = ("burgundy", new Color("E4A2AC")), // Greenock Buoy
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000001"))] = ("blue", new Color("93C6DF")), // Belfast Shuttle
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000002"))] = ("red", new Color("F29776")), // Belfast Rivet
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000003"))] = ("green", new Color("ADD187")), // Belfast Yardglass
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000004"))] = ("yellow", new Color("F2C572")), // Coleraine Cut
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000005"))] = ("burgundy", new Color("E4A2AC")), // Ballymena Gauge
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000006"))] = ("blue", new Color("93C6DF")), // Larne Signal
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000007"))] = ("red", new Color("F29776")), // Portadown Treadle
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000008"))] = ("green", new Color("ADD187")), // Newry Lock
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000009"))] = ("burgundy", new Color("E4A2AC")), // Bangor Pier
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-00000000000a"))] = ("yellow", new Color("F2C572")), // Carrickfergus Sail
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-00000000000b"))] = ("blue", new Color("93C6DF")), // Lurgan Needle
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-00000000000c"))] = ("red", new Color("F29776")), // Dungannon Kiln
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-00000000000d"))] = ("green", new Color("ADD187")), // Newtownards Dial
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-00000000000e"))] = ("yellow", new Color("F2C572")), // Armagh Pip
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-00000000000f"))] = ("blue", new Color("93C6DF")), // Lisburn Spindle
        [new ClubId(Guid.Parse("10000000-0000-0008-0007-000000000010"))] = ("burgundy", new Color("E4A2AC")), // Ballyclare Fold
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000001"))] = ("blue", new Color("93C6DF")), // Barcelona Volta
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000002"))] = ("yellow", new Color("F2C572")), // Barcelona Moll Blau
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000003"))] = ("burgundy", new Color("DA95A2")), // Girona Corriol
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000004"))] = ("red", new Color("F29776")), // Tarragona Espurna
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000005"))] = ("green", new Color("ADD187")), // Lleida Canal Vell
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000006"))] = ("blue", new Color("A1B8E9")), // Sabadell Llançadora
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000007"))] = ("green", new Color("82C9AE")), // Bilbao Itsasargi
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000008"))] = ("blue", new Color("84CFEB")), // Donostia Haizea
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000009"))] = ("yellow", new Color("D9BC74")), // Gasteiz Enparantza
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-00000000000a"))] = ("burgundy", new Color("E89DB9")), // Irun Txirrin
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-00000000000b"))] = ("red", new Color("E89285")), // Eibar Mailu
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-00000000000c"))] = ("yellow", new Color("E8CA87")), // Barakaldo Labe
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-00000000000d"))] = ("green", new Color("82BD98")), // Badalona Xarxa
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-00000000000e"))] = ("burgundy", new Color("DAA6B1")), // Terrassa Xemeneia
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-00000000000f"))] = ("green", new Color("A1CB80")), // Durango Haritz
        [new ClubId(Guid.Parse("10000000-0000-0008-0005-000000000010"))] = ("blue", new Color("97B3DF")), // Getxo Olatu
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000001"))] = ("burgundy", new Color("EAA8A4")), // Mostar Luk
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000002"))] = ("blue", new Color("9CC9EF")), // Mostar Svjetlo
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000003"))] = ("green", new Color("93D8C0")), // Sarajevo Peron
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000004"))] = ("yellow", new Color("EAC474")), // Sarajevo Prozor
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000005"))] = ("blue", new Color("86BDD7")), // Banja Luka Veslo
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000006"))] = ("green", new Color("A2D9AE")), // Krupa Mlin
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000007"))] = ("red", new Color("E99887")), // Zenica Nit
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000008"))] = ("burgundy", new Color("E9A1B3")), // Doboj Točak
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-000000000009"))] = ("yellow", new Color("E5BF63")), // Bijeljina Žito
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-00000000000a"))] = ("blue", new Color("92ABDB")), // Široki Brijeg Kamen
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-00000000000b"))] = ("green", new Color("8ECCB3")), // Tuzla Kristal
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-00000000000c"))] = ("red", new Color("E19C85")), // Trebinje Sat
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-00000000000d"))] = ("blue", new Color("8EC6ED")), // Bihać Pjena
        [new ClubId(Guid.Parse("10000000-0000-0008-0004-00000000000e"))] = ("burgundy", new Color("EDA1AE")), // Prijedor Olovka
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000001"))] = ("burgundy", new Color("DC9CAA")), // Minsk Pereplyot
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000002"))] = ("blue", new Color("8EBDE6")), // West Lock Brest
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000003"))] = ("yellow", new Color("E3B66A")), // Biarezina Brass
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000004"))] = ("green", new Color("8EC4B5")), // Grodno Tramway
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000005"))] = ("red", new Color("E98675")), // Gomel Junction
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000006"))] = ("black_white", new Color("D8D5C9")), // Zhodino Crane
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000007"))] = ("blue", new Color("A3BDF5")), // Vitebsk Pigment
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000008"))] = ("green", new Color("84CBC4")), // East Bank Mogilev
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-000000000009"))] = ("red", new Color("EAA088")), // Slutsk Weavers
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-00000000000a"))] = ("yellow", new Color("F2C365")), // Soligorsk Lamp
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-00000000000b"))] = ("burgundy", new Color("E998B0")), // Dvina Letters
        [new ClubId(Guid.Parse("10000000-0000-0008-0003-00000000000c"))] = ("green", new Color("B8CE88")), // Bobruisk Joiners
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000001"))] = ("green", new Color("8EC4B5")), // Šest Lukova
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000002"))] = ("blue", new Color("8EBDE6")), // Plavi Krovovi
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000003"))] = ("yellow", new Color("E3B66A")), // Stari Peron
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000004"))] = ("blue", new Color("8EBDE6")), // Tisaonica
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000005"))] = ("red", new Color("E98675")), // Crveni Tramvaj
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000006"))] = ("black_white", new Color("D8D5C9")), // Južni Oblak
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000007"))] = ("green", new Color("8EC4B5")), // Čuvari Drine
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000008"))] = ("burgundy", new Color("DC9CAA")), // Sedam Kapija
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000009"))] = ("yellow", new Color("E3B66A")), // Zlatni Nakovanj
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-00000000000a"))] = ("blue", new Color("8EBDE6")), // Beli Čun
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-00000000000b"))] = ("burgundy", new Color("DC9CAA")), // Severni Most
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-00000000000c"))] = ("red", new Color("E98675")), // Bakarna Greda
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-00000000000d"))] = ("green", new Color("8EC4B5")), // Zeleni Točak
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-00000000000e"))] = ("blue", new Color("8EBDE6")), // Ponoćna Pošta
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-00000000000f"))] = ("black_white", new Color("D8D5C9")), // Osam Prozora
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000010"))] = ("yellow", new Color("E3B66A")), // Ćilibar 09
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000011"))] = ("red", new Color("E98675")), // Dva Dimnjaka
        [new ClubId(Guid.Parse("10000000-0000-0008-0001-000000000012"))] = ("green", new Color("8EC4B5")), // Breza 14
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000001"))] = ("yellow", new Color("E3B66A")), // Augsburg Fadenlauf
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000002"))] = ("blue", new Color("8EBDE6")), // Berlin Schleusenhof
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000003"))] = ("black_white", new Color("D8D5C9")), // Bremen Treibholz
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000004"))] = ("burgundy", new Color("DC9CAA")), // Dortmund Hüttentor
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000005"))] = ("red", new Color("E98675")), // Frankfurt Bogenbrücke
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000006"))] = ("blue", new Color("8EBDE6")), // Freiburg Bachbogen
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000007"))] = ("green", new Color("8EC4B5")), // Gelsenkirchen Kranich
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000008"))] = ("red", new Color("E98675")), // Hamburg Kontorrot
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000009"))] = ("blue", new Color("8EBDE6")), // Köln Bogenrot
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000000a"))] = ("red", new Color("E98675")), // Leipzig Druckwerk
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000000b"))] = ("green", new Color("8EC4B5")), // Leverkusen Uferlauf
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000000c"))] = ("black_white", new Color("D8D5C9")), // Mainz Satzspiegel
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000000d"))] = ("blue", new Color("8EBDE6")), // Gladbach Kettfaden
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000000e"))] = ("yellow", new Color("E3B66A")), // München Kiesbank
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000000f"))] = ("green", new Color("8EC4B5")), // Paderborn Quelltor
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000010"))] = ("red", new Color("E98675")), // Sinsheim Hangwind
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000011"))] = ("burgundy", new Color("DC9CAA")), // Spiesen Höhenblick
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000012"))] = ("black_white", new Color("D8D5C9")), // Stuttgart Gleisbogen
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000013"))] = ("blue", new Color("8EBDE6")), // Berlin Morgenbahn
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000014"))] = ("burgundy", new Color("DC9CAA")), // Bielefeld Flachsrot
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000015"))] = ("green", new Color("8EC4B5")), // Bochum Stahlbogen
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000016"))] = ("yellow", new Color("E3B66A")), // Braunschweig Brückenzug
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000017"))] = ("green", new Color("8EC4B5")), // Cottbus Spreesteg
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000018"))] = ("red", new Color("E98675")), // Darmstadt Rasterrot
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000019"))] = ("blue", new Color("8EBDE6")), // Dresden Fährbogen
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000001a"))] = ("yellow", new Color("E3B66A")), // Fürth Spiegelhof
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000001b"))] = ("green", new Color("8EC4B5")), // Hamburg Fleetbogen
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000001c"))] = ("black_white", new Color("D8D5C9")), // Hannover Ufergrün
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000001d"))] = ("red", new Color("E98675")), // Heidenheim Tuchwerk
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000001e"))] = ("blue", new Color("8EBDE6")), // Lautern Waldhorn
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-00000000001f"))] = ("green", new Color("8EC4B5")), // Karlsruhe Fächerzug
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000020"))] = ("burgundy", new Color("DC9CAA")), // Kiel Seitenwind
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000021"))] = ("yellow", new Color("E3B66A")), // Magdeburg Schleusentor
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000022"))] = ("black_white", new Color("D8D5C9")), // Nürnberg Messingtor
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000023"))] = ("red", new Color("E98675")), // Osnabrück Radspur
        [new ClubId(Guid.Parse("10000000-0000-0008-0002-000000000024"))] = ("green", new Color("8EC4B5")), // Wolfsburg Kanalwerk
    };

    internal static string FieldInkFor(ClubId id) => CircuitInks.TryGetValue(id,out var kit) ? kit.Field : id.Value.ToString("D") switch
    {
        "10000000-0000-0000-0000-000000000001" => "red",
        "10000000-0000-0000-0000-000000000003" or
        "10000000-0000-0000-0000-000000000005" or
        "10000000-0000-0000-0000-000000000009" or
        "10000000-0000-0002-0000-000000000002" => "blue",
        "10000000-0000-0001-0000-000000000001" or
        "10000000-0000-0001-0000-000000000003" => "green",
        "10000000-0000-0000-0000-000000000008" or
        "10000000-0000-0001-0000-000000000004" => "yellow",
        "10000000-0000-0000-0000-00000000000a" or
        "10000000-0000-0002-0000-000000000001" => "burgundy",
        "10000000-0000-0003-0000-000000000001" => "blue",
        "10000000-0000-0003-0000-000000000002" => "green",
        "10000000-0000-0003-0000-000000000003" => "yellow",
        "10000000-0000-0003-0000-000000000004" => "red",
        "10000000-0000-0003-0000-000000000011" => "black_white",
        "10000000-0000-0003-0000-000000000012" => "burgundy",
        "10000000-0000-0003-0000-000000000013" => "blue",
        "10000000-0000-0003-0000-000000000014" => "green",
        "10000000-0000-0003-0000-000000000021" => "green",
        "10000000-0000-0003-0000-000000000022" => "red",
        "10000000-0000-0003-0000-000000000023" => "blue",
        "10000000-0000-0003-0000-000000000024" => "yellow",
        _ => "black_white"
    };

    // Presentation choices for fictional clubs. Missing or modded clubs use neutral ink.
    private static readonly IReadOnlyDictionary<ClubId, Color> Accents = new Dictionary<ClubId, Color>
    {
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000001"))] = new("E17C77"), // Red Stars
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000002"))] = new("C9CED3"), // White Borough
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000003"))] = new("8EBDE6"), // Volga Rovers
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000004"))] = new("E3A079"), // Ural Foundry
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000005"))] = new("81AEC3"), // Northport Athletic
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000008"))] = new("E3B66A"), // Lamplighters Town
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000009"))] = new("81B6CF"), // Drawbridge Mariners
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-00000000000a"))] = new("D29EAD"), // Kettle Hill Rangers
        [new ClubId(Guid.Parse("10000000-0000-0000-0000-00000000000b"))] = new("B5A7D1"), // Anvil Wanderers
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000001"))] = new("8EC4B5"), // Breakwater
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000002"))] = new("DBBC93"), // Stellbridge United
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000003"))] = new("AEC1AD"), // Greyfell Rovers
        [new ClubId(Guid.Parse("10000000-0000-0001-0000-000000000004"))] = new("C0CA85"), // Oxholme Town
        [new ClubId(Guid.Parse("10000000-0000-0002-0000-000000000001"))] = new("B5A0C7"), // Stonehaven Rovers
        [new ClubId(Guid.Parse("10000000-0000-0002-0000-000000000002"))] = new("A2C0D4"), // Lark Sound Athletic
        [new ClubId(Guid.Parse("10000000-0000-0002-0000-000000000003"))] = new("DBA67A"), // Narrow Vale Town
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000001"))] = new("8EBDE6"), // Puerto Calandra Athletic
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000002"))] = new("8EC4B5"), // Santa Oriela Sporting
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000003"))] = new("E3B66A"), // Montejaro Railway
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000004"))] = new("E17C77"), // Villa Quillara United
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000011"))] = new("C9CED3"), // Coraine Athletic
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000012"))] = new("D29EAD"), // Belvarre Wanderers
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000013"))] = new("81AEC3"), // Ostrelle Sporting
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000014"))] = new("C0CA85"), // Maudrion Town
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000021"))] = new("AEC1AD"), // Aliso Molino
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000022"))] = new("E17C77"), // Paso Teja Unión
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000023"))] = new("81AEC3"), // Remanso Ferroviario
        [new ClubId(Guid.Parse("10000000-0000-0003-0000-000000000024"))] = new("E3B66A"), // Alto Cobre Atlético
    };

    // Godot retains its own reference after a theme takes ownership.
    internal static void UseStyle(Control control, string name, StyleBox style)
    {
        using (style) control.AddThemeStyleboxOverride(name, style);
    }

    internal static void UseStyle(Theme theme, string name, string type, StyleBox style)
    {
        using (style) theme.SetStylebox(name, type, style);
    }

    internal static Color AccentFor(ClubId club) => CircuitInks.TryGetValue(club,out var kit) ? kit.Label
        : Accents.TryGetValue(club, out var accent) ? accent : NeutralAccent;
}
