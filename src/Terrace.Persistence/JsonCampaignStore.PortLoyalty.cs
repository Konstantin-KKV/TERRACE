using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePortLoyalty(WorldState world,int version)
    {
        var trail=world.History.Where(h=>PortLoyalty.Private(h.Type)).ToArray();
        if (world.Career is not {Port:{ } story} who)
        {
            if (version==LoyaltyVersion || trail.Length!=0)
                throw new InvalidDataException("A private Northport story is missing.");
            return;
        }
        int Position(EventId id)=>world.History.FindIndex(h=>h.Id==id);
        bool Proof(HistoricalEvent actual,HistoricalEvent expected)=>actual.Id==expected.Id &&
            actual.Id.Value!=Guid.Empty && actual.Type==expected.Type && actual.Date==expected.Date &&
            actual.RestrictedTo is {Count:0} && actual.Provenance==expected.Provenance &&
            actual.Description==expected.Description && actual.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds);
        var actor=who.CharacterId;
        if (version<LoyaltyVersion || world.NorthportLease is not { Ruling.Renewed:false } file ||
            story.Original!=file.Club || story.Ruling!=file.Ruling.Id || story.LastMatch!=file.Fixture ||
            story.Gathering<file.Hearing() || story.Gathering<who.StartedOn || story.Gathering>world.CurrentDate ||
            world.Characters[actor].ClubAffinity!=story.Original || trail.Length!=(story.Change==null ? 1 : 2) ||
            !Proof(trail[0],story.Entry(actor,false)) || Position(file.Ruling.Id)>=Position(story.Memory))
            throw new InvalidDataException("The private meeting must follow the actual club dissolution.");
        if (story.Change is not { } choice) return;
        if (choice.Day<=story.Gathering || choice.Day>world.CurrentDate || world.ClubDissolved(choice.Next,choice.Day) ||
            !Proof(trail[1],story.Entry(actor,true)) ||
            world.PortRegistrations.SingleOrDefault(r=>r.Record==choice.Filing && r.Club==choice.Next) is not { } charter ||
            charter.Filed>choice.Day || Position(charter.Record)>=Position(choice.Record) ||
            world.Organizations.Values.Any(g=>g.ClubId!=choice.Next && g.Members.TryGetValue(actor,out var status) &&
                WorldState.IsCurrentMember(status)) ||
            who.Commitments.Any(c=>c.Kind==CareerCommitmentKind.Retire && Position(c.RecordId)<Position(choice.Record)) ||
            world.MembershipCandidacies.Any(c=>c.CharacterId==actor && c.OrganizationId==charter.Group &&
                (c.NominatedOn<choice.Day || Position(c.NominationHistoryId)<=Position(choice.Record))))
            throw new InvalidDataException("An allegiance needs the chosen club's registration and a separate membership.");
    }
}
