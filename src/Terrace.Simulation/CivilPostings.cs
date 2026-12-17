using Terrace.Core;

namespace Terrace.Simulation;

public enum PostBlock { Hours, Contract, Hold, Training }
public sealed record PostingOffer(CivilPosting Post,DateOnly? Clash,PostBlock? Block,decimal Pay,int HoursWed,int HoursFri);

public sealed partial class CampaignSimulator
{
    public PostingOffer PreviewCivilPost(CivilJob job)
    {
        var career=ActiveCareer();
        if(!Enum.IsDefined(job)) throw new ArgumentOutOfRangeException(nameof(job));
        var on=_world.CurrentDate;
        var post=new CivilPosting(job,on,career.ContractOn(on));
        var wed=post.First.AddDays(2);
        var fri=post.First.AddDays(4);
        var end=post.First.AddDays(7);
        var scale=_world.EconomyAt(GetCharacter(career.CharacterId).ClubAffinity,end).HouseholdIncome;
        var week=Enumerable.Range(0,5).Select(i=>post.First.AddDays(i))
            .Sum(d=>career.PartTimeRate(d)+post.ExtraHours(d)*10m);
        var pay=decimal.Round(week*scale/5,2);
        PostBlock? block=career.Employment!=PersonalEmployment.PartTime ? PostBlock.Contract :
            career.PostingOn(on)!=null || career.Postings?.LastOrDefault()?.Signed==on ? PostBlock.Hold :
            career.OnPlacement(post.First) ? PostBlock.Training : null;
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
        if(offer==null || offer.Block!=null || PreviewCivilPost(offer.Post.Job)!=offer)
            throw new InvalidOperationException("Recheck this assignment against current work and calendar commitments.");
        var person=ActiveCareer();
        var entry=offer.Post.Entry(person);
        (person.Postings??=[]).Add(offer.Post);
        _world.History.Add(entry);
        return offer.Post;
    }
}
