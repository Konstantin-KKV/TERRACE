using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum SectionGame { IceHockey, Basketball, Volleyball, Handball }
public enum SectionTradition { Scarves, Clappers, Ribbons, Drums }
public enum SectionEntry { Present, WorkConflict, Unwell, Football, Away }

public sealed record SocietySection(SectionGame Game, string Code, string Hall, string Opponent,
    DayOfWeek Weekday, int Week, int Capacity, int Regulars, int Hours, decimal Price,
    SectionTradition Tradition)
{
    public SectionCustom? Local {get;init;}
    public int PreparationDays => Local?.PrintDays ?? 2;
    public bool Plays(DateOnly date) => date.DayOfWeek == Weekday && (date.Day-1)/7+1 == Week;

    // One home exhibition per month. A fifth weekday need not exist.
    internal DateOnly? AtMonth(DateOnly first)
    {
        int day=1+((int)Weekday-(int)first.DayOfWeek+7)%7+7*(Week-1);
        return day>0 && day<=DateTime.DaysInMonth(first.Year,first.Month) ? first.AddDays(day-1) : null;
    }

}

/// <summary>One fictional local society. Only explicitly configured clubs expose other sections.</summary>
public sealed record SportingSociety(string Code, ClubId Club, IReadOnlyList<SocietySection> Sections)
{
    public const int Window = 35;
    public string? SharedName {get;init;}
    public static readonly SportingSociety North = new("north-society",
        new ClubId(Guid.Parse("10000000-0000-0000-0000-000000000001")),
        [new(SectionGame.IceHockey,"north-ice","Foundry Rink","Lake Pilots",DayOfWeek.Friday,2,
             2600,2050,3,14,SectionTradition.Scarves),
         new(SectionGame.Basketball,"north-hoops","Depot Hall","River Five",DayOfWeek.Saturday,3,
             1800,1280,2,11,SectionTradition.Clappers),
         new(SectionGame.Volleyball,"north-net","Works Hall","East Lines",DayOfWeek.Saturday,1,
             600,410,2,6,SectionTradition.Ribbons),
         new(SectionGame.Handball,"north-seven","Station Hall","Harbour Seven",DayOfWeek.Tuesday,4,
             820,540,2,8,SectionTradition.Drums)]);
    public static SportingSociety? For(WorldState world,ClubId club) =>
        world.Sandbox!=null || !world.Clubs.ContainsKey(club) ? null :
            club==North.Club ? North : RegionalSections.Resolve(world,club);

    // Both the workshop and the private desk use the same order and inclusive end date.
    public IEnumerable<SectionFixture> Upcoming(int seed,DateOnly today,int minimumDays=1)
    {
        var through=today.AddDays(Math.Min(Window,DateOnly.MaxValue.DayNumber-today.DayNumber));
        for (var month=new DateOnly(today.Year,today.Month,1);;month=month.AddMonths(1))
        {
            foreach (var slot in Sections.Select(h=>(Hall:h,Date:h.AtMonth(month))).OrderBy(d=>d.Date))
                if (slot.Date is { } day && day>today && day<=through && day.DayNumber-today.DayNumber>=minimumDays)
                    yield return Fixture(seed,slot.Hall.Game,day);
            if (month.Year==through.Year && month.Month==through.Month) yield break;
        }
    }

    // Public form has fixed cost even a century in. Never infer a ticket from a score.
    public IEnumerable<SectionFixture> Recent(int seed,SectionGame game,DateOnly since,DateOnly through)
    {
        if (through<=since) yield break;
        var hall=Sections.Single(s=>s.Game==game);
        var month=new DateOnly(through.Year,through.Month,1);
        int count=0;
        for (int i=0;i<4;i++)
        {
            if (hall.AtMonth(month) is { } day && day<=through)
            {
                if (day<=since) yield break;
                yield return Fixture(seed,game,day);
                if (++count==3) yield break;
            }
            if (month<=since) yield break;
            month=month.AddMonths(-1);
        }
    }

    // No global RNG draw, no daily rows per section. The draw is independent of purchases.
    public SectionFixture Fixture(int seed, SectionGame game, DateOnly day)
    {
        var section=Sections.Single(s=>s.Game==game);
        if (!section.Plays(day)) throw new ArgumentOutOfRangeException(nameof(day));
        var key=FormattableString.Invariant($"society/1/{Code}/{section.Code}/{day.DayNumber}");
        var id=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0,16));
        var draw=SHA256.HashData(Encoding.UTF8.GetBytes(FormattableString.Invariant($"{key}/{seed}")));
        var drawHome=draw[0]; var drawVisitors=draw[1];
        var (home,away)=game switch
        {
            SectionGame.Basketball => (65+drawHome%42,65+drawVisitors%42),
            SectionGame.IceHockey => (drawHome%6,drawVisitors%6),
            SectionGame.Handball => (20+drawHome%16,20+drawVisitors%16),
            _ => drawHome>=drawVisitors ? (3,drawVisitors%3) : (drawHome%3,3)
        };
        if (home==away && game!=SectionGame.Handball)
        {
            if (draw[2]<128) home++; else away++;
        }
        var gate=Math.Min(section.Capacity, section.Regulars*(80+draw[3]%46)/100);
        return new(id,Code,section,day,gate,home,away);
    }
}

public sealed record SectionFixture(Guid Id,string Society,SocietySection Section,DateOnly Day,int Gate,int Home,int Away)
{
    public string Booking => FormattableString.Invariant($"{Society} / {Section.Code} · {Section.Hall} · {Day:yyyy-MM-dd} · {Section.Price:G29}");
    public string Report(SectionEntry status) =>
        FormattableString.Invariant($"{Section.Code} v {Section.Opponent} · {Home}–{Away} · {Gate} · {status}");
}

public sealed record SectionPass(string Society, string Section, Guid Match, DateOnly Day, DateOnly Bought,
    SectionGame Game, decimal Cost, int Hours, Guid Payment, EventId Receipt)
{
    public const string Charge="Sporting society ticket";
    public const string Ordered="SectionTicketPaid";
    public const string Played="SectionTicketSettled";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SectionReport? Result { get; init; }
}

public sealed record SectionReport(SectionEntry Entry,int Home,int Away,int Gate,EventId Record);

public sealed partial class WorldState
{
    // Campaign option. Existing orders and attendance are facts, independent of publicity.
    public DateOnly? SectionsPausedOn { get; private set; }

    public void SetSectionPause(DateOnly? day)
    {
        if (day is { } paused && (paused==DateOnly.MinValue || paused>CurrentDate ||
            !Clubs.Keys.Any(id=>SportingSociety.For(this,id)!=null) ||
            SectionPrints.Any(p=>p.Ordered>paused) || Career?.SectionPasses?.Any(p=>p.Bought>paused)==true ||
            Career?.SectionFriends?.Any(e=>e.Day>paused)==true))
            throw new InvalidOperationException("The section calendar cannot be suspended before an existing booking or exchange.");
        SectionsPausedOn=day;
    }

    // Every outstanding obligation was booked inside the 35-day window.
    public bool CanHaveSectionBooking(DateOnly day) => SectionsPausedOn is not { } since ||
        day.DayNumber-since.DayNumber<=SportingSociety.Window;
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<SectionPass>? SectionPasses { get; set; }
    public SectionPass? SocietyDay(DateOnly day) => SectionPasses?.FindLast(p=>p.Day==day);
}
