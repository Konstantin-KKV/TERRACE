using System.Collections.Frozen;

namespace Terrace.Core;

/// <summary>Approximate city centres, never stadium or person locations. Point IDs refer to the source gazetteer.</summary>
public readonly record struct CityPosition(CityId City, CountryId Country, int GeoNamesId, double Latitude, double Longitude);

/// <summary>Simulated one-way travel, not a timetable or a road network.</summary>
public readonly record struct CityJourney(int Kilometres, int Minutes, int BookingDays);

/// <summary>City identities survive promotion, translation and alternate stadium assignments.</summary>
public static class CityJourneyRegistry
{
    // Adapted from GeoNames (https://www.geonames.org/), CC BY 4.0, rounded to 0.01 degree.
    // Source versions and the authored distance model are recorded in docs/research/PHASE_8_CITY_TRAVEL.md.
    private static readonly CountryId Serbia = new(new Guid("71000000-0000-0008-0001-000000000001"));
    private static readonly CountryId Kosovo = new(new Guid("71000000-0000-0008-0008-000000000001"));
    private static readonly CountryId Albania = new(new Guid("71000000-0000-0008-0009-000000000001"));
    private static readonly CountryId Morocco = new(new Guid("71000000-0000-0008-0010-000000000001"));
    private static readonly CountryId Brazil = new(new Guid("71000000-0000-0008-000f-000000000001"));
    private static readonly CountryId Israel = new(new Guid("71000000-0000-0008-000e-000000000001"));
    private static readonly CountryId Italy = new(new Guid("71000000-0000-0008-000d-000000000001"));
    private static readonly CountryId Ukraine = new(new Guid("71000000-0000-0008-000c-000000000001"));
    private static readonly CountryId Turkiye = new(new Guid("71000000-0000-0008-000b-000000000001"));
    private static readonly CountryId Cyprus = new(new Guid("71000000-0000-0008-000a-000000000001"));
    private static readonly CountryId UnitedKingdom = new(new Guid("71000000-0000-0008-0006-000000000001"));
    private static readonly CountryId Spain = new(new Guid("71000000-0000-0008-0005-000000000001"));
    private static readonly CountryId Bosnia = new(new Guid("71000000-0000-0008-0004-000000000001"));
    private static readonly CountryId Belarus = new(new Guid("71000000-0000-0008-0003-000000000001"));
    private static readonly CountryId Germany = new(new Guid("71000000-0000-0008-0002-000000000001"));

    private static CityPosition Point(int country, int slot, int feature, double latitude, double longitude) =>
        new(new CityId(new Guid($"72000000-0000-0008-{country:x4}-{slot:x12}")),
            country switch { 1 => Serbia, 2 => Germany, 3 => Belarus, 4 => Bosnia, 5 => Spain, 6 or 7 => UnitedKingdom, 8 => Kosovo, 9 => Albania, 10 => Cyprus, 11 => Turkiye, 12 => Ukraine, 13 => Italy, 14 => Israel, 15 => Brazil, 16 => Morocco, _ => throw new ArgumentOutOfRangeException(nameof(country)) },
            feature, latitude, longitude);

