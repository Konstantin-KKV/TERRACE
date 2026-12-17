using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // City visits and the volunteer shift have already been validated. Preserve
    // their ordering and bind a second copy to a real visitor at that table.
    private static void ValidateOralHistory(WorldState world,int version)
    {
        bool hasPractice=world.Career?.CityVisits?.Exists(v=>OralLeaf.Thursday(v.Activity,v.On))==true;
        if(version==PassingVersion && !hasPractice || hasPractice && (version<PassingVersion ||
            world.CircuitOrigin?.Key!=LeagueCalendar.Carmel || world.Career!.OralHistory is not {Count:>0}))
            throw new InvalidDataException("A Thursday practice requires an original bilingual edition.");
        var sizes=world.Career?.OralHistory?.Exists(p=>p?.Edition==OralEdition.BootSizes)==true;
        if(version==KitExchangeVersion && !sizes || sizes && (version<KitExchangeVersion || world.CircuitOrigin?.Key!=LeagueCalendar.Vatra))
            throw new InvalidDataException("The anonymous sizes need a Vatra kit exchange.");
        bool bench=world.Career?.OralHistory?.Exists(p=>p?.Edition==OralEdition.BenchInvitation)==true;
        if(version==BenchVersion && !bench || bench && (version<BenchVersion || world.CircuitOrigin?.Key!=LeagueCalendar.Varzea))
            throw new InvalidDataException("A mixed derby meeting needs its own Várzea invitation.");
        var hasDerby=world.Career?.OralHistory?.Exists(p=>p?.Edition==OralEdition.DerbyCaptions)==true;
        if(version==DerbyCaptionsVersion && !hasDerby || hasDerby && version<DerbyCaptionsVersion)
            throw new InvalidDataException("A derby proof requires its original issue.");
        var editions=new HashSet<(OrganizationId,FixtureId)>();
        var invitations=new HashSet<FixtureId>();
        var hasCard=world.Career?.OralHistory?.Exists(p=>p?.Edition==OralEdition.RotationCard)==true;
        if(version==RotationCardVersion && !hasCard || hasCard && version<RotationCardVersion)
            throw new InvalidDataException("A rotation sheet needs both authors and a compatible save.");
        if(version==BilingualProofVersion && world.Career?.OralHistory?.Exists(p=>p!=null && p.Bilingual(world))!=true)
            throw new InvalidDataException("Missing two-language edition.");
        if(version==CommunityPrintVersion && world.Career?.OralHistory?.Exists(p=>p!=null && OralLeaf.Local(p.Edition))!=true)
            throw new InvalidDataException("Missing local print decision.");
        if(version==ParallelTextVersion && world.Career?.OralHistory?.Exists(p=>p?.Edition==OralEdition.Parallel)!=true)
            throw new InvalidDataException("Missing parallel transcript.");
        var records=world.History.Where(h=>h.Type==OralLeaf.Evidence).ToArray();
        var uses=world.History.Where(h=>h.Type==OralLeaf.UseEvidence).ToLookup(h=>h.Id);
        var payments=world.Transactions.Where(t=>t.Category is "Personal: "+OralLeaf.Fee or
            "Personal: "+OralLeaf.BenchFee or
            "Personal: "+OralLeaf.SizeFee or "Personal: "+OralLeaf.DerbyFee or "Personal: "+OralLeaf.RotationFee or "Personal: "+OralLeaf.ProofFee or "Personal: "+OralLeaf.ListFee or "Personal: "+OralLeaf.SlipsFee).ToArray();
        if(world.Career?.OralHistory is not {Count:>0} pages)
        {
            if(version==OralHistoryVersion || records.Length+payments.Length+uses.Count!=0 || world.Career?.OralHistory!=null)
                throw new InvalidDataException("The city interviews are missing.");
            return;
        }
        if(version<OralHistoryVersion || pages.Count!=records.Length || world.Career.CityVisits==null)
            throw new InvalidDataException("Missing local workshop visits or interviews.");
        var visits=world.Career.CityVisits.ToDictionary(v=>v.Receipt);
        var index=IndexFor(world);
        var orders=new HashSet<(OrganizationId,int)>();
        var charges=new HashSet<Guid>();
        var last=DateOnly.MinValue;
        for(int i=0;i<pages.Count;i++)
        {
            var p=pages[i];
            var note=records[i];
            if(p==null || p.Editor!=world.Career.CharacterId || p.Day<=last || p.Day>world.CurrentDate ||
                !orders.Add((p.Group,p.Day.Year)) || !Enum.IsDefined(p.Edition) ||
                !visits.TryGetValue(p.Visit,out var visit) || visit.On!=p.Day || visit.Host!=p.Host ||
                visit.Group!=p.Group || visit.Activity!=CityActivity.PrintTable ||
                NeighbourhoodVoices.Subject(world,p.Group)==null || NeighbourhoodVoices.Public(world,p.Host)?.Memory==null ||
                index.History[p.Shift] is not [{Type:CityVisit.FollowUp} reply] ||
                reply.RelatedEntityIds.ElementAt(2)!=p.Visit.Value || world.History.IndexOf(reply)>=world.History.IndexOf(note))
                throw new InvalidDataException("The local proof does not match the visit and shift.");
            if(p.Edition==OralEdition.BenchInvitation &&
                (p.Partner is not { } other || !OralLeaf.BenchPair(world,p.Group,p.Host,other)))
                throw new InvalidDataException("The authors did not offer this meeting.");
            if(OralLeaf.ForDerby(p.Edition)
                ? p.Derby is not { } target || !editions.Add((p.Group,target)) ||
                    p.Edition==OralEdition.BenchInvitation && !invitations.Add(target) ||
                    OralLeaf.NextDerby(world,p.Group,p.Day)?.Id!=target
                : p.Derby!=null)
                throw new InvalidDataException("A derby caption must belong to one local fixture.");
            var proof=p.Entry();
            if(proof.Id!=note.Id || note.Date!=p.Day || note.Provenance!=proof.Provenance || note.Description!=proof.Description ||
                note.RestrictedTo is not {Count:0} || !proof.RelatedEntityIds.SequenceEqual(note.RelatedEntityIds) ||
                index.History[note.Id].Count!=1) throw new InvalidDataException("The private interview record changed.");
            if(OralLeaf.Local(p.Edition) && (version<CommunityPrintVersion ||
                NeighbourhoodVoices.Subject(world,p.Group)?.LocalEdition!=p.Edition))
                throw new InvalidDataException("This workshop did not issue that local print.");
            if(p.Edition!=OralEdition.Notebook)
            {
                if(p.Partner is not { } speaker || NeighbourhoodVoices.Second(world,visit)!=speaker ||
                    (p.Bilingual(world) && (version<BilingualProofVersion || NeighbourhoodVoices.Pair(world,p.Host,speaker)==null)) ||
                    (p.Edition==OralEdition.Parallel && !p.Bilingual(world) && (version<ParallelTextVersion ||
                        NeighbourhoodVoices.JointLanguage(world,p.Host,speaker)==null)) || p.Payment is not { } key ||
                    key==Guid.Empty || !charges.Add(key) || index.Transactions[key] is not [var debit] ||
                    debit!=new FinancialTransaction(key,p.Day,-OralLeaf.Charge(p.Edition),p.Editor.Value.ToString(),
                        OralLeaf.PaymentLabel(p.Edition),"Personal: "+OralLeaf.PaymentLabel(p.Edition)))
                    throw new InvalidDataException("The second caption lacks permission or payment.");
            }
            else if(p.Partner!=null || p.Payment!=null) throw new InvalidDataException("Private notes cannot charge for a second copy.");
            last=p.Day;
        }
        if(hasPractice)
            foreach(var session in visits.Values.Where(v=>OralLeaf.Thursday(v.Activity,v.On)))
                if(OralLeaf.PassingOffer(world,session.Group,session.Activity,session.On) is not { } page ||
                    page.Drill(world)?.Receipt!=session.Receipt || session.Participants.Count!=2 ||
                    !session.Participants.Contains(page.Host) || !session.Participants.Contains(page.Partner!.Value) ||
                    world.CommunityEvents.Any(e=>e.OrganizationId==session.Group && e.EventDate==session.On))
                    throw new InvalidDataException("The authors, practice day or unused handout do not agree.");
        int expectedUses=0;
        foreach(var expected in pages.SelectMany(p=>p.UseReceipts(world)))
        {
            expectedUses++;
            if(index.History[expected.Id] is not [var saved] || saved.Type!=expected.Type || saved.Date!=expected.Date ||
                saved.Provenance!=expected.Provenance || saved.Description!=expected.Description || saved.RestrictedTo is not {Count:0} ||
                !saved.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("A local edition lost its participants or result.");
        }
        if(expectedUses!=uses.Count) throw new InvalidDataException("Unexpected local edition receipt.");
        if(payments.Length!=charges.Count) throw new InvalidDataException("Unexpected charge for an interview.");
    }
}
