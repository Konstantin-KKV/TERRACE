using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void CheckCharterReply(WorldState w, CharterMotion m, int version)
    {
        if (m.Reply is not {} response)
        {
            if (m.Seats.Any(s=>s.Ground==CharterVoice.Stand)) throw new InvalidDataException("A vote lacks its supporting match.");
            return;
        }
        var prior=w.CharterMotions.LastOrDefault(x=>x.Owner==m.Owner);
        if (version<CharterReplyVersion || prior==null ||
            !CharterReply.Returns(prior,m.Owner,m.Chair,m.To,m.Submitted) || prior.Paper().Id!=response.Previous ||
            response.Confidence is <0 or >100 || response.Reserve<0 ||
            (response.Display==null)!=(response.Party==null) ||
            response.Unanswered!=(m.Approved()?0:CharterReply.Repeated(prior,m.Seats).Count()))
            throw new InvalidDataException("Invalid repeated charter request.");
        var backed=m.Seats.Where(s=>s.Ground==CharterVoice.Stand).ToList();
        if (backed.Count>0 && !response.Covered()) throw new InvalidDataException("Unfunded support record.");
        if (response.Display==null) return;
        if (w.Choreographies.Find(c=>c.Outcome?.HistoryId==response.Display && c.OrganizationId==m.Owner && c.Cost>0) is not
                { Outcome:{Result:ChoreographyResult.Complete} performance } art ||
            performance.ResolvedOn<=prior.Submitted || performance.ResolvedOn>m.Submitted ||
            !performance.OrganizerParticipants.Contains(m.Chair) ||
            w.MatchdayPlans.Find(p=>p.OrganizationId==m.Owner && p.FixtureId==art.FixtureId && p.Cost>0 &&
                p.Outcome?.HistoryId==response.Party)?.Outcome is not {} party ||
            party.LeftBehind.Count!=0 || party.ResolvedOn!=performance.ResolvedOn ||
            !performance.OrganizerParticipants.All(party.Attendees.Contains) ||
            backed.Any(s=>!performance.OrganizerParticipants.Contains(new CharacterId(s.Member)) ||
                !prior.Seats.Any(old=>old.Member==s.Member && !old.Consents())))
            throw new InvalidDataException("The repeat ballot cites the wrong crew or paid attendance.");
    }

    private static void RestoreCharters(WorldState w, int version, List<CharterMotion>? entries)
    {
        var papers = w.History.Where(h=>h.Type is CharterMotion.Adopted or CharterMotion.Declined or CharterMotion.Lapsed ||
            h.Type==CharterMotion.Applied && h.RelatedEntityIds.Count>1).ToLookup(h=>h.Id);
        if (version==CharterReplyVersion && entries?.Any(m=>m?.Reply!=null)!=true)
            throw new InvalidDataException("A repeated motion requires a prior roll.");
        if (entries is not {Count:>0})
        {
            if (papers.Count!=0 || version==CharterMotionVersion)
                throw new InvalidDataException("A charter record has no motion.");
            return;
        }
        if (version<CharterMotionVersion) throw new InvalidDataException("This format cannot store a charter review.");
        var used = new HashSet<EventId>();
        var next = new Dictionary<OrganizationId,GovernanceKind>();
        var earliest = new Dictionary<OrganizationId,DateOnly>();
        var day = DateOnly.MinValue;
        foreach (var m in entries)
        {
            if (m==null || !w.Organizations.ContainsKey(m.Owner) || !w.Characters.ContainsKey(m.Chair) ||
                m.Submitted==default || m.Submitted<day || m.Submitted>w.CurrentDate || m.Submitted<earliest.GetValueOrDefault(m.Owner) ||
                !Enum.IsDefined(m.From) || !Enum.IsDefined(m.To) || m.From==m.To ||
                m.Number!=w.CharterMotions.Count+1 || next.GetValueOrDefault(m.Owner,m.From)!=m.From ||
                m.Seats is not {Length:>0} || m.Seats.Any(s=>s==null || !w.Characters.ContainsKey(new(s.Member)) ||
                    !Enum.IsDefined(s.Ground) || (s.Ground==CharterVoice.Sponsor)!=(s.Member==m.Chair.Value)) ||
                m.Seats.Count(s=>s.Ground==CharterVoice.Sponsor)!=1 || m.Seats.Select(s=>s.Member).Distinct().Count()!=m.Seats.Length ||
                m.From==GovernanceKind.SingleLeader && m.Seats.Length!=1 ||
                m.Immediate && m.Support()!=m.Seats.Length ||
                m.Submitted.DayNumber>DateOnly.MaxValue.DayNumber-CharterMotion.Notice)
                throw new InvalidDataException("Invalid charter roll or sequence.");
            CheckCharterReply(w,m,version);
            var paper = m.Paper();
            if (!used.Add(paper.Id) || papers[paper.Id].ToArray() is not [var record] ||
                record.Date!=paper.Date || record.Description!=paper.Description || record.Type!=paper.Type ||
                record.RestrictedTo is not {Count:1} || !record.RestrictedTo.Contains(m.Owner) ||
                !record.RelatedEntityIds.SequenceEqual(paper.RelatedEntityIds) ||
                (m.Approved() && m.Due()<=w.CurrentDate)!=(m.Closed!=null))
                throw new InvalidDataException("A charter ballot has lost its dated evidence.");
            if (m.Closed is {} end)
            {
                bool applied = end.Reason==CharterEnd.Applied;
                if (!Enum.IsDefined(end.Reason) || !used.Add(end.Record) || papers[end.Record].ToArray() is not [var result] ||
                    !result.RelatedEntityIds.SequenceEqual([m.Owner.Value,paper.Id.Value]) || result.Date!=m.Due() ||
                    result.Type!=(applied ? CharterMotion.Applied : CharterMotion.Lapsed) ||
                    (!applied && (result.RestrictedTo is not {Count:1} || !result.RestrictedTo.Contains(m.Owner) ||
                    result.Description!=$"The proposed change to {m.To} lapsed ({end.Reason}).")))
                    throw new InvalidDataException("Invalid charter implementation.");
            }
            day=m.Submitted;
            next[m.Owner]=m.Closed?.Reason==CharterEnd.Applied ? m.To : m.From;
            earliest[m.Owner]=m.Due();
            w.CharterMotions.Add(m);
        }
        if (next.Any(pair=>w.Organizations[pair.Key].Governance!=pair.Value) || used.Count!=papers.Count)
            throw new InvalidDataException("The operating charter disagrees with the roll.");
    }
}
