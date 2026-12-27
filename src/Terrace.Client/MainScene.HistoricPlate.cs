using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string PortraitCaption(int number)=>number==0 ?
        BiographyText("Campaign portrait withdrawn","Портрет карьеры снят") :
        BiographyText($"Portrait · P-{number:D3}",$"Портрет · P-{number:D3}");

    private Texture2D HistoricPlateImage(int number,CharacterId? person=null) =>
        CircuitPortraits.Filed(person??_world.Career.CharacterId,number) is { } art
            ? CircuitPortraits.Texture(number,art.Sha256) : null;

    private void HistoricPlate(VBoxContainer page,int number)
    {
        if (HistoricPlateImage(number) is { } image)
        {
            var photo=new TextureRect {Name="portrait-record",Texture=image,CustomMinimumSize=new Vector2(158,158),
                SizeFlagsHorizontal=SizeFlags.ShrinkBegin,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,AccessibilityName=PortraitCaption(number)};
            photo.SetMeta("plate",number);
            page.AddChild(photo);
        }
        else OverviewLabel(page,BiographyText("Original illustration unavailable.","Исходная иллюстрация недоступна."),17,MutedInk);
    }
}