    public static IReadOnlyDictionary<CityId, CityPosition> Positions { get; } = new CityPosition[]
    {
        Point(10, 1, 146268, 35.17, 33.35), // Nicosia
        Point(10, 2, 146384, 34.68, 33.04), // Limassol
        Point(10, 3, 146400, 34.92, 33.63), // Larnaca
        Point(10, 4, 146214, 34.78, 32.42), // Paphos
        Point(10, 5, 146054, 35.15, 33.33), // Stróvolos
        Point(10, 6, 146516, 34.70, 32.99), // Káto Polemídia
        Point(10, 7, 146796, 34.95, 33.59), // Aradíppou
        Point(10, 8, 146619, 35.15, 33.40), // Aglantziá
        Point(10, 9, 146209, 35.04, 33.98), // Paralímni
        Point(10, 10, 11919534, 34.76, 32.45), // Geroskipou
        Point(10, 11, 146748, 34.98, 34.00), // Ayia Napa
        Point(10, 12, 146666, 35.02, 33.42), // Dáli
        Point(10, 13, 145952, 34.69, 32.96), // Ýpsonas
        Point(10, 14, 146110, 35.00, 33.69), // Pýla
        Point(10, 15, 146451, 34.67, 32.93), // Kolossi
        Point(10, 16, 146768, 35.06, 33.54), // Athíenou
        Point(10, 17, 146469, 34.85, 33.58), // Kíti
        Point(11, 1, 316541, 37.91, 40.22), // Diyarbakır
        Point(11, 2, 738648, 41.01, 39.73), // Trabzon
        Point(11, 3, 745044, 41.01, 28.95), // Istanbul
        Point(11, 4, 323786, 39.92, 32.85), // Ankara
        Point(11, 5, 311046, 38.41, 27.14), // İzmir
        Point(11, 6, 750269, 40.20, 29.06), // Bursa
        Point(11, 7, 740264, 41.28, 36.34), // Samsun
        Point(11, 8, 740483, 41.02, 40.52), // Rize
        Point(11, 9, 314830, 37.06, 37.38), // Gaziantep
        Point(11, 10, 306571, 37.87, 32.48), // Konya
        Point(11, 11, 323777, 36.91, 30.70), // Antalya
        Point(11, 12, 308464, 38.73, 35.49), // Kayseri
        Point(11, 13, 315202, 39.78, 30.52), // Eskişehir
        Point(11, 14, 325363, 36.99, 35.33), // Adana
        Point(11, 15, 298117, 38.49, 43.38), // Van
        Point(11, 16, 304797, 37.31, 40.74), // Mardin
        Point(11, 17, 743952, 40.60, 43.09), // Kars
        Point(11, 18, 300619, 39.75, 37.02), // Sivas
        Point(11, 19, 315368, 39.91, 41.28), // Erzurum
        Point(11, 20, 750516, 40.74, 31.61), // Bolu
        Point(11, 21, 745028, 40.76, 29.93), // İzmit
        Point(11, 22, 752850, 40.78, 30.40), // Adapazarı
        Point(11, 23, 317109, 37.77, 29.09), // Denizli
        Point(11, 24, 322830, 37.85, 27.84), // Aydın
        Point(11, 25, 322165, 39.65, 27.89), // Balıkesir
        Point(11, 26, 315808, 38.67, 39.22), // Elazığ
        Point(11, 27, 737022, 41.45, 31.79), // Zonguldak
        Point(11, 28, 304531, 36.81, 34.64), // Mersin
        Point(11, 29, 304827, 38.61, 27.43), // Manisa
        Point(11, 30, 741100, 40.98, 37.89), // Ordu
        Point(11, 31, 747712, 41.68, 26.56), // Edirne
        Point(11, 32, 748879, 40.55, 34.95), // Çorum
        Point(11, 33, 298333, 37.17, 38.79), // Şanlıurfa
        Point(11, 34, 321836, 37.89, 41.13), // Batman
        Point(12, 1, 702550, 49.84, 24.02), // Lviv
        Point(12, 2, 703448, 50.45, 30.52), // Kyiv
        Point(12, 3, 690548, 48.62, 22.29), // Uzhhorod
        Point(12, 4, 710719, 48.29, 25.93), // Chernivtsi
        Point(12, 5, 707471, 48.92, 24.71), // Ivano-Frankivsk
        Point(12, 6, 691650, 49.55, 25.59), // Ternopil
        Point(12, 7, 695594, 50.62, 26.24), // Rivne
        Point(12, 8, 702569, 50.76, 25.35), // Lutsk
        Point(12, 9, 689558, 49.23, 28.47), // Vinnytsya
        Point(12, 10, 686967, 50.26, 28.68), // Zhytomyr
        Point(12, 11, 706369, 49.42, 26.98), // Khmelnytskyi
        Point(12, 12, 710791, 49.44, 32.06), // Cherkasy
        Point(12, 13, 696643, 49.59, 34.55), // Poltava
        Point(12, 14, 700646, 48.44, 22.72), // Mukachevo
        Point(12, 15, 709611, 49.35, 23.51), // Drohobych
        Point(12, 16, 692372, 49.26, 23.85), // Stryi
        Point(12, 17, 705392, 48.52, 25.04), // Kolomyia
        Point(12, 18, 704617, 51.22, 24.70), // Kovel
        Point(12, 19, 709540, 50.41, 25.76), // Dubno
        Point(12, 20, 712441, 49.89, 28.58), // Berdychiv
        Point(12, 21, 712165, 49.80, 30.12), // Bila Tserkva
        Point(12, 22, 711390, 50.51, 30.79), // Brovary
        Point(12, 23, 709248, 50.08, 29.92), // Fastiv
        Point(12, 24, 690688, 48.75, 30.22), // Uman
        Point(12, 25, 705812, 48.51, 32.27), // Kropyvnytskyi
        Point(12, 26, 704147, 49.06, 33.40), // Kremenchuk
        Point(12, 27, 706165, 48.17, 23.30), // Khust
        Point(12, 28, 707099, 49.02, 24.37), // Kalush
        Point(12, 29, 694864, 49.52, 23.20), // Sambir
        Point(13, 1, 3165524, 45.07, 7.69), // Turin
        Point(13, 2, 3176959, 43.78, 11.25), // Florence
        Point(13, 3, 3173435, 45.46, 9.19), // Milan
        Point(13, 4, 3169070, 41.89, 12.51), // Rome
        Point(13, 5, 3176219, 44.40, 8.94), // Genoa
        Point(13, 6, 3172394, 40.85, 14.27), // Naples
        Point(13, 7, 3181928, 44.49, 11.34), // Bologna
        Point(13, 8, 3182164, 45.70, 9.67), // Bergamo
        Point(13, 9, 3164527, 45.44, 10.99), // Verona
        Point(13, 10, 3171457, 44.80, 10.33), // Parma
        Point(13, 11, 3165072, 46.07, 13.24), // Udine
        Point(13, 12, 3174953, 40.35, 18.17), // Lecce
        Point(13, 13, 3182351, 41.12, 16.87), // Bari
        Point(13, 14, 3178229, 45.81, 9.08), // Como
        Point(13, 15, 3173331, 44.65, 10.93), // Modena
        Point(13, 16, 3168673, 40.68, 14.79), // Salerno
        Point(13, 17, 3174659, 43.54, 10.33), // Livorno
        Point(13, 18, 3170647, 43.71, 10.40), // Pisa
        Point(13, 19, 3181554, 45.54, 10.21), // Brescia
        Point(13, 20, 3171728, 45.41, 11.89), // Padua
        Point(13, 21, 3172629, 45.58, 9.27), // Monza
        Point(13, 22, 3164419, 45.55, 11.55), // Vicenza
        Point(13, 23, 3171180, 43.11, 12.39), // Perugia
        Point(13, 24, 3169561, 44.41, 12.20), // Ravenna
        Point(13, 25, 3171168, 42.46, 14.20), // Pescara
        Point(13, 26, 3177090, 44.84, 11.62), // Ferrara
        Point(13, 27, 3177400, 43.72, 10.95), // Empoli
        Point(13, 28, 3165771, 42.56, 12.64), // Terni
        Point(13, 29, 3169361, 44.06, 12.57), // Rimini
        Point(13, 30, 3176885, 41.46, 15.55), // Foggia
        Point(13, 31, 3165185, 45.65, 13.78), // Trieste
        Point(13, 32, 3181913, 46.49, 11.34), // Bolzano
        Point(13, 33, 3166548, 43.32, 11.33), // Siena
        Point(13, 34, 3174530, 43.84, 10.50), // Lucca
        Point(13, 35, 2524907, 39.30, 16.25), // Cosenza
        Point(13, 36, 3183089, 43.61, 13.51), // Ancona
        Point(14, 1, 294801, 32.81, 35.00), // Haifa
        Point(14, 2, 293655, 32.87, 35.30), // Sakhnin
        Point(14, 3, 293397, 32.08, 34.78), // Tel Aviv
        Point(14, 4, 295530, 31.25, 34.79), // Beersheba
        Point(14, 5, 294071, 32.33, 34.86), // Netanya
        Point(14, 6, 295629, 31.79, 34.65), // Ashdod
        Point(14, 7, 293322, 32.79, 35.53), // Tiberias
        Point(14, 8, 294946, 32.44, 34.90), // Hadera
        Point(14, 9, 293918, 32.09, 34.89), // Petah Tikva
        Point(14, 10, 294778, 32.17, 34.83), // Herzliya
        Point(14, 11, 293788, 32.08, 34.81), // Ramat Gan
        Point(14, 12, 295721, 32.93, 35.08), // Acre
        Point(14, 13, 294098, 32.70, 35.30), // Nazareth
        Point(14, 14, 293286, 32.52, 35.15), // Umm al-Fahm
        Point(14, 15, 293703, 31.97, 34.79), // Rishon LeZion
        Point(14, 16, 294514, 32.17, 34.91), // Kfar Saba
        Point(14, 17, 295740, 32.61, 35.29), // Afula
        Point(14, 18, 293807, 32.18, 34.87), // Raanana
        Point(14, 19, 294604, 32.11, 34.98), // Kafr Qasim
        Point(14, 20, 293768, 31.93, 34.86), // Ramla
        Point(14, 21, 294421, 31.95, 34.89), // Lod
        Point(14, 22, 295548, 32.02, 34.75), // Bat Yam
        Point(14, 23, 294117, 33.01, 35.10), // Nahariya
        Point(14, 24, 295620, 31.67, 34.57), // Ashkelon
        Point(14, 25, 293725, 31.89, 34.81), // Rehovot
        Point(14, 26, 294577, 32.91, 35.30), // Karmiel
        Point(14, 27, 293222, 31.88, 34.74), // Yavne
        Point(15, 1, 3448439, -23.55, -46.64), // São Paulo
        Point(15, 2, 3452925, -30.03, -51.23), // Porto Alegre
        Point(15, 3, 3450554, -12.98, -38.49), // Salvador
        Point(15, 4, 3451190, -22.91, -43.18), // Rio de Janeiro
        Point(15, 5, 3470127, -19.92, -43.94), // Belo Horizonte
        Point(15, 6, 3399415, -3.72, -38.54), // Fortaleza
        Point(15, 7, 3390760, -8.05, -34.88), // Recife
        Point(15, 8, 3464975, -25.43, -49.27), // Curitiba
        Point(15, 9, 3449433, -23.96, -46.33), // Santos
        Point(15, 10, 3405870, -1.46, -48.50), // Belém
        Point(15, 11, 3462377, -16.68, -49.25), // Goiânia
        Point(15, 12, 3467865, -22.91, -47.06), // Campinas
        Point(15, 13, 3457095, -20.82, -49.52), // Mirassol
        Point(15, 14, 3469092, -22.95, -46.54), // Bragança Paulista
        Point(15, 15, 3466537, -29.17, -51.18), // Caxias do Sul
        Point(15, 16, 3388368, -2.53, -44.30), // São Luís
        Point(15, 17, 3463237, -27.60, -48.55), // Florianópolis
        Point(15, 18, 3397277, -7.12, -34.86), // João Pessoa
        Point(15, 19, 3394023, -5.79, -35.21), // Natal
        Point(15, 20, 3465038, -15.60, -56.10), // Cuiabá
        Point(15, 21, 3395981, -9.67, -35.74), // Maceió
        Point(15, 22, 3471872, -10.91, -37.07), // Aracaju
        Point(15, 23, 3472287, -16.33, -48.95), // Anápolis
        Point(15, 24, 3458449, -23.31, -51.16), // Londrina
        Point(15, 25, 3451328, -21.18, -47.81), // Ribeirão Preto
        Point(15, 26, 3469058, -15.78, -47.93), // Brasília
        Point(15, 27, 3449344, -23.69, -46.56), // São Bernardo do Campo
        Point(15, 28, 3456060, -21.47, -49.22), // Novo Horizonte
        Point(15, 29, 3465196, -28.68, -49.37), // Criciúma
        Point(15, 30, 3453186, -25.09, -50.16), // Ponta Grossa
        Point(15, 31, 3459505, -21.76, -43.35), // Juiz de Fora
        Point(15, 32, 3466296, -27.10, -52.62), // Chapecó
        Point(15, 33, 3386496, -5.09, -42.80), // Teresina
        Point(15, 34, 3454244, -31.77, -52.34), // Pelotas
        Point(15, 35, 3463478, -12.27, -38.97), // Feira de Santana
        Point(16, 1, 2553604, 33.59, -7.61), // Casablanca
        Point(16, 2, 2561668, 30.42, -9.60), // Agadir
        Point(16, 3, 2538475, 34.01, -6.83), // Rabat
        Point(16, 4, 2548885, 34.03, -5.00), // Fes
        Point(16, 5, 2542997, 31.63, -8.00), // Marrakesh
        Point(16, 6, 2530335, 35.77, -5.80), // Tangier
        Point(16, 7, 2542715, 33.89, -5.55), // Meknes
        Point(16, 8, 2540483, 34.68, -1.91), // Oujda
        Point(16, 9, 2544571, 34.26, -6.58), // Kenitra
        Point(16, 10, 2528910, 35.58, -5.37), // Tétouan
        Point(16, 11, 2537763, 34.05, -6.80), // Salé
        Point(16, 12, 2537881, 32.30, -9.24), // Safi
        Point(16, 13, 2542051, 33.69, -7.38), // Mohammedia
        Point(16, 14, 2550078, 33.26, -8.51), // El Jadida
        Point(16, 15, 2555745, 32.34, -6.35), // Beni Mellal
        Point(16, 16, 2541479, 35.17, -2.93), // Nador
        Point(16, 17, 2529317, 34.21, -4.01), // Taza
        Point(16, 18, 2537406, 33.00, -7.62), // Settat
        Point(16, 19, 2556272, 33.27, -7.59), // Berrechid
        Point(16, 20, 2543549, 35.19, -6.16), // Larache
        Point(16, 21, 2555467, 34.92, -2.32), // Berkane
        Point(16, 22, 2529649, 30.47, -8.88), // Taroudant
        Point(16, 23, 2549263, 31.51, -9.77), // Essaouira
        Point(16, 24, 2540850, 30.92, -6.89), // Ouarzazate
        Point(16, 25, 2544248, 32.88, -6.91), // Khouribga
        Point(16, 26, 2544333, 32.93, -5.66), // Khenifra
        Point(16, 27, 2537545, 33.83, -4.83), // Sefrou
        Point(16, 28, 2558545, 35.25, -3.94), // Al Hoceïma
        Point(8, 1, 786714, 42.67, 21.17), // Pristina
        Point(8, 2, 786712, 42.21, 20.74), // Prizren
        Point(8, 3, 790674, 42.46, 21.47), // Gjilan
        Point(8, 4, 787157, 42.66, 20.29), // Pejë
        Point(8, 5, 791646, 42.38, 20.43), // Gjakovë
        Point(8, 6, 784759, 42.37, 21.16), // Ferizaj
        Point(8, 7, 789225, 42.88, 20.87), // Mitrovicë
        Point(8, 8, 784097, 42.82, 20.97), // Vushtrri
        Point(8, 9, 786950, 42.91, 21.19), // Podujeva
        Point(8, 10, 791122, 42.03, 20.65), // Dragash
        Point(8, 11, 791580, 42.54, 20.29), // Deçan
        Point(8, 12, 785485, 42.43, 21.04), // Shtime
        Point(8, 13, 789228, 42.66, 21.10), // Kosovo Polje
        Point(9, 1, 3183875, 41.33, 19.82), // Tirana
        Point(9, 2, 3184081, 42.07, 19.51), // Shkodër
        Point(9, 3, 3185728, 41.32, 19.45), // Durrës
        Point(9, 4, 3183719, 40.47, 19.48), // Vlorë
        Point(9, 5, 783263, 41.11, 20.08), // Elbasan
        Point(9, 6, 782756, 40.62, 20.78), // Korçë
        Point(9, 7, 3186084, 40.71, 19.95), // Berat
        Point(9, 8, 3185672, 40.73, 19.56), // Fier
        Point(9, 9, 781988, 40.90, 20.65), // Pogradec
        Point(9, 10, 3185082, 41.51, 19.79), // Krujë
        Point(9, 11, 783148, 40.08, 20.14), // Gjirokastër
        Point(9, 12, 3185211, 41.19, 19.56), // Kavajë
        Point(9, 13, 3184935, 41.78, 19.64), // Lezhë
        Point(6, 1, 2648579, 55.87, -4.26), // Glasgow
        Point(6, 2, 2650225, 55.95, -3.20), // Edinburgh
        Point(6, 3, 2640677, 55.83, -4.43), // Paisley
        Point(6, 4, 2650752, 56.47, -2.97), // Dundee
        Point(6, 5, 2640358, 56.40, -3.43), // Perth
        Point(6, 6, 2657832, 57.14, -2.10), // Aberdeen
        Point(6, 7, 2646088, 57.48, -4.22), // Inverness
        Point(6, 8, 2645605, 55.61, -4.50), // Kilmarnock
        Point(6, 9, 2642135, 55.79, -3.99), // Motherwell
        Point(6, 10, 2649723, 56.00, -3.79), // Falkirk
        Point(6, 11, 2656708, 55.46, -4.63), // Ayr
        Point(6, 12, 2645298, 56.12, -3.16), // Kirkcaldy
        Point(6, 13, 2650732, 56.07, -3.46), // Dunfermline
        Point(6, 14, 2647948, 55.95, -4.76), // Greenock
        Point(7, 1, 2655984, 54.60, -5.93), // Belfast
        Point(7, 2, 2652586, 55.13, -6.67), // Coleraine
        Point(7, 3, 2656490, 54.86, -6.28), // Ballymena
        Point(7, 4, 2644849, 54.85, -5.82), // Larne
        Point(7, 5, 2640085, 54.42, -6.44), // Portadown
        Point(7, 6, 2641581, 54.18, -6.34), // Newry
        Point(7, 7, 2656396, 54.66, -5.67), // Bangor
        Point(7, 8, 2653680, 54.72, -5.81), // Carrickfergus
        Point(7, 9, 2643360, 54.46, -6.32), // Lurgan
        Point(7, 10, 2650729, 54.50, -6.77), // Dungannon
        Point(7, 11, 2641519, 54.59, -5.69), // Newtownards
        Point(7, 12, 2657060, 54.35, -6.67), // Armagh
        Point(7, 13, 2644411, 54.52, -6.04), // Lisburn
        Point(7, 14, 2656528, 54.75, -6.00), // Ballyclare
        Point(5, 1, 3128760, 41.39, 2.16), // Barcelona
        Point(5, 2, 3121456, 41.98, 2.82), // Girona
        Point(5, 3, 3108288, 41.12, 1.25), // Tarragona
        Point(5, 4, 3118514, 41.62, 0.62), // Lleida
        Point(5, 5, 3111199, 41.54, 2.11), // Sabadell
        Point(5, 6, 3128026, 43.26, -2.93), // Bilbao
        Point(5, 7, 3110044, 43.31, -1.97), // Donostia / San Sebastián
        Point(5, 8, 3104499, 42.85, -2.67), // Gasteiz / Vitoria
        Point(5, 9, 3120304, 43.34, -1.79), // Irun
        Point(5, 10, 3123709, 43.18, -2.47), // Eibar
        Point(5, 11, 3109453, 43.30, -2.99), // Barakaldo
        Point(5, 12, 3129028, 41.45, 2.25), // Badalona
        Point(5, 13, 3108286, 41.57, 2.02), // Terrassa
        Point(5, 14, 3123773, 43.17, -2.63), // Durango
        Point(5, 15, 3121007, 43.36, -3.01), // Getxo
        Point(4, 1, 3194828, 43.34, 17.81), // Mostar
        Point(4, 2, 3191281, 43.85, 18.36), // Sarajevo
        Point(4, 3, 3204541, 44.78, 17.21), // Banja Luka
        Point(4, 4, 3197112, 44.62, 17.14), // Krupa na Vrbasu
        Point(4, 5, 3186573, 44.20, 17.90), // Zenica
        Point(4, 6, 3201984, 44.73, 18.09), // Doboj
        Point(4, 7, 3204186, 44.76, 19.21), // Bijeljina
        Point(4, 8, 3196428, 43.38, 17.59), // Široki Brijeg
        Point(4, 9, 3188582, 44.54, 18.67), // Tuzla
        Point(4, 10, 3188893, 42.71, 18.34), // Trebinje
        Point(4, 11, 3204222, 44.82, 15.87), // Bihać
        Point(4, 12, 3192409, 44.98, 16.71), // Prijedor
        Point(3, 1, 625144, 53.90, 27.57), // Minsk
        Point(3, 2, 629634, 52.11, 23.72), // Brest
        Point(3, 3, 630376, 54.23, 28.50), // Borisov
        Point(3, 4, 627904, 53.68, 23.83), // Grodno
        Point(3, 5, 627907, 52.43, 30.98), // Gomel
        Point(3, 6, 618800, 54.10, 28.33), // Zhodino
        Point(3, 7, 620127, 55.19, 30.20), // Vitebsk
        Point(3, 8, 625665, 53.91, 30.34), // Mogilev
        Point(3, 9, 621741, 53.02, 27.54), // Slutsk
        Point(3, 10, 622428, 52.79, 27.54), // Soligorsk
        Point(3, 11, 624784, 55.53, 28.59), // Novopolotsk
        Point(3, 12, 630468, 53.15, 29.21), // Bobruisk
        Point(1, 1, 792680, 44.80, 20.47), // Beograd
        Point(1, 2, 3194360, 45.25, 19.84), // Novi Sad
        Point(1, 3, 787657, 43.32, 21.90), // Niš
        Point(1, 4, 787237, 44.87, 20.64), // Pančevo
        Point(1, 5, 785285, 42.69, 22.17), // Surdulica
        Point(1, 6, 3196153, 44.53, 19.24), // Loznica
        Point(1, 7, 787595, 43.14, 20.51), // Novi Pazar
        Point(1, 8, 789128, 44.02, 20.92), // Kragujevac
        Point(1, 9, 3191376, 44.75, 19.69), // Šabac
        Point(1, 10, 788452, 43.86, 20.14), // Lučani
        Point(1, 11, 784795, 44.46, 20.07), // Ub
        Point(2, 1, 2954172, 48.37, 10.90), // Augsburg
        Point(2, 2, 2950159, 52.52, 13.41), // Berlin
        Point(2, 3, 2944388, 53.08, 8.81), // Bremen
        Point(2, 4, 2935517, 51.51, 7.47), // Dortmund
        Point(2, 5, 2925533, 50.12, 8.68), // Frankfurt am Main
        Point(2, 6, 2925177, 48.00, 7.85), // Freiburg im Breisgau
        Point(2, 7, 2921466, 51.51, 7.10), // Gelsenkirchen
        Point(2, 8, 2911298, 53.55, 9.99), // Hamburg
        Point(2, 9, 2886242, 50.93, 6.95), // Köln
        Point(2, 10, 2879139, 51.34, 12.37), // Leipzig
        Point(2, 11, 2878234, 51.03, 6.98), // Leverkusen
        Point(2, 12, 2874225, 49.98, 8.28), // Mainz
        Point(2, 13, 2869894, 51.19, 6.44), // Mönchengladbach
        Point(2, 14, 2867714, 48.14, 11.58), // München
        Point(2, 15, 2855745, 51.72, 8.75), // Paderborn
        Point(2, 16, 2831872, 49.25, 8.88), // Sinsheim
        Point(2, 17, 2830452, 49.32, 7.13), // Spiesen-Elversberg
        Point(2, 18, 2825297, 48.78, 9.18), // Stuttgart
        Point(2, 20, 2949186, 52.03, 8.53), // Bielefeld
        Point(2, 21, 2947416, 51.48, 7.22), // Bochum
        Point(2, 22, 2945024, 52.27, 10.53), // Braunschweig
        Point(2, 23, 2939811, 51.76, 14.33), // Cottbus
        Point(2, 24, 2938913, 49.87, 8.65), // Darmstadt
        Point(2, 25, 2935022, 51.05, 13.74), // Dresden
        Point(2, 26, 2923544, 49.48, 10.99), // Fürth
        Point(2, 28, 2910831, 52.37, 9.73), // Hannover
        Point(2, 29, 2907851, 48.68, 10.15), // Heidenheim an der Brenz
        Point(2, 30, 2894003, 49.44, 7.77), // Kaiserslautern
        Point(2, 31, 2892794, 49.01, 8.40), // Karlsruhe
        Point(2, 32, 2891122, 54.32, 10.13), // Kiel
        Point(2, 33, 2874545, 52.13, 11.63), // Magdeburg
        Point(2, 34, 2861650, 49.45, 11.08), // Nürnberg
        Point(2, 35, 2856883, 52.27, 8.05), // Osnabrück
        Point(2, 36, 2806654, 52.42, 10.78), // Wolfsburg
    }.ToFrozenDictionary(p => p.City);

