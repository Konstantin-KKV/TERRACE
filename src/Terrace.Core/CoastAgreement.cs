using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public enum CoastStart { None, Partnership, Application, Suspended, Interrupted }
public enum DiplomaticContact { Strained, Routine, Cooperative }
public enum VisitorRule { Closed, Permit, Facilitated }

// Fictional, bilateral and symmetric. A national-team fixture at home has
// separate jurisdiction. An approved match is distinct from a new trip.
public sealed record CoastAgreement(CountryId Origin,CountryId Partner,DateOnly Issued,DateOnly Effective,
    EventId Record,EventId? Previous,EventId OriginMandate,EventId PartnerMandate,CoastStart Opening,
    DiplomaticContact Contact,VisitorRule Entry,bool ClubAccord,int CompletedExchanges)
{
    public const string Source = "TwoCoastsReview";
    public const int NoticeDays = 7, PermitDays = 5;
    public const string Frozen = "The associations have paused new club exchanges.";
    public const string Closed = "New exchange visits are temporarily unavailable.";
    public const string Notice = "The announced pause will apply by the date of travel.";
    public const string TooLate = "Visitor clearance requires an application five days before the fixture.";

    public decimal Fee(InternationalProgramKind kind) => Entry != VisitorRule.Permit ? 0m : kind switch
    {
        InternationalProgramKind.VisitAbroad => 18m, InternationalProgramKind.HostExchange => 12m, _ => 0m
    };

    public int Processing(InternationalProgramKind kind) => Entry != VisitorRule.Permit ? 0 : kind switch
    {
        InternationalProgramKind.VisitAbroad => 4, InternationalProgramKind.HostExchange => 3, _ => 0
    };

    public HistoricalEvent Paper()
    {
        List<Guid> refs = [Origin.Value,Partner.Value,OriginMandate.Value,PartnerMandate.Value];
        if (Previous is { } last) refs.Add(last.Value);
        return new(Record,Issued,Source,FormattableString.Invariant(
            $"Fictional Two Coasts agreement · {Contact} · {Entry} · club accord {(ClubAccord ? "active" : "paused")} from {Effective:yyyy-MM-dd}. Previously issued bookings stand."),
            refs) { Provenance = DataProvenance.Simulated };
    }

    private static EventId Key(EventId left,EventId right,CoastStart opening)
    {
        var title = $"terrace/two-coasts/v1/{left.Value}/{right.Value}/{opening}";
        return new(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(title)).AsSpan(0,16)));
    }

    public static CoastAgreement Start(CoastStart opening,NationalInstitutionalProfile left,NationalInstitutionalProfile right)
    {
        var (contact,entry,active) = opening switch
        {
            CoastStart.Partnership => (DiplomaticContact.Cooperative,VisitorRule.Facilitated,true),
            CoastStart.Application => (DiplomaticContact.Routine,VisitorRule.Permit,true),
            CoastStart.Suspended or CoastStart.Interrupted => (DiplomaticContact.Strained,VisitorRule.Closed,false),
            _ => throw new ArgumentOutOfRangeException(nameof(opening))
        };
        return new(left.Country,right.Country,left.On,left.On,Key(left.Record,right.Record,opening),null,
            left.Record,right.Record,opening,contact,entry,active,0);
    }

    public CoastAgreement Review(int seed,NationalInstitutionalProfile left,NationalInstitutionalProfile right,int completed)
    {
        var on = left.On;
        int Draw(int key) => AccessReview.Draw(seed,Origin,on,8800+key,100);
        static int Support(NationalInstitutionalProfile p) => p.Priority() switch
        {
            PublicPriority.Interim => -12, PublicPriority.Oversight => -7, PublicPriority.Consultation => 8, _ => 0
        };
        int pressure = Support(left)+Support(right)+(left.Stability+right.Stability-100)/6;
        int movement = Math.Clamp((left.Charter.Volatility+right.Charter.Volatility)/3+
            (left.Change == PublicChange.NewTerm || right.Change == PublicChange.NewTerm ? 18 : 0),10,76);
        int delta = Draw(1)<movement ? (Draw(2)<Math.Clamp(50+pressure,16,84) ? 1 : -1) : 0;
        var contact = (DiplomaticContact)Math.Clamp((int)Contact+delta,0,2);
        // Migration and the association make separate decisions. A frozen
        // sporting agreement can outlast normalization and vice versa.
        int climate = contact switch { DiplomaticContact.Strained => -26, DiplomaticContact.Cooperative => 26, _ => 0 };
        int travel = Draw(3)<Math.Clamp(movement+12,20,78) ? (Draw(4)<50+climate ? 1 : -1) : 0;
        var entry = (VisitorRule)Math.Clamp((int)Entry+travel,0,2);
        int continuity = Math.Min(18,completed*6);
        bool active = ClubAccord ? Draw(5)>=Math.Clamp(13-climate/2-continuity,2,45)
            : Draw(6)<Math.Clamp(28+climate+continuity,5,80);
        return new(Origin,Partner,on,on.AddDays(NoticeDays),Key(left.Record,right.Record,Opening),Record,
            left.Record,right.Record,Opening,contact,entry,active,completed);
    }
}

