using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePetitions(WorldState world,int version)
    {
        if (world.PolicyDisputes.Count==0) return;
        var entries=world.History.Where(h=>h.Type=="PolicyQuestionRaised").ToLookup(h=>h.Id);
        foreach (var q in world.PolicyDisputes)
        {
            var records=entries[q.RaisedHistoryId];
            if (q.Petition is not { } pair)
            {
                if(records.Any(r=>r.Description.StartsWith("Stand review · ",StringComparison.Ordinal)))
                    throw new InvalidDataException("A hearing lost its signatories.");
                continue;
            }

            var previous=world.PolicyDisputes.TakeWhile(other=>other.Id!=q.Id)
                .LastOrDefault(p=>TerraceMandate.IsPolicy(p) && p.OrganizationId==q.OrganizationId && p.SettledPosition!=null);
            var prior=world.History.FindIndex(h=>h.Id==pair.Previous);
            var position=world.History.FindIndex(h=>h.Id==q.RaisedHistoryId);
            bool Earlier(EventId id)
            {
                int i=world.History.FindIndex(h=>h.Id==id);
                return i>=0 && i<position;
            }
            bool Signed(CharacterId id)=>q.DeclaredStances.Any(s=>s.CharacterId==id && s.Position==pair.Side &&
                s.DeclaredOn==q.RaisedOn);
            if (version<StandPetitionVersion || !TerraceMandate.IsPolicy(q) || q.OrganizationId!=pair.Group ||
                pair.Side is not (PolicyPosition.For or PolicyPosition.Against) || pair.Second==pair.Proposer ||
                !Signed(pair.Second) || !Signed(pair.Proposer) || previous?.SettledHistoryId!=pair.Previous ||
                previous.SettledPosition==pair.Side || prior<0 || prior>=position ||
                !previous.DeclaredStances.Any(s=>s.CharacterId==pair.Second && s.Position==pair.Side) ||
                records.Count()!=1 || records.Single().Description!=pair.Caption() ||
                !records.Single().RelatedEntityIds.SequenceEqual(pair.References(q.Id)) ||
                world.Career is not { } hero || !pair.Met(hero,q.RaisedOn,Earlier) ||
                hero.Duties?.Any(d=>d.Kind==CareerDutyKind.TableQuestion && d.Group==pair.Group &&
                    d.Subject==q.Id.Value && d.Day==q.RaisedOn)!=true)
                throw new InvalidDataException("Invalid minority request or missing council minutes.");

            var opinion=hero.Descriptions?.FindLast(r=>r.View?.Topic==CivicTopic.PoliticalActivism &&
                r.Day<=q.RaisedOn && Earlier(r.Entry(hero).Id))?.View;
            if (opinion is not { Audience:Disclosure.Open } || (pair.Side==PolicyPosition.For
                ? opinion.Weight()>-OpenStatement.Threshold : opinion.Weight()<OpenStatement.Threshold))
                throw new InvalidDataException("A personal view was never offered for this petition.");
        }
    }
}
