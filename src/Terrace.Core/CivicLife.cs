using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public enum PublicChange { Opening, Continuity, OpeningUp, Tightening, Caretaker, Renewed, NewTerm }
public enum PublicPriority { Consultation, Administration, Oversight, Interim }

// These dimensions and the opening cabinet are scenario draws, never inferred
// from real political systems, nationality or a character's stated beliefs.
// Preset retains the original draws and serialization. A reform review can
// move in either direction. Frequency never chooses which option wins.
public enum CivicRate { Preset, Low, Standard, High }
public sealed record CivicCharter(AccessClimate Pace,int Continuity,int Reform,int Volatility,int Participation)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public CivicRate Reviews { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public CivicRate Swings { get; init; }
    public bool Custom()=>Reviews!=CivicRate.Preset || Swings!=CivicRate.Preset;
}
public sealed record PublicSignals(int DisruptedDays,int Meetings,int Understaffed,int Culture,int Admissions,int Unserved);
public sealed record PublicMood(int Trust,int Culture,int Voice);

public sealed record NationalInstitutionalProfile(CountryId Country,DateOnly On,EventId Record,EventId? Previous,
    CivicCharter Charter,int Cabinet,DateOnly Since,int Stability,int Consultation,PublicMood Mood,
    PublicSignals Signals,PublicChange Change)
{
    public const string Source = "FictionalCivicReview";
    public static bool Due(DateOnly date) => date.Month == 10 && date.Day == 1;
    public PublicPriority Priority() => Change == PublicChange.Caretaker ? PublicPriority.Interim :
        Consultation > 57 ? PublicPriority.Consultation : Consultation < 43 ? PublicPriority.Oversight : PublicPriority.Administration;

    // The opening cabinet has not issued a filing rule yet. Each October
    // publication replaces the previous notice for new public readings only.
    public const int LocalReadingDays = 2;
    public const int OpenPreparation = 2;
    public const int LongestExtension = 3;
    public const int LongestReading = LocalReadingDays + OpenPreparation + LongestExtension;
    public int ReadingDays() => LocalReadingDays + OpenPreparation + ReadingExtension();
    public int ReadingExtension() => Change == PublicChange.Opening ? 0 : Priority() switch
    {
        PublicPriority.Oversight => 2,
        PublicPriority.Interim => LongestExtension,
        _ => 0
    };

    public HistoricalEvent Announcement() => new(Record,On,Source,
        FormattableString.Invariant($"Fictional civic chronicle · cabinet {Cabinet} · {Change} · {Priority()} · {On:yyyy-MM-dd}. No change to admission rules by this announcement."),
        Previous is { } prior ? [Country.Value,prior.Value] : [Country.Value]) { Provenance = DataProvenance.Simulated };

    // Separate from the identifiers and draws used for club finances, recruitment
    // and results. The only sporting consequence passes through an actual hearing.
    private static EventId Key(CountryId country,DateOnly on,int seed)
    {
        var key = FormattableString.Invariant($"terrace/public/v1/{country.Value}/{on.DayNumber}/{seed}");
        return new(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0,16)));
    }

    public static NationalInstitutionalProfile Opening(CountryId country,DateOnly on,int seed,AccessClimate pace,
        CivicRate reviews=CivicRate.Preset,CivicRate swings=CivicRate.Preset)
    {
        if (!Enum.IsDefined(reviews)) throw new ArgumentOutOfRangeException(nameof(reviews));
        if (!Enum.IsDefined(swings)) throw new ArgumentOutOfRangeException(nameof(swings));
        if (!Enum.IsDefined(pace)) throw new ArgumentOutOfRangeException(nameof(pace));
        int Draw(int key,int count) => AccessReview.Draw(seed,country,on,8600+key,count);
        int rate = pace switch { AccessClimate.Volatile => 18, AccessClimate.Deliberate => -18, _ => 0 };
        int variability=swings switch { CivicRate.Preset=>rate, CivicRate.Low=>-18, CivicRate.High=>18, _=>0 };
        var charter = new CivicCharter(pace,32+Draw(1,46)-rate,25+Draw(2,51),24+Draw(3,43)+variability,23+Draw(4,55))
            {Reviews=reviews,Swings=swings};
        return new(country,on,Key(country,on,seed),null,charter,1,on,Math.Clamp(charter.Continuity+Draw(5,25)-12,10,95),
            charter.Participation,new(36+Draw(6,29),36+Draw(7,29),36+Draw(8,29)),new(0,0,0,0,0,0),PublicChange.Opening);
    }

    public NationalInstitutionalProfile Review(int seed,DateOnly date,PublicSignals signals)
    {
        int Draw(int key,int count) => AccessReview.Draw(seed,Country,date,8640+key,count);
        int Weather(int key) => Draw(key,7 + Charter.Volatility/8) - (7 + Charter.Volatility/8)/2;
        static int Within(int value) => Math.Clamp(value,5,95);
        int disruption = Math.Min(15,(signals.DisruptedDays+2)/3);
        int excluded = (int)(12L*signals.Unserved/Math.Max(1L,(long)signals.Admissions+signals.Unserved));
        int welcome = Math.Min(9,signals.Meetings*3);
        int setbacks = Math.Min(9,signals.Understaffed*3);
        // Attitudes are separate series. With sparse evidence the previous
        // survey and independent, bounded local conditions carry more weight.
        int trust = Within(Mood.Trust+(Stability-Mood.Trust)/6+Weather(1)-disruption-excluded/2+welcome/3);
        int culture = Within(Mood.Culture+(50-Mood.Culture)/7+Weather(2)+Math.Min(12,signals.Culture*4)-disruption/3);
        int voice = Within(Mood.Voice+(Consultation-Mood.Voice)/6+Weather(3)+welcome-setbacks+excluded/2);
        var mood = new PublicMood(trust,culture,voice);
        int stability = Within(Stability+(Charter.Continuity-Stability)/5+(trust-50)/8+Weather(4)-disruption-setbacks);
        int years = (date.DayNumber-Since.DayNumber)/365;
        int challenge = Math.Clamp(7+(60-stability)/3+(50-trust)/4+(Charter.Volatility-45)/4+
            Math.Min(18,years*2)+disruption,1,77);
        int direction = Math.Clamp(50+(Charter.Reform-50)/2+(voice-50)/2+(culture-50)/4+
            (Charter.Participation-Consultation)/3-disruption+excluded,9,91);
        bool challenged = Draw(5,100)<challenge;
        bool caretaker = Change != PublicChange.Caretaker && challenged && Draw(6,100)<Charter.Volatility;
        bool replace = Change == PublicChange.Caretaker ? Draw(7,100)<Math.Clamp(85-stability/2,30,85) :
            challenged && !caretaker && years>=1;
        int frequency=Charter.Reviews switch
        {
            CivicRate.Low=>10, CivicRate.Standard=>30, CivicRate.High=>55, _=>15+Charter.Volatility/3
        };
        bool pursue = replace || Draw(8,100)<frequency+Math.Abs(voice-50)/2;
        // An interim cabinet has no new mandate. A replacement can keep a
        // predecessor's priority. Movement is incremental and can reverse.
        int change = caretaker || !pursue ? 0 : (Draw(9,100)<direction ? 1 : -1)*(3+Draw(10,replace ? 17 : 8));
        int consultation = Within(Consultation+change);
        var phase = caretaker ? PublicChange.Caretaker : replace ? PublicChange.NewTerm :
            Change == PublicChange.Caretaker ? PublicChange.Renewed :
            consultation > Consultation ? PublicChange.OpeningUp : consultation < Consultation ? PublicChange.Tightening :
            PublicChange.Continuity;
        return new(Country,date,Key(Country,date,seed),Record,Charter,Cabinet+(replace ? 1 : 0),replace ? date : Since,
            stability,consultation,mood,signals,phase);
    }
}