    private static readonly FrozenSet<CityId> Scottish = CircuitRegister.For("terrace-firth")
        .Regions.Single().Cities.Keys.Select(id=>new CityId(id)).ToFrozenSet();

    // Keep scene refresh and NPC decisions free of trigonometry and route-network queries.
    private static readonly Lazy<FrozenDictionary<(CityId, CityId), CityJourney>> Routes = new(() =>
        (from origin in Positions.Values
         from destination in Positions.Values
         where origin.Country == destination.Country
            // No road-only estimates across the North Channel. These two regional
            // starts share a country identifier, not a land travel network.
            && (origin.Country!=UnitedKingdom || Scottish.Contains(origin.City)==Scottish.Contains(destination.City))
         select (origin, destination)).ToFrozenDictionary(pair => (pair.origin.City, pair.destination.City),
            pair => Estimate(pair.origin, pair.destination)));

    public static bool Covers(WorldState world) => world.Countries.ContainsKey(Serbia) || world.Countries.ContainsKey(Germany) || world.Countries.ContainsKey(Belarus) || world.Countries.ContainsKey(Bosnia) || world.Countries.ContainsKey(Spain) || world.Countries.ContainsKey(UnitedKingdom)
        || world.Countries.ContainsKey(Kosovo) || world.Countries.ContainsKey(Albania) || world.Countries.ContainsKey(Cyprus) || world.Countries.ContainsKey(Turkiye) || world.Countries.ContainsKey(Ukraine) || world.Countries.ContainsKey(Italy) || world.Countries.ContainsKey(Israel) || world.Countries.ContainsKey(Brazil) || world.Countries.ContainsKey(Morocco);

