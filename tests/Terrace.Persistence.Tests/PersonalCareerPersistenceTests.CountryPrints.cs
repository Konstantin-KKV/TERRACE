using System.Reflection;
using System.Text.Json;
using Terrace.Application;
using Terrace.Core;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    // CountryOptions is a menu catalogue, not an assignment manifest. Walk
    // real organizations in a fresh campaign and through the compressed loader.
    [Fact]
    public void Country_starts_keep_their_founding_register_including_documented_gaps()
    {
        var countries=typeof(CircuitStarts).GetFields(BindingFlags.Public|BindingFlags.Static)
            .Where(f=>f.IsLiteral && f.FieldType==typeof(string))
            .Select(f=>(string)f.GetRawConstantValue()!).Order(StringComparer.Ordinal).ToArray();
        Assert.Contains(CircuitStarts.Germany,countries);
        Assert.Contains(CircuitStarts.Morocco,countries);
        var rows=new List<object>();
        var newDefaults=new Dictionary<string,int>();
        var choices=new CircuitPortraitChoices();
        var subjects=new HashSet<CharacterId>();
        var catalog=new HashSet<SupporterRegister>();
        foreach (var key in countries)
        {
            var starts=CircuitStarts.CountryOptions(key);
            Assert.NotEmpty(starts);
            var first=CircuitStarts.CreateCountry(key,99,null);
            var loaded=CoastsLoad(first);
            var other=CircuitStarts.CreateCountry(key,2026,null);
            foreach (var start in starts.OrderBy(s=>s.Group.Value))
            {
                var group=first.Organizations[start.Group];
                Assert.Equal(start.Members,group.Members.Count);
                foreach (var id in group.Members.Keys.OrderBy(i=>i.Value))
                {
                    Assert.True(subjects.Add(id),$"Repeated founder {id} under {key}");
                    Assert.True(loaded.Organizations[group.Id].Members.ContainsKey(id));
                    Assert.True(other.Organizations[group.Id].Members.ContainsKey(id));
                    var file=SupporterRegister.FilePhoto(id,first);
                    Assert.Equal(file,SupporterRegister.FilePhoto(id,loaded));
                    Assert.Equal(file,SupporterRegister.FilePhoto(id,other));
                    Assert.Equal(CircuitPortraitChoices.Subject(first,id),CircuitPortraitChoices.Subject(loaded,id));
                    if (file is {} position) Assert.True(catalog.Add(position),$"Repeated print at {key} {position}");
                    if (file?.Illustration is { Number: >=484 } plate)
                    {
                        Assert.Equal(group.LeaderId,id);
                        Assert.Equal(id.Value,plate.Founder);
                        Assert.Equal(id,CircuitPortraitChoices.Subject(loaded,id));
                        Assert.False(plate.ReleaseAllowed);
                        Assert.Equal(plate,choices.Resolve(id));
                        Assert.True(choices.TrySet(id,267));
                        Assert.Equal(267,choices.Resolve(id)!.Number);
                        Assert.True(choices.TrySet(id,plate.Number));
                        Assert.Equal(plate,choices.Resolve(id));
                        newDefaults.Add(key,plate.Number);
                    }
                    rows.Add(new { circuit=key, region=start.Region.Id, group=group.Id.Value, id=id.Value,
                        chair=id==group.LeaderId, sheet=file?.Sheet, cell=file?.Cell });
                }
            }
        }
        Assert.Equal(Enumerable.Range(484,11),newDefaults.Values.Order());
        Console.WriteLine($"COUNTRY REGISTER {countries.Length} people {rows.Count} prints {catalog.Count}");
        if (Environment.GetEnvironmentVariable("TERRACE_QA_FOUNDER_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            using var stream=File.Open(Path.Join(folder,"register.json"),FileMode.CreateNew);
            JsonSerializer.Serialize(stream,rows);
        }
    }
}