public sealed partial class WorldState
{
    public List<NationalInstitutionalProfile> CivicLife { get; } = new();

    public NationalInstitutionalProfile? CivicOn(CountryId country,DateOnly day) =>
        CivicLife.LastOrDefault(p => p.Country == country && p.On <= day);

    public Guid[] ConsultationSources(ClubTransition policy,DateOnly opened) =>
        CivicOn(policy.CountryId,opened) is { } report
            ? [policy.Id.Value,policy.CountryId.Value,report.Record.Value] : [policy.Id.Value,policy.CountryId.Value];

    // Half-open interval. Today's match or later hearing can never leak back
    // into an earlier government review, including when a full save is replayed.
    public PublicSignals PublicEvidence(CountryId country,DateOnly from,DateOnly until)
    {
        bool InPeriod(DateOnly day) => from <= day && day < until;
        bool Local(OrganizationId id) => Organizations.TryGetValue(id,out var group) && CountryOf(group.ClubId)?.Id == country;
        var days = CrisisIn(country) is { } crisis ? Math.Max(0,Math.Min(crisis.RecoversOn.DayNumber,until.DayNumber)
            - Math.Max(crisis.StartsOn.DayNumber,from.DayNumber)) : 0;
        var events = CommunityEvents.Where(e => e.Outcome is { } outcome && InPeriod(outcome.Date) && Local(e.OrganizationId)).ToArray();
        var finished = events.Where(e => e.Outcome!.Result == CommunityEventResult.Completed).ToArray();
        var culture = finished.Count(e => e.Kind == CommunityEventKind.Culture)
            + FanzineIssues.Count(i => InPeriod(i.PublishedOn) && Local(i.OrganizationId));
        var domestic = Fixtures.Where(f => InPeriod(f.Date) && f.Result != null && f.Kind == FootballFixtureKind.Club &&
            CountryOf(f)?.Id == country).Select(f => f.Id).ToHashSet();
        var plans = MatchdayPlans.Where(p => p.Outcome != null && domestic.Contains(p.FixtureId)).ToArray();
        return new(days,finished.Length,events.Length-finished.Length,culture,
            plans.Sum(p => p.Outcome!.Attendance),plans.Sum(p => p.Outcome!.LeftBehind.Count));
    }

    public void PublishCivicReview(NationalInstitutionalProfile report)
    {
        CivicLife.Add(report);
        History.Add(report.Announcement());
    }
}
