using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Totals for dated public entries. Corrections stay with their original entry.</summary>
public sealed class PaperYear
{
    internal PaperYear(int year) => Year=year;
    public int Year {get;}
    public int Count {get; private set;}
    public int Won {get; private set;}
    public int Drawn {get; private set;}
    public int Lost {get; private set;}
    public int Scored {get; private set;}
    public int Conceded {get; private set;}
    public int Corrections {get; private set;}
    public int Questions {get; private set;}
    public int Answers {get; private set;}
    // A pin can precede the rest of its year. All unpinned entries are contiguous.
    private int _first;
    private bool _pin;
    internal void Include(int position,ClubId home,Fixture? fixture,PublicCutting? article)
    {
        if (article?.Featured==true) _pin=true;
        else if (Count==(_pin ? 1 : 0)) _first=position;
        Count++;
        if (fixture?.Result is { } score)
        {
            var (us,them)=fixture.HomeClubId==home ? (score.HomeGoals,score.AwayGoals)
                : (score.AwayGoals,score.HomeGoals);
            if (us>them) Won++;
            else if (us==them) Drawn++;
            else Lost++;
            Scored+=us;
            Conceded+=them;
        }
        if (article?.Correction!=null) Corrections++;
        if (article?.Question!=null) Questions++;
        if (article?.Answer!=null) Answers++;
    }

    internal int Index(int offset)=>_pin ? (offset==0 ? 0 : _first+offset-1) : _first+offset;
}

/// <summary>Keep references to the original results. Only the displayed page
/// needs full cuttings. No annual article, synthetic event or duplicate save data.</summary>
internal sealed class PaperVolume
{
    private readonly record struct Line(EventId Source,Fixture? Result,PublicCutting? Article)
    {
        public DateOnly On=>Result?.Date ?? Article!.On;
        public bool Pinned=>Article?.Featured==true;
    }

    private readonly List<Line> _lines=[];
    private readonly Dictionary<int,PaperYear> _years=[];
    private DateOnly _latest;
    public int Count=>_lines.Count;
    public string Name { get; private set; }=string.Empty;
    public IReadOnlyList<PaperYear> Years {get;private set;}=[];

    public void Add(string name,EventId id,Fixture? fixture,PublicCutting? article)
    {
        var entry=new Line(id,fixture,article);
        if (entry.On>=_latest) (Name,_latest)=(name,entry.On);
        _lines.Add(entry);
    }

    public void Bind(ClubId home)
    {
        // The match ledger usually arrives oldest first. Retain the same total
        // order for imported dates, simultaneous matches and a featured story.
        static int Compare(Line a,Line b)=>a.Pinned!=b.Pinned ? b.Pinned.CompareTo(a.Pinned) :
            a.On!=b.On ? b.On.CompareTo(a.On) : a.Source.Value.CompareTo(b.Source.Value);
        bool ordered=true;
        for (int i=1;i<Count;i++)
            if (Compare(_lines[i-1],_lines[i])<0) { ordered=false; break; }
        if (ordered) _lines.Reverse();
        else _lines.Sort(Compare);
        for (int i=0;i<Count;i++)
        {
            var line=_lines[i];
            var year=line.On.Year;
            if (!_years.TryGetValue(year,out var totals)) _years[year]=totals=new(year);
            totals.Include(i,home,line.Result,line.Article);
        }
        Years=_years.Values.OrderByDescending(y=>y.Year).ToArray();
    }

    public IReadOnlyList<PublicCutting> Read(int page,int? year)
    {
        PaperYear? range=null;
        if (year is { } selected && !_years.TryGetValue(selected,out range)) return [];
        int count=range?.Count ?? Count;
        if (page<0 || page>(count-1)/PaperDirectory.PageSize) return [];
        int start=page*PaperDirectory.PageSize;
        var rows=new PublicCutting[Math.Min(PaperDirectory.PageSize,count-start)];
        for (int i=0;i<rows.Length;i++)
        {
            var line=_lines[range?.Index(start+i) ?? start+i];
            rows[i]=line.Article ?? new(line.Source,line.On,Name,line.Result);
        }
        return rows;
    }
}
