using Terrace.Core;

namespace Terrace.Simulation;

public enum PostBlock { Hours, Contract, Hold, Training, Depot, Portfolio }
public sealed record PostingOffer(CivilPosting Post,DateOnly? Clash,PostBlock? Block,decimal Pay,int HoursWed,int HoursFri);

public sealed partial class CampaignSimulator
{
    private void IssueParcelNotice(EconomicCrisis crisis)
    {
        if(_world.Career is not {ParcelLoss:null} person ||
            person.PostingOn(crisis.AnnouncedOn) is not { } post || !ParcelNotice.Affected(post,crisis) ||
            _world.CrisisFor(GetCharacter(person.CharacterId).ClubAffinity)?.Id!=crisis.Id) return;
        var note=new ParcelNotice(post.Entry(person).Id,crisis.AnnouncementId,crisis.AnnouncedOn,crisis.StartsOn);
        person.ParcelLoss=note;
        _world.History.Add(note.Entry(person));
    }

    public IEnumerable<PostingOffer> EarnedPostings()
    {
        var c=ActiveCareer();
        var examples=c.InterestExamples().ToArray();
        foreach(var job in Enum.GetValues<CivilJob>())
        {
            if(CivilPosting.EvidenceFor(job)==null) continue;
            var pair=CivilPosting.Qualify(job,_world.CurrentDate,examples,c.Postings??[]);
            if(pair==null) continue;
            var regular=PreviewCivilPost(job,pair);
            yield return regular;
            if(regular.Post.RotaReference(_world) is {} source) yield return PreviewCivilPost(job,pair,source);
        }
    }

    public PostingOffer PreviewCivilPost(CivilJob job)
    {
        var c=ActiveCareer();
        return PreviewCivilPost(job,CivilPosting.Qualify(job,_world.CurrentDate,c.InterestExamples(),c.Postings??[]));
    }

    private PostingOffer PreviewCivilPost(CivilJob job,InterestPair? work,EventId? source=null)
    {
        var career=ActiveCareer();
        if(!Enum.IsDefined(job)) throw new ArgumentOutOfRangeException(nameof(job));
        var on=_world.CurrentDate;
        var post=new CivilPosting(job,on,career.ContractOn(on)) {Work=work,CoverProof=source};
        var wed=post.First.AddDays(2);
        var fri=post.First.AddDays(4);
        var end=post.First.AddDays(7);
        var scale=_world.EconomyAt(GetCharacter(career.CharacterId).ClubAffinity,end).HouseholdIncome;
        var week=Enumerable.Range(0,5).Select(i=>post.First.AddDays(i))
            .Sum(d=>career.PartTimeRate(d)+post.ExtraHours(d)*10m);
        var pay=decimal.Round(week*scale/5,2);
        PostBlock? block=career.Employment!=PersonalEmployment.PartTime ? PostBlock.Contract :
            career.PostingOn(on)!=null || career.Postings?.LastOrDefault()?.Signed==on ? PostBlock.Hold :
            career.OnPlacement(post.First) ? PostBlock.Training :
            CivilPosting.EvidenceFor(job)!=null && work==null ? PostBlock.Portfolio : null;
        if(block==null && _world.CrisisFor(GetCharacter(career.CharacterId).ClubAffinity) is { } crisis &&
            crisis.DepotCityId==DepotPlacement.Origin && ParcelNotice.Affected(post,crisis))
            block=PostBlock.Depot;
        DateOnly? clash=null;
        if(block==null)
        {
            for(int i=0;i<CivilPosting.Days;i++)
            {
                var day=post.First.AddDays(i);
                if(post.ExtraHours(day)<=0 || PersonalHoursBalance(day)>=post.ExtraHours(day)) continue;
                clash=day;
                block=PostBlock.Hours;
                break;
            }
        }
        return new(post,clash,block,pay,PersonalHoursBalance(wed)-post.ExtraHours(wed),
            PersonalHoursBalance(fri)-post.ExtraHours(fri));
    }

    public CivilPosting SignCivilPost(PostingOffer offer)
    {
        if(offer==null || offer.Block!=null || (offer.Post.CoverProof==null
            ? PreviewCivilPost(offer.Post.Job)!=offer : !EarnedPostings().Contains(offer)))
            throw new InvalidOperationException("Recheck this assignment against current work and calendar commitments.");
        var person=ActiveCareer();
        var entry=offer.Post.Entry(person);
        (person.Postings??=[]).Add(offer.Post);
        _world.History.Add(entry);
        return offer.Post;
    }
}