    public static CityJourney? Between(CityId origin, CityId destination) =>
        Routes.Value.TryGetValue((origin, destination), out var route) ? route : null;

    public static (WorldCity Origin, WorldCity Destination, CityJourney Journey)? ForVisitor(
        WorldState world, ClubId club, Fixture fixture)
    {
        if (fixture.Kind != FootballFixtureKind.Club || world.SupporterVenueOf(club,fixture)!=MatchdayVenue.Away ||
            !world.Clubs.TryGetValue(club, out var visitor) || visitor.HomeVenueId is not { } departure ||
            world.GroundIdOf(fixture) is not { } destination ||
            !world.Venues.TryGetValue(departure, out var home) || !world.Venues.TryGetValue(destination, out var ground) ||
            !world.Cities.TryGetValue(home.CityId, out var start) || !world.Cities.TryGetValue(ground.CityId, out var end) ||
            Between(start.Id, end.Id) is not { } journey ||
            Positions[start.Id].Country != start.CountryId || Positions[end.Id].Country != end.CountryId) return null;
        return (start, end, journey);
    }

    // A conservative pool of fictional block tickets. A town outside the
    // selected YHT corridors can still have other real-world rail services.
    // Al Atlas corridor subset, ONCF timetable of December 2025.
    private static bool ZellijStop(CityId city) => Positions.TryGetValue(city,out var position) &&
        position.Country==Morocco && position.GeoNamesId is 2542997 or 2537406 or 2556272 or 2553604 or
            2542051 or 2538475 or 2537763 or 2544571 or 2542715 or 2548885;

