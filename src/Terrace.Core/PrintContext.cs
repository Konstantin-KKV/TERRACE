using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A publication may only give a month, a year or no date.
/// Never substitute the date of the event or of the editor's review.</summary>
public sealed record PrintCitation(string Outlet,string? Published,string Url)
{
    internal DateOnly? Verify(DateOnly check)
    {
        if(string.IsNullOrWhiteSpace(Outlet) || Outlet.Length>80 || Outlet.Any(char.IsControl) ||
            !Uri.TryCreate(Url,UriKind.Absolute,out var address) || address.Scheme!=Uri.UriSchemeHttps ||
            address.UserInfo.Length!=0 || address.Host.Length==0 || Url.Length>512 || Url.Any(char.IsWhiteSpace))
            throw new InvalidDataException("Invalid local reference.");
        if(Published==null) return null;
        if(!DateOnly.TryParseExact(Published,["yyyy","yyyy-MM","yyyy-MM-dd"],CultureInfo.InvariantCulture,
                DateTimeStyles.None,out var date) || date>check)
            throw new InvalidDataException("Invalid publication date.");
        return date;
    }
}

public sealed record PrintContext(string En,string Ru,string Confidence,DateOnly Checked,
    IReadOnlyList<PrintCitation> Sources,bool Retrospective,string? FictionEn,string? FictionRu)
{
    private sealed record Shelf(int Schema,DateOnly Epoch,Note[] Notes);
    private sealed record Note(string Circuit,int[] Slots,string Scope,DateOnly Checked,string Confidence,
        [property:JsonRequired] bool Retrospective,PrintCitation[] Sources,string En,string Ru,string? FictionEn,string? FictionRu);

    internal static IReadOnlyDictionary<OrganizationId,PrintContext> Bind(
        IReadOnlyDictionary<OrganizationId,OralSubject> subjects,IReadOnlyDictionary<OrganizationId,string> circuits)
    {
        using var stream=typeof(PrintContext).Assembly.GetManifestResourceStream("Terrace.Core.Content.stand-history-v1.json")
            ?? throw new InvalidDataException("Missing local source references.");
        using var json=JsonDocument.Parse(stream);
        CircuitRegister.CheckKeys(json.RootElement);
        var shelf=json.RootElement.Deserialize<Shelf>(new JsonSerializerOptions
        {
            PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
        });
        static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s) && s.Length<=320 && !s.Any(char.IsControl);
        if(shelf is not {Schema:1,Notes.Length:>0} || shelf.Epoch==default)
            throw new InvalidDataException("Unknown source edition.");
        var result=new Dictionary<OrganizationId,PrintContext>();
        // Reuse previously checked full-date notes. A workshop has one historical account.
        foreach(var (id,subject) in subjects)
            if(subject.History is {} history)
                result.Add(id,new(history.En,history.Ru,history.Confidence,history.Checked,
                    Array.AsReadOnly(new[]{new PrintCitation(history.Outlet,history.Published.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),history.Url)}),
                    false,null,null));
        foreach(var n in shelf.Notes)
        {
            if(n is not {Scope:"historical",Confidence:"context" or "documented",Slots.Length:>0,Sources.Length:>0} ||
                !Text(n.Circuit) || !Text(n.En) || !Text(n.Ru) || n.Checked==default ||
                ((n.FictionEn!=null || n.FictionRu!=null) && (!Text(n.FictionEn) || !Text(n.FictionRu))) ||
                n.Sources.Any(s=>s==null) || n.Sources.Select(s=>s.Url).Distinct().Count()!=n.Sources.Length ||
                CircuitRegister.For(n.Circuit).Epoch!=shelf.Epoch)
                throw new InvalidDataException("Invalid historical context.");
            bool later=false;
            foreach(var citation in n.Sources)
                later |= citation.Verify(n.Checked)>shelf.Epoch;
            if(later!=n.Retrospective)
                throw new InvalidDataException("Date of retrospective differs from its applicability.");
            var text=new PrintContext(n.En,n.Ru,n.Confidence,n.Checked,Array.AsReadOnly(n.Sources),later,n.FictionEn,n.FictionRu);
            foreach(var slot in n.Slots)
            {
                var id=EditorialRegister.Group(slot);
                if(slot is <1 or >9999 || circuits.GetValueOrDefault(id)!=n.Circuit || !result.TryAdd(id,text))
                    throw new InvalidDataException("Duplicate or foreign workshop reference.");
            }
        }
        if(result.Count!=subjects.Count) throw new InvalidDataException("Unattributed local workshop.");
        return result.ToFrozenDictionary();
    }
}
