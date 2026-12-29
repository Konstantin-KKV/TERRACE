using Terrace.Core;

namespace Terrace.Application;

public enum AnnualChangeKind { Entry, Exit, Role, Control, Artwork, Unclassified }

public sealed record AnnualChange(DateOnly Day,EventId Record,AnnualChangeKind Kind,CharacterId? Person = null,int Count = 1)
{
    public StandMinute? Hearing { get; init; }
}

public sealed partial class SupporterYearbook
{
    private readonly Dictionary<int,List<AnnualChange>> _changes = [];
    public IReadOnlyList<AnnualChange> GroupChanges(int year) =>
        _changes.TryGetValue(year,out var rows) ? rows : [];

    private void AddChange(AnnualChange item)
    {
        if (!_changes.TryGetValue(item.Day.Year,out var rows)) _changes.Add(item.Day.Year,rows = []);
        rows.Add(item);
    }

    private void IndexMovement(WorldState world,OrganizationId group,HistoricalEvent row)
    {
        // Related ids identify the roster. A speaker's connection with a different
        // group does not entitle it to include the event in its own totals.
        if (row.Type is "LeadershipSuccession" or "PolicySettled" or "OrganizationSplit" or "BranchFounded")
        {
            AddChange(new(row.Date,row.Id,AnnualChangeKind.Control));
            if (row.Type == "BranchFounded" && row.RelatedEntityIds.ElementAtOrDefault(1) == group.Value)
            {
                var founders = row.RelatedEntityIds.Skip(2).Distinct().Count(id => world.Characters.ContainsKey(new CharacterId(id)));
                if (founders > 0) Record(AnnualChangeKind.Entry,null,founders);
            }
            return;
        }
        // Every away shortage departure writes the ordinary status event too.
        // Count that event once. A declined application is not the loss of a member.
        if (row.Type is not ("MemberRecruited" or "MembershipChanged" or "MemberTransferredToBranch")) return;
        var ids = row.RelatedEntityIds;
        if (ids.ElementAtOrDefault(1) != group.Value || !world.Characters.ContainsKey(new CharacterId(ids.First()))) return;
        var who = new CharacterId(ids.First());
        if (row.Type == "MemberRecruited") Record(AnnualChangeKind.Entry,who);
        else if (row.Type == "MemberTransferredToBranch") Record(AnnualChangeKind.Exit,who);
        else if (RosterTransition.Read(row) is not { } change) Record(AnnualChangeKind.Unclassified,who);
        else if (change.From == MembershipStatus.Candidate)
        {
            if (change.To == MembershipStatus.RegularMember) Record(AnnualChangeKind.Entry,who);
        }
        else Record(WorldState.IsCurrentMember(change.To) ? AnnualChangeKind.Role : AnnualChangeKind.Exit,who);

        void Record(AnnualChangeKind kind,CharacterId? person,int count = 1)
        {
            AddChange(new(row.Date,row.Id,kind,person,count));
        }
    }

    private void SummarizeChanges()
    {
        foreach (var (year,rows) in _changes)
        {
            if (!_totals.TryGetValue(year,out var totals)) _totals.Add(year,totals = new());
            rows.Sort((a,b) => a.Day != b.Day ? b.Day.CompareTo(a.Day) : a.Record.Value.CompareTo(b.Record.Value));
            foreach (var entry in rows)
                switch (entry.Kind)
                {
                    case AnnualChangeKind.Entry: totals.Admissions += entry.Count; break;
                    case AnnualChangeKind.Exit: totals.Departures += entry.Count; break;
                    case AnnualChangeKind.Role: totals.Duties++; break;
                    case AnnualChangeKind.Unclassified: totals.UnknownRoster = true; break;
                    case AnnualChangeKind.Artwork: totals.Creative++; break;
                }
        }
    }
}