    private static bool TurnaStop(CityId city) => Positions.TryGetValue(city,out var position) &&
        position.Country==Turkiye && position.GeoNamesId is 745044 or 745028 or 323786 or 315202 or 306571 or 300619;

    public static bool RegularBus(WorldState world, ClubId from, Fixture game)
    {
        var calendar=world.RegisterFor(from)?.Schedule;
        if(calendar?.CoachNetwork==true) return true;
        if(game.Kind!=FootballFixtureKind.Club || calendar is not { TurnaPlayoff:true } and not { UseAwayGoals:true } ||
            ForVisitor(world,from,game) is not { } pair) return false;
        bool Stop(CityId city)=>calendar.UseAwayGoals ? ZellijStop(city) : TurnaStop(city);
        return pair.Origin.Id==pair.Destination.Id || !Stop(pair.Origin.Id) || !Stop(pair.Destination.Id);
    }

    private static CityJourney Estimate(CityPosition origin, CityPosition destination)
    {
        if (origin.City == destination.City) return new CityJourney(10, 30, 1);
        const double radians = Math.PI / 180;
        var lat = Math.Sin((destination.Latitude - origin.Latitude) * radians / 2);
        var lon = Math.Sin((destination.Longitude - origin.Longitude) * radians / 2);
        var chord = lat * lat + Math.Cos(origin.Latitude * radians) * Math.Cos(destination.Latitude * radians) * lon * lon;
        var directKm = 12742 * Math.Asin(Math.Sqrt(Math.Clamp(chord, 0, 1)));
        var km = Math.Max(10, 5 * (int)Math.Round(directKm * 1.22 / 5, MidpointRounding.AwayFromZero));
        var minutes = 20 + 5 * ((km * 60 + 374) / 375);
        return new CityJourney(km, minutes, km >= 250 ? 3 : km >= 110 ? 2 : 1);
    }
}
