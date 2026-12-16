using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class LocalMosaicTests
{
    private static readonly OrganizationId Owner = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly StandSector Sector = StandDesignCatalog.FindSector(StandDesignCatalog.LowerBlock)!;
    private readonly string _folder = Path.Combine(AppContext.BaseDirectory,"PngFixture",Guid.NewGuid().ToString("N"));

    private static byte[] Png(int width,int height,byte[] lines,byte mode = 6)
    {
        using var stream = new MemoryStream();
        stream.Write([137,80,78,71,13,10,26,10]);
        void Number(uint n)
        {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes,n);
            stream.Write(bytes);
        }
        void Chunk(string label,byte[] bytes)
        {
            Number((uint)bytes.Length);
            var data = Encoding.ASCII.GetBytes(label).Concat(bytes).ToArray();
            stream.Write(data);
            uint sum=uint.MaxValue;
            foreach (byte value in data)
            {
                sum ^= value;
                for (int bit=0;bit<8;bit++) sum = (sum & 1)==0 ? sum>>1 : 0xedb88320u ^ (sum>>1);
            }
            Number(~sum);
        }
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header,width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4),height);
        header[8]=8;
        header[9]=mode;
        Chunk("IHDR",header);
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed,CompressionLevel.SmallestSize,true)) z.Write(lines);
        Chunk("IDAT",packed.ToArray());
        Chunk("IEND",[]);
        return stream.ToArray();
    }

    private static byte[] Original() => Png(2,2,[0,178,34,34,255,245,245,245,255,0,245,245,245,255,0,0,0,0]);

    [Fact]
    public void The_inbox_is_local_and_names_and_consent_are_checked_before_reading()
    {
        Assert.Empty(WorkshopPng.Choices(_folder));
        const string name = "Мой рисунок.PNG";
        File.WriteAllBytes(Path.Combine(_folder,name),Original());
        Assert.Equal([name],WorkshopPng.Choices(_folder));
        Assert.Equal(PngIssue.Consent,Assert.Throws<PngRejection>(() => WorkshopPng.Read(_folder,name,Sector,false)).Issue);
        foreach (var bad in new[] { "../other.png", @"..\other.png", "/outside.png", "https://example.invalid/a.png", "image.svg", "missing.png" })
            Assert.Equal(PngIssue.File,Assert.Throws<PngRejection>(() => WorkshopPng.Read(_folder,bad,Sector,true)).Issue);
        Assert.Equal(2,WorkshopPng.Read(_folder,name,Sector,true).Length);
        using (var file = File.Create(Path.Combine(_folder,"large.png"))) file.SetLength(LocalMosaic.MaximumFileBytes+1);
        Assert.Equal(PngIssue.Size,Assert.Throws<PngRejection>(() => WorkshopPng.Read(_folder,"large.png",Sector,true)).Issue);
    }

    [Fact]
    public void Decoder_limits_chunks_dimensions_and_inflation_before_algorithms_see_the_pixels()
    {
        static void Reject(byte[] input,PngIssue expected) =>
            Assert.Equal(expected,Assert.Throws<PngRejection>(() => WorkshopPng.Trace(input,Sector,true)).Issue);
        Reject(new byte[LocalMosaic.MaximumFileBytes+1],PngIssue.Size);
        Reject(Png(513,1,[]),PngIssue.Dimensions);
        Reject(Png(1,int.MaxValue,[]),PngIssue.Dimensions);
        Reject(Png(1,1,new byte[2_000_000]),PngIssue.Size);
        Reject(Png(2,2,[0,1]),PngIssue.Damaged);
        Reject(Png(1,1,[5,1,2,3,4]),PngIssue.Damaged);
        Reject(Png(1,1,[0,1,2,3,4]),PngIssue.Empty);
        Reject(Png(1,1,[0,1],3),PngIssue.Format);
        Reject(Original()[..^1],PngIssue.Damaged);
        var bad = Original();
        bad[25] ^= 1;
        Reject(bad,PngIssue.Damaged);
        var excessive = Original();
        BinaryPrimitives.WriteUInt32BigEndian(excessive.AsSpan(8),uint.MaxValue);
        Reject(excessive,PngIssue.Damaged);
        var pixels = new byte[512*(512*4+1)];
        Array.Fill(pixels,(byte)255);
        for (int i=0;i<pixels.Length;i+=2049) pixels[i]=0;
        var white = Assert.Single(WorkshopPng.Trace(Png(512,512,pixels),Sector,true));
        Assert.Equal(DesignColour.White,white.Colour);
    }

    [Fact]
    public void Filters_preserve_colours_and_the_eight_layer_trace_fits_in_a_small_revision()
    {
        // First row has no vertical predictor. The second sample uses "left"
        // for filters 1 and 4 and half the left component for filter 3.
        foreach (byte filter in new byte[]{0,1,2,3,4})
        {
            int div = filter==3 ? 2 : 1;
            byte Value(int ink) => (byte)(245-(filter is 0 or 2 ? 0 : ink/div));
            var image = Png(2,1,[filter,178,34,34,Value(178),Value(34),Value(34)],2);
            var pair = WorkshopPng.Trace(image,Sector,true);
            Assert.Equal("..RRRRWWWW..",StandDesignGeometry.Pattern(4,12,pair)[0]);
        }
        var all = Png(8,1,[0,178,34,34,245,245,245,0,0,0,65,105,225,255,215,0,46,139,87,255,140,0,147,112,219],2);
        var sector = StandDesignCatalog.FindSector(StandDesignCatalog.CentreSection)!;
        var trace = WorkshopPng.Trace(all,sector,true);
        Assert.Equal(8,trace.Length);
        Assert.Equal("RRWWKKBBYYGGOOPP",StandDesignGeometry.Pattern(6,16,trace)[2]);
        var maximal = trace.Select(c => c with
        {
            LayerName = new string('Я',32),
            LocalMosaic = c.LocalMosaic! with { Rows=6, Columns=16, Mask=new string('1',96) }
        }).ToArray();
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(maximal).Length < 8192);
        Assert.NotNull(StandDesignGeometry.LayerIdentityProblem([..maximal,maximal[0] with { LayerId=Guid.NewGuid() }]));
    }

    [Fact]
    public void APrivateImageMustSurviveASecondCountryAndMayNotHideAnInvalidRegister()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(Path.Combine(_folder,"New.png"), Original());
        var world = CircuitStarts.CreateLinked(99,null);
        var path = Path.Combine(_folder,"combined.json");
        var store = new JsonCampaignStore();
        store.Save(world,path);
        var before = JsonNode.Parse(File.ReadAllText(path))!;
        before["FormatVersion"] = 50;
        File.WriteAllText(path,before.ToJsonString());
        Assert.Throws<InvalidDataException>(()=>store.Load(path));
        var home = world.SelectedOrganizationId!.Value;
        var layers = WorkshopPng.Read(_folder,"New.png",Sector,true);
        var sim = CampaignSimulator.ForLivePilot(world);
        var design = sim.SaveStandDesign(home,null,"Узор",Sector.Id,layers);
        var projection = sim.EstimateStandDesign(design.Id);
        world.SelectOrganization(CircuitStarts.CountryOptions(CircuitStarts.Germany).Last().Group);
        store.Save(world,path,compress:true);
        var loaded = store.Load(path);
        Assert.Equal(world.LinkedCircuit,loaded.LinkedCircuit);
        Assert.Equal(CircuitStarts.Germany,loaded.ActiveCircuit!.Key);
        Assert.Equal(layers,Assert.Single(loaded.StandDesigns).Latest.Layers);
        Assert.Equal(projection.Pattern,CampaignSimulator.ForLivePilot(loaded).EstimateStandDesign(design.Id).Pattern);
        store.Save(loaded,path);
        var altered = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal(50,altered["FormatVersion"]!.GetValue<int>());
        altered["LinkedCircuit"]!["Digest"] = "stale";
        File.WriteAllText(path,altered.ToJsonString());
        Assert.Throws<InvalidDataException>(()=>store.Load(path));
    }

    [Fact]
    public void Changing_the_original_does_not_change_the_local_checkpoint_paid_revision_or_loaded_pattern()
    {
        Directory.CreateDirectory(_folder);
        var file = Path.Combine(_folder,"Mine.png");
        File.WriteAllBytes(file,Original());
        var layers = WorkshopPng.Read(_folder,"Mine.png",Sector,true);
        var digest = Convert.ToHexString(SHA256.HashData(Original()));
        Assert.All(layers,c => Assert.Equal(digest,c.LocalMosaic!.SourceSha256));
        var origin = new WorkshopOrigin(1,100,Owner.Value,null,0);
        var draft = new WorkshopDraft(origin,new DateOnly(2026,7,1),"Ink",Sector.Id,layers,0,[],[]);
        Assert.True(draft.Checkpoint(_folder));
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var design = sim.SaveStandDesign(Owner,null,draft.Title,Sector.Id,layers);
        var expected = new[]{"....RRWW....","....RRWW....","....WW......","....WW......"};
        Assert.Equal(expected,sim.EstimateStandDesign(design.Id).Pattern);
        var order = sim.ConfirmChoreography(Owner,Home,StandDesignCatalog.LayoutIdFor(design.Id,1));
        var reflected = layers.Select(layer=>layer with { Mirrored=true }).ToArray();
        Assert.Equal("....WWRR....",StandDesignGeometry.Pattern(4,12,reflected)[0]);
        var turned = layers.Select(layer=>layer with { QuarterTurns=1 }).ToArray();
        Assert.Equal("....WWRR....",StandDesignGeometry.Pattern(4,12,turned)[0]);
        sim.SaveStandDesign(Owner,design.Id,design.Name,Sector.Id,reflected);
        File.WriteAllBytes(file,Png(1,1,[0,0,0,0],2));
        Assert.NotEqual(digest,WorkshopPng.Read(_folder,"Mine.png",Sector,true)[0].LocalMosaic!.SourceSha256);
        Assert.True(draft.SameContent(WorkshopDraft.Read(_folder,origin)!));
        var store = new JsonCampaignStore();
        var path = Path.Combine(_folder,"campaign.json");
        store.Save(world,path);
        var bytes = File.ReadAllBytes(path);
        Assert.DoesNotContain("Mine.png",Encoding.UTF8.GetString(bytes));
        var loaded = store.Load(path);
        Assert.Equal(expected,Assert.Single(loaded.Choreographies).Pattern);
        Assert.Equal(order.TransactionId,Assert.Single(loaded.Choreographies).TransactionId);
        Assert.Equal(reflected,Assert.Single(loaded.StandDesigns).Latest.Layers);
        store.Save(loaded,path);
        Assert.Equal(bytes,File.ReadAllBytes(path));
        var json = JsonNode.Parse(bytes)!;
        Assert.Equal(50,json["FormatVersion"]!.GetValue<int>());
        void Reject(Action<JsonNode,JsonNode> change)
        {
            var broken = json.DeepClone();
            change(broken,broken["StandDesigns"]![0]!["Revisions"]![0]!["Layers"]![0]!);
            File.WriteAllText(path,broken.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        }
        var unknown = json.DeepClone();
        unknown["StandDesigns"]![0]!["Revisions"]![0]!["Layers"]![0]!["LocalMosaic"]!["ExternalPath"] = "unused.png";
        File.WriteAllText(path,unknown.ToJsonString());
        Assert.Throws<JsonException>(()=>store.Load(path));
        Reject((root,_)=>root["FormatVersion"]=49);
        Reject((_,cut)=>cut["StencilId"]="stripes-v1");
        Reject((_,cut)=>cut["LocalMosaic"]=null);
        Reject((_,cut)=>cut["LocalMosaic"]!["RightsAcknowledged"]=false);
        Reject((_,cut)=>cut["LocalMosaic"]!["SourceSha256"]="missing");
        Reject((_,cut)=>cut["LocalMosaic"]!["Status"]="cleared");
        Reject((_,cut)=>cut["LocalMosaic"]!["Mask"]=new string('1',97));
        Reject((_,cut)=>cut["LocalMosaic"]!["Rows"]=int.MaxValue);
    }
}
