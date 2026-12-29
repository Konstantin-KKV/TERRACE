using Terrace.Core;

namespace Terrace.Application;

/// <summary>Temporary suggestions within a single directory query. No campaign or simulation random state.</summary>
public sealed class CircuitShortlist
{
    private readonly Stack<int> _previous = new();
    public IReadOnlyList<CircuitStart> Entries { get; }
    public int Position { get; private set; }
    public CircuitStart? Current => Position < 0 ? null : Entries[Position];
    public bool CanSuggest => Entries.Count > 1;
    public bool CanUndo => _previous.Count > 0;

    public CircuitShortlist(IReadOnlyList<CircuitStart> all,string query,OrganizationId? retain,bool stories=false)
    {
        // Preserve the city-first search rule even if that city has no local interview.
        var entries = CircuitStarts.FindStarts(all,query);
        if (stories) entries.RemoveAll(item=>!item.HasLocalStory);
        Entries = entries.AsReadOnly();
        Position = entries.Count == 0 ? -1 : Math.Max(0,entries.FindIndex(entry => entry.Group == retain));
    }

    public void Browse(int position)
    {
        if ((uint)position >= (uint)Entries.Count) throw new ArgumentOutOfRangeException(nameof(position));
        if (position == Position) return;
        _previous.Clear();
        Position = position;
    }

    public void Suggest(Random menu)
    {
        if (!CanSuggest) return;
        _previous.Push(Position);
        int next = menu.Next(Entries.Count-1);
        Position = next < Position ? next : next+1;
    }

    public void Undo()
    {
        if (_previous.TryPop(out int previous)) Position = previous;
    }
}
