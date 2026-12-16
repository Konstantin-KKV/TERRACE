using Terrace.Core;

namespace Terrace.Simulation;

public enum AccountKind { Author, Reader, Group, Club, Newspaper, Portfolio }
public readonly record struct AccountKey(AccountKind Kind,Guid Owner,PressDesk? Desk=null);
public sealed record PaperAccount(AccountKey Key,string Title,int Count);
public sealed record PublicCutting(EventId Source,DateOnly On,string Byline,Fixture? Match=null,
    string? Copy=null,DispatchCorrection? Correction=null,ReaderVoice? Voice=null,
    OfficialStatement? Statement=null,bool Featured=false,BoardReply? Answer=null,EventId? Post=null,PublicCover? Cover=null,StandQuestion? Question=null);

/// <summary>One read of an issue. The public index has no access to the private
/// archive, earnings, readership roll or appointment text after construction.</summary>
public sealed class PaperDirectory
{
    public const int PageSize=3;
    private readonly Dictionary<AccountKey,List<PublicCutting>> _files=[];
    private readonly Dictionary<AccountKey,(string Name,DateOnly Day)> _titles=[];
    public IReadOnlyList<PaperAccount> Accounts {get;}

    public PaperDirectory(WorldState world,OrganizationId observer)
    {
        if (!world.Organizations.TryGetValue(observer,out var local))
            throw new ArgumentException("Unknown newspaper reader.",nameof(observer));
        var home=local.ClubId;
        var current=new Dictionary<FixtureId,Fixture>();
        var articles=world.Career?.Press?.Reports.Where(r=>r.Published!=null && r.Post!=null)
            .ToDictionary(r=>r.Fixture) ?? [];
        foreach (var f in world.Fixtures)
            if (f.Result!=null && (articles.ContainsKey(f.Id) || f.Kind==FootballFixtureKind.Club &&
                (f.HomeClubId==home || f.AwayClubId==home))) current.Add(f.Id,f);
        var publicItems=new Dictionary<EventId,HistoricalEvent>();
        var played=new Dictionary<FixtureId,EventId>();
        void Add(AccountKey account,string name,PublicCutting item)
        {
            if (!_files.TryGetValue(account,out var entries)) _files[account]=entries=[];
            if (!_titles.TryGetValue(account,out var latest) || latest.Day<=item.On) _titles[account]=(name,item.On);
            entries.Add(item);
        }
        foreach (var source in world.History)
        {
            if (source.RestrictedTo!=null || source.Date>world.CurrentDate) continue;
            if (source.Type is OfficialStatement.Published or OfficialStatement.Reply)
                publicItems.Add(source.Id,source);
            if (source.Type!="FixtureResult" || source.RelatedEntityIds.Count!=3 ||
                !current.TryGetValue(new(source.RelatedEntityIds.First()),out var f) ||
                source.Date!=f.Date || source.RelatedEntityIds.ElementAt(1)!=f.HomeClubId.Value ||
                source.RelatedEntityIds.ElementAt(2)!=f.AwayClubId.Value) continue;
            played[f.Id]=source.Id;
            if (f.Kind!=FootballFixtureKind.Club || f.HomeClubId!=home && f.AwayClubId!=home) continue;
            var team=world.Clubs[home].Name;
            Add(new(AccountKind.Club,home.Value),team,new(source.Id,f.Date,team,f));
        }
        foreach (var mail in world.OfficialLetters)
        {
            var item=mail.Statement;
            if (!world.Organizations.TryGetValue(item.Owner,out var group) ||
                !publicItems.TryGetValue(item.Id,out var record) || record.Date!=item.Issued || record.Type!=item.Receipt().Type ||
                !record.RelatedEntityIds.SequenceEqual(item.Receipt().RelatedEntityIds)) continue;
            Add(new(AccountKind.Group,item.Owner.Value),group.Name,new(item.Id,item.Issued,item.Byline,Statement:item));
        }
        if (world.Career is { } author)
        {
            var answers=author.Responses?.Where(r=>r.Meeting==null).ToDictionary(r=>r.Post);
            var portfolio=author.Portfolio?.ToDictionary(p=>p.Post);
            foreach (var article in articles.Values)
            {
                if (article.Published==null || article.Post is not { } post ||
                    !played.TryGetValue(article.Fixture,out var source) || source!=article.Result) continue;
                var fixture=current[article.Fixture];
                var answer=BoardReply.Public(answers?.GetValueOrDefault(post.Id),article.Byline);
                var entry=new PublicCutting(source,post.Day,article.Byline,fixture,article.Copy,article.Correction,
                    Answer:answer,Post:post.Id,Question:post.Reply?.Question);
                if (portfolio?.GetValueOrDefault(post.Id) is { } listing &&
                    CoverListing.Credit(world,author,article,listing) is { } credit)
                {
                    entry=entry with {Cover=credit};
                    Add(new(AccountKind.Portfolio,article.Reporter.Value),article.Byline,
                        entry with {On=credit.Since});
                }
                Add(new(AccountKind.Author,article.Reporter.Value),article.Byline,
                    entry with {Featured=author.FeaturedColumn?.Post==post.Id});
                Add(new(AccountKind.Newspaper,Guid.Empty,article.Desk),article.Desk.ToString(),
                    entry with {On=article.Published.Day,Cover=null});
                if (post.Reply is { } letter)
                    Add(new(AccountKind.Reader,letter.Reader.Value),letter.Byline,
                        new(source,letter.Day,letter.Byline,fixture,Voice:letter.Voice,Answer:answer,Post:post.Id,
                            Question:letter.Question,Correction:letter.Question==null ? null : article.Correction));
            }
        }
        foreach (var list in _files.Values)
            list.Sort((a,b)=>a.Featured!=b.Featured ? b.Featured.CompareTo(a.Featured) :
                a.On!=b.On ? b.On.CompareTo(a.On) : a.Source.Value.CompareTo(b.Source.Value));
        Accounts=_files.Select(p=>new PaperAccount(p.Key,_titles[p.Key].Name,p.Value.Count))
            .OrderBy(a=>a.Key.Kind).ThenBy(a=>a.Key.Owner).ThenBy(a=>a.Key.Desk).ToArray();
    }

    public IReadOnlyList<PublicCutting> Read(AccountKey key,int page)
    {
        if (page<0 || !_files.TryGetValue(key,out var rows) || page>(rows.Count-1)/PageSize) return [];
        var start=page*PageSize;
        return rows.GetRange(start,Math.Min(PageSize,rows.Count-start));
    }
}

public sealed partial class CampaignSimulator
{
    public void FeatureColumn(EventId post,bool enabled)
    {
        var career=ActiveCareer();
        if (career.Press?.Reports.Find(r=>r.Post?.Id==post) is not {Published:not null} item ||
            item.Reporter!=career.CharacterId || enabled==(career.FeaturedColumn?.Post==post))
            throw new InvalidOperationException("Choose your own shared column.");
        career.FeaturedColumn=enabled ? new(post,_world.CurrentDate) : null;
    }
}