public sealed record CoastHold(string Reason, CoastAgreement Source, CoastAgreement? Reopening);

public sealed partial class WorldState
{
    public List<CoastAgreement> CoastAgreements { get; } = new();

    public CoastAgreement? CoastOn(DateOnly day,DateOnly? knownBy = null) =>
        CoastAgreements.LastOrDefault(r => r.Effective <= day && r.Issued <= (knownBy ?? CurrentDate));

    public int CoastVisits(DateOnly from,DateOnly until) => InternationalPrograms.Count(p =>
        p.Kind != InternationalProgramKind.NationalMatch && p.Outcome is { Participants.Count: >0 } result &&
        result.On >= from && result.On < until);

    public void PublishCoastAgreement(CoastAgreement report)
    {
        CoastAgreements.Add(report);
        History.Add(report.Paper());
    }

    // Use only terms published by purchase. A permit at either end of the
    // notice period matters. Its source also identifies the paper to show.
    public CoastAgreement? CoastPermitSource(DateOnly booked,DateOnly scheduled) =>
        CoastOn(booked,booked) is {Entry:VisitorRule.Permit} current ? current :
        CoastOn(scheduled,booked) is {Entry:VisitorRule.Permit} upcoming ? upcoming : null;

    public bool CoastPermit(DateOnly booked,DateOnly scheduled) => CoastPermitSource(booked,scheduled) != null;

    public string? CoastProgramBlock(DateOnly agreed,DateOnly scheduled) =>
        CoastHoldAt(agreed,scheduled)?.Reason;

    // The association can stop new invitations independently of entry rules.
    // Cite the applicable decision and only a reopening already announced.
    public CoastHold? CoastHoldAt(DateOnly agreed, DateOnly scheduled)
    {
        if (CoastOn(agreed,agreed) is not { } today) return null;
        if (today.Opening==CoastStart.Interrupted && (Homecoming==null || agreed<Homecoming.FirstMatch()))
            return new(InterruptedSeason.Unavailable,today,null);
        if (!today.ClubAccord || today.Entry == VisitorRule.Closed)
        {
            var next=CoastAgreements.FirstOrDefault(c=>c.Issued<=agreed && c.Effective>agreed &&
                c.ClubAccord && c.Entry!=VisitorRule.Closed);
            return new(!today.ClubAccord ? CoastAgreement.Frozen : CoastAgreement.Closed,today,next);
        }
        var future = CoastOn(scheduled,agreed);
        if (future?.ClubAccord == false) return new(CoastAgreement.Frozen,future,null);
        if (future?.Entry == VisitorRule.Closed) return new(CoastAgreement.Notice,future,null);
        return null;
    }

    // Only at purchase. The terms of an earlier paid travel order are
    // retained even if the group later chooses a voluntary withdrawal.
    public string? CoastTravelBlock(ClubId traveller,Fixture fixture,DateOnly booked)
    {
        if (fixture.Kind != FootballFixtureKind.InternationalClubFriendly || CoastAgreements.Count == 0 ||
            CountryOf(traveller)?.Id is not { } from || CountryOf(fixture)?.Id is not { } to || from == to ||
            CoastOn(booked,booked) is not { } current || !((current.Origin == from && current.Partner == to)
                || (current.Partner == from && current.Origin == to))) return null;
        if (current.Entry == VisitorRule.Closed) return CoastAgreement.Closed;
        var known = CoastOn(fixture.Date,booked);
        if (known?.Entry == VisitorRule.Closed) return CoastAgreement.Notice;
        if (CoastPermit(booked,fixture.Date) &&
            fixture.Date.DayNumber-booked.DayNumber < CoastAgreement.PermitDays) return CoastAgreement.TooLate;
        return null;
    }
}
