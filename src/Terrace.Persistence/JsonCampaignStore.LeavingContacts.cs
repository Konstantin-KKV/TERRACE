using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateDepartures(WorldState world,int version)
    {
        var dissent = world.Career?.Commitments.Any(a=>a.Reason==DepartureReason.Mandate)==true;
        if (version == DissentVersion && !dissent || dissent && version < DissentVersion)
            throw new InvalidDataException("A contested departure requires the matching format.");
        var rows=world.History.Where(h=>h.Type==DepartureNote.Evidence).ToList();
        if(world.Career is not { } c || !c.Commitments.Any(a=>a.Reason!=null))
        {
            if(version==DepartureVersion || rows.Count!=0)
                throw new InvalidDataException("A private departure note lost its resignation.");
            return;
        }
        foreach(var exit in c.Commitments.Where(a=>a.Reason!=null))
        {
            if(version<DepartureVersion || exit.Kind!=CareerCommitmentKind.Resign ||
                !Enum.IsDefined(exit.Reason!.Value) || world.MembershipCandidacies.Any(b=>b.OrganizationId==exit.OrganizationId &&
                b.CharacterId==c.CharacterId && b.Status==CandidacyStatus.Declined && b.ResolvedOn==exit.On))
                throw new InvalidDataException("Invalid reason or former member.");
            EventId? minutes = null;
            if (exit.Reason == DepartureReason.Mandate)
            {
                if (exit.OrganizationId is not { } group ||
                    DepartureNote.Disagreed(world,group,exit.RecordId) is not { } decision)
                    throw new InvalidDataException("Missing personal dissent on the rule at departure.");
                minutes = decision;
            }
            var proof=DepartureNote.Entry(c,exit,minutes);
            if(rows.RemoveAll(h=>h.Id==proof.Id && h.Date==exit.On && h.Description==proof.Description &&
                h.RestrictedTo is {Count:0} && h.Provenance==proof.Provenance &&
                h.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))!=1)
                throw new InvalidDataException("Private departure reason changed.");
        }
        if(rows.Count!=0) throw new InvalidDataException("Unlinked departure reason.");
    }

    private static void ValidateLeavingContacts(WorldState world,int version)
    {
        var proof=world.History.Where(h=>h.Type is LeavingContact.Evidence or LeavingContact.Thanks).ToArray();
        if(world.Career?.Farewells is not {Count:>0} replies)
        {
            if(version==LeavingVersion || world.Career?.Farewells!=null || proof.Length!=0)
                throw new InvalidDataException("A former contact is missing its reply.");
            return;
        }
        var c=world.Career;
        if(version<LeavingVersion || replies.Any(r=>r==null) || replies.Sum(r=>r.ThankGroup?2:1)!=proof.Length)
            throw new InvalidDataException("Invalid leaving contact format or public copy count.");
        var seen=new HashSet<EventId>();
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        int At(EventId id)=>order[id].Count()==1 ? order[id].First() : -1;
        var last=c.StartedOn;
        int n=0;
        void Require(HistoricalEvent expected)
        {
            var row=proof[n++];
            if(row.Type!=expected.Type || row.Id!=expected.Id || row.Date!=expected.Date ||
                row.Provenance!=expected.Provenance || row.Description!=expected.Description ||
                row.RestrictedTo==null || !row.RestrictedTo.SequenceEqual(expected.RestrictedTo!) ||
                !row.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("A response after leaving changed its origin or audience.");
        }
        foreach(var reply in replies)
        {
            var pos=At(proof[n].Id);
            if(reply.Day<=last || reply.Day>world.CurrentDate || !seen.Add(reply.Exit) || pos<0 ||
                c.Commitments.LastOrDefault(m=>m.Kind==CareerCommitmentKind.Resign && At(m.RecordId)<pos)
                    is not { } exit || exit.RecordId!=reply.Exit || At(reply.LastMeeting)<0 || At(reply.LastMeeting)>=At(reply.Exit))
                throw new InvalidDataException("The private line requires a prior meeting and a recent departure.");
            // A declaration later the very same day cannot change an earlier reply.
            var declaration=c.Port?.Change is { } change && At(change.Record)<pos && At(change.Record)>At(exit.RecordId)
                ? change.Record : (EventId?)null;
            var (offer,close)=LeavingContact.Contacts(c,exit,reply.Day).SingleOrDefault(x=>x.Record.Peer==reply.Peer);
            if(offer==null || (offer with {ThankGroup=reply.ThankGroup,Declaration=declaration})!=reply ||
                (reply.ThankGroup ? reply.Service==null || declaration!=null : !close))
                throw new InvalidDataException("No evidence for this former colleague or workshop credit.");
            Require(reply.Entry(c));
            if(reply.ThankGroup) Require(reply.Entry(c,true));
            last=reply.Day;
        }
    }
}
