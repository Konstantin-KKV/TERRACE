using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    // The preview and the dated diary resolve the same legal label. A text
    // entry with no unambiguous plate stays as entered, even in neutral mode.
    private void CitizenshipLines(Container host,string key,DateOnly day,IEnumerable<string> initial,LineEdit edit=null)
    {
        var rows=new List<(Control Row,TextureRect Box,Label Caption)>();
        var paper=new VBoxContainer {SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        host.AddChild(paper);
        void Draw(IEnumerable<string> names)
        {
            var labels=names.Select(t=>t.Trim()).Where(t=>t.Length!=0).Take(SupporterIdentity.MaximumEntries).ToList();
            while(rows.Count<Math.Max(edit==null?0:1,labels.Count))
            {
                var row=Columns(paper,8);
                var name=rows.Count==0?key:key+"-"+rows.Count;
                var box=SymbolBlock.Box(row,name);
                var caption=OverviewLabel(row,"",17,Ink);
                caption.Name=name+"-caption";
                caption.SizeFlagsHorizontal=SizeFlags.ExpandFill;
                rows.Add((row,box,caption));
            }
            paper.Visible=labels.Count!=0;
            for(var i=0;i<rows.Count;++i)
            {
                var (row,box,caption)=rows[i];
                row.Visible=i<labels.Count;
                var line=i<labels.Count ? SymbolRegistry.Citizenship(_world,labels[i],day):null;
                var plate=line?.Official;
                SymbolBlock.Set(box,plate,_russian,day);
                caption.Text=line==null ? "" : plate==null
                    ? line.Entered+BiographyText("   ·   text only","   ·   текстовая запись")
                    : plate.Name(_russian);
            }
        }
        Draw(initial);
        if(edit!=null) edit.TextChanged+=text=>Draw(text.Split(';'));
    }
}
