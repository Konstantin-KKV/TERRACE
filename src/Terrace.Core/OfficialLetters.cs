using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public enum PressSubject { Display, Voices, Community, Succession }

/// <summary>Public facts only. A question is the paper's interpretation of a real shortfall.</summary>
public sealed record PublicBrief(EventId Source, OrganizationId Group, DateOnly Day, PressSubject Subject,
    int Participants, int Needed, bool Completed)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Question => !Completed;
    [System.Text.Json.Serialization.JsonIgnore]
    public string Facts => Subject == PressSubject.Succession ? "change of leadership" :
        FormattableString.Invariant($"{Subject} · {Participants} participants · {Needed} needed");
}

public sealed record OfficialStatement(EventId Id, OrganizationId Owner, CharacterId Signer, string Byline,
    DateOnly Issued, PublicBrief Subject, PublicBrief? Citation, int Reach, int NewReaders, int Audience)
{
    public const string Published = "OfficialStatement";
    public const string Reply = "OfficialReply";
    public const int Deadline = 14;
    public const int Interval = 7;
    public const int AudienceDays = 90;
    public const int DeliveryLimit = 32;

    public HistoricalEvent Receipt()
    {
        Guid[] links = [Owner.Value, Signer.Value, Subject.Source.Value, .. Citation is { } proof
            ? new[] { proof.Source.Value } : Array.Empty<Guid>()];
        var answer = Subject.Question ? "We fell short." : "We confirm the public record.";
        var reference = Citation == null ? "" : FormattableString.Invariant($" See {Citation.Day:yyyy-MM-dd} · {Citation.Facts}.");
        return new HistoricalEvent(Id, Issued, Subject.Question ? Reply : Published,
            FormattableString.Invariant($"{Byline} · {answer} {Subject.Day:yyyy-MM-dd} · {Subject.Facts}.{reference} Delivered to {Reach} readers."), links)
            { Provenance = DataProvenance.Simulated };
    }
}

// Delivery lists and the officer's appointment evidence never enter the public history.
public sealed record OfficialMail(OfficialStatement Statement, EventId? Appointment, CharacterId[] Delivered);

public sealed partial class WorldState
{
    public List<OfficialMail> OfficialLetters { get; } = [];
}

/// <summary>Reconstructs eligibility from settled outcomes at the moment an edition was signed.</summary>
public sealed class OfficialPressFile
{
    private sealed record Source(PublicBrief Brief, IReadOnlyCollection<CharacterId> Witnesses, int Position);
    private readonly Dictionary<EventId, Source> _sources = new();
    private readonly Dictionary<OrganizationId,List<(int Index, EventId Receipt, CharacterId? Officer)>> _offices = new();
    private readonly WorldState _world;

    public OfficialPressFile(WorldState world)
    {
        _world = world;
        var facts = new Dictionary<EventId, (PublicBrief Brief, Guid Activity, IReadOnlyCollection<CharacterId> People)>();
        foreach (var p in world.ChantPlans)
            if (p.Outcome is { } chant)
                facts[chant.HistoryId] = (new(chant.HistoryId, p.OrganizationId, chant.PerformedOn, PressSubject.Voices,
                    chant.Voices.Count, p.RequiredVoices, chant.Performance == ChantPerformance.Coordinated), p.Id.Value, chant.Voices);
        foreach (var p in world.Choreographies)
            if (p.Outcome is { } display)
                facts[display.HistoryId] = (new(display.HistoryId, p.OrganizationId, display.ResolvedOn, PressSubject.Display,
                    display.Participants, p.MinimumParticipants, display.Result == ChoreographyResult.Complete), p.Id.Value,
                    [.. display.OrganizerParticipants, .. display.PartnerParticipants]);
        foreach (var p in world.CommunityEvents)
            if (p.Outcome is { } work)
                facts[work.HistoryId] = (new(work.HistoryId, p.OrganizationId, work.Date, PressSubject.Community,
                    work.Participants.Count, p.RequiredParticipants, work.Result == CommunityEventResult.Completed), p.Id.Value, work.Participants);
        for (int i = 0; i < world.History.Count; ++i)
        {
            var h = world.History[i];
            if (h.Type is "LeadershipSuccession" or "LeadershipVacated" or OrganizationLifecycle.RevivedHistoryType
                or OrganizationLifecycle.DissolvedHistoryType)
            {
                var ids = h.RelatedEntityIds.ToArray();
                var revival = h.Type == OrganizationLifecycle.RevivedHistoryType;
                var group = new OrganizationId(ids.ElementAtOrDefault(h.Type.StartsWith("Leadership",StringComparison.Ordinal) ? 1 : 0));
                var officer = h.Type == "LeadershipSuccession" || revival
                    ? new CharacterId(ids.ElementAtOrDefault(revival ? 3 : 0)) : (CharacterId?)null;
                if (!_offices.TryGetValue(group, out var changes)) _offices[group] = changes = [];
                changes.Add((i, h.Id, officer));
                if (h.Type == "LeadershipSuccession" && h.RestrictedTo == null && officer is { } lead && world.Characters.ContainsKey(lead))
                    _sources[h.Id] = new(new(h.Id,group,h.Date,PressSubject.Succession,0,0,true), [], i);
            }
            if (h.RestrictedTo != null || !facts.TryGetValue(h.Id, out var source)) continue;
            var expected = source.Brief.Subject switch
            {
                PressSubject.Display => "ChoreographyOutcome",
                PressSubject.Voices => "ChantPerformance",
                _ => "CommunityEventResolved"
            };
            if (h.Type == expected && h.Date == source.Brief.Day && h.RelatedEntityIds.FirstOrDefault() == source.Activity
                && h.RelatedEntityIds.ElementAtOrDefault(1) == source.Brief.Group.Value)
                _sources[h.Id] = new(source.Brief,source.People,i);
        }
    }

