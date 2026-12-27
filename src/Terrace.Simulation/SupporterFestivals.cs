using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private InternationalProgram OpenExchange(FixtureId fixture)
    {
        var entry=_world.InternationalPrograms.SingleOrDefault(p=>p.FixtureId==fixture);
        if (entry?.PartnerId==null || entry.Outcome!=null || GetFixture(fixture).Date<=_world.CurrentDate)
            throw new InvalidOperationException("A future club exchange is required.");
        return entry;
    }

    private void KeepFestival(InternationalProgram programme, SupporterFestival next)
    {
        int position=_world.InternationalPrograms.FindIndex(p=>p.Id==programme.Id);
        _world.InternationalPrograms[position]=programme with { Festival=next };
    }

    public SupporterFestival InviteFestival(FixtureId fixture, FestivalKind kind, ArtMotif? cut=null)
    {
        var p=OpenExchange(fixture);
        var group=GetOrganization(p.OrganizerId);
        if (!IsPlayerControlled(group.Id) || !Enum.IsDefined(kind) || p.Festival!=null ||
            GetFixture(fixture).Date.DayNumber-_world.CurrentDate.DayNumber<2 || MatchdayPlanFor(group.Id,fixture)==null)
            throw new InvalidOperationException("Book transport before inviting the other group.");
        if (!FestivalPress.Valid(kind==FestivalKind.PrintDuel,cut))
            throw new InvalidOperationException("Only a print duel takes a cut. Choose one before paying.");
        var past=SupporterFestival.Prior(_world,p,_world.CurrentDate);
        var price=SupporterFestival.Price(kind,past!=null);
        if (price>group.Cash) throw new InvalidOperationException("Not enough group funds.");
        var deal=new SupporterFestival(kind,_world.CurrentDate,price,_world.NextDeterministicGuid(),
            new(_world.NextDeterministicGuid()),past) { Cut=cut };
        _world.Organizations[group.Id]=group with { Cash=group.Cash-price };
        _world.Transactions.Add(deal.Payment(p));
        _world.History.Add(deal.Notice(p));
        KeepFestival(p,deal);
        return deal;
    }

    public FestivalReply AnswerFestival(FixtureId fixture, bool accept, ArtMotif? cut=null)
    {
        var p=OpenExchange(fixture);
        var partner=p.PartnerId!.Value;
        if (!IsPlayerControlled(partner) || p.Festival is not { Reply:null } booked ||
            accept && (MatchdayPlanFor(partner,fixture)==null || MatchdayPlanFor(p.OrganizerId,fixture)==null))
            throw new InvalidOperationException("The invited stand needs an active booking to accept.");
        if (!FestivalPress.Valid(accept && booked.Kind==FestivalKind.PrintDuel,cut))
            throw new InvalidOperationException("Choose a cut only when accepting a print duel.");
        var answer=new FestivalReply(_world.CurrentDate,accept,new(_world.NextDeterministicGuid())) { Cut=cut };
        _world.History.Add(booked.Answer(p,answer));
        KeepFestival(p,booked with { Reply=answer });
        return answer;
    }

    private void SettleFestival(InternationalProgram programme)
    {
        if (programme.Festival is not { Result:null } invitation) return;
        var result=invitation.Resolve(_world,programme,new(_world.NextDeterministicGuid()));
        var receipt=invitation.Report(programme,result);
        _world.History.Add(receipt);
        KeepFestival(programme,invitation with { Result=result });
        if (result.State!=FestivalState.Held) return;
        var organizer=GetOrganization(programme.OrganizerId);
        var partner=GetOrganization(programme.PartnerId!.Value);
        int affinity=invitation.Kind==FestivalKind.TargetCup ? 2 : Math.Min(4,1+result.Sources.Length);
        ShiftOrganizationRelationship(organizer,partner,0,affinity,0,receipt.Id);
        ShiftOrganizationRelationship(partner,organizer,0,affinity,0,receipt.Id);
        AddMemories(result.Hosts.Concat(result.Guests),receipt,receipt.Description,3,true);
    }
}