    public PublicBrief? Find(EventId id) => _sources.GetValueOrDefault(id)?.Brief;

    public IEnumerable<PublicBrief> Current(OrganizationId owner, DateOnly today) =>
        _sources.Values.Where(item => item.Brief.Group == owner && item.Brief.Day <= today
            && today.DayNumber - item.Brief.Day.DayNumber <= OfficialStatement.Deadline)
            .OrderByDescending(item => item.Brief.Question).ThenByDescending(item => item.Position).Select(item => item.Brief);

    public PublicBrief? Evidence(PublicBrief subject, DateOnly day, int before = int.MaxValue) =>
        _sources.Values.Where(s => s.Position < before && s.Brief.Group == subject.Group
            && s.Brief.Source != subject.Source && s.Brief.Completed && s.Brief.Subject != PressSubject.Succession
            && s.Brief.Day <= day && day.DayNumber - s.Brief.Day.DayNumber < OfficialStatement.AudienceDays)
            .OrderByDescending(s => s.Brief.Subject == subject.Subject).ThenByDescending(s => s.Position)
            .Select(s => s.Brief).FirstOrDefault();

    private IEnumerable<OfficialMail> Recent(OrganizationId owner, DateOnly day) =>
        _world.OfficialLetters.Where(m => m.Statement.Owner == owner && m.Statement.Issued <= day
            && day.DayNumber - m.Statement.Issued.DayNumber < OfficialStatement.AudienceDays);

    // On load the repository passes only previously validated letters, in publication order.
    // The history offset also excludes later outcomes or appointments on the same day.
    public OfficialMail? Compose(OrganizationId owner, CharacterId signer, EventId subject, EventId? reference,
        DateOnly day, int before = int.MaxValue)
    {
        if (!_world.Organizations.TryGetValue(owner, out var group) || !_world.Characters.TryGetValue(signer, out var lead)
            || lead.ClubAffinity != group.ClubId || !_sources.TryGetValue(subject, out var source)
            || source.Brief.Group != owner || source.Position >= before || day > _world.CurrentDate || day < source.Brief.Day
            || day.DayNumber - source.Brief.Day.DayNumber > OfficialStatement.Deadline) return null;
        var offices = _offices.GetValueOrDefault(owner);
        var appointment = offices?.LastOrDefault(c => c.Index < before);
        if (appointment is { } a && a.Receipt != default && a.Officer != signer) return null;
        if ((offices == null || offices.All(c => c.Index < before)) && group.LeaderId != signer) return null;
        EventId? mandate = appointment is { } last && last.Receipt != default ? last.Receipt : null;
        PublicBrief? citation = reference == null ? null : Evidence(source.Brief, day, before);
        if (citation?.Source != reference) return null;
        var previous = Recent(owner,day).ToList();
        if (previous.Any(m => m.Statement.Subject.Source == subject ||
                day.DayNumber - m.Statement.Issued.DayNumber < OfficialStatement.Interval)) return null;

        // Witnesses receive a local update. A linked success brings that project's
        // readers too. Only a series backed by completed work retains a wider readership.
        var prior = previous.SelectMany(m => m.Delivered).ToHashSet();
        var witnesses = source.Witnesses.Where(id => id != signer).Distinct().OrderBy(id => id.Value);
        var cited = citation == null ? Array.Empty<CharacterId>() : _sources[citation.Source].Witnesses;
        int verifiedEditions = previous.Count(m => m.Statement.Citation != null ||
            m.Statement.Subject is { Completed: true, Subject: not PressSubject.Succession });
        var continuing = prior.Where(id => id != signer).OrderBy(id => id.Value).Take(Math.Min(8, verifiedEditions * 2));
        var readers = witnesses.Concat(cited.OrderBy(id => id.Value)).Concat(continuing)
            .Where(id => id != signer).Distinct().Take(OfficialStatement.DeliveryLimit).ToArray();
        int added = readers.Count(id => !prior.Contains(id));
        var former = _world.RegionalBranches.FirstOrDefault(b => b.BranchOrganizationId == owner)?.Split;
        var name = former != null && _world.History.FindIndex(h => h.Id == former.HistoryId) >= before
            ? former.FormerName : group.Name;
        var byline = $"{name} · {lead.Name}";
        var envelope = FormattableString.Invariant($"terrace/statement/v1/{owner.Value:N}/{signer.Value:N}/{mandate?.Value:N}/{subject.Value:N}/{reference?.Value:N}/{day.DayNumber}/{byline}/")
            + string.Join("/",readers.Select(id => id.Value.ToString("N")));
        var record = new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(envelope)).AsSpan(0,16)));
        return new(new(record,owner,signer,byline,day,source.Brief,citation,readers.Length,added,prior.Count + added),mandate,readers);
    }
}
