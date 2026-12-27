using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CareerApplication(PersonalNames? Names=null,SupporterIdentity? Identity=null,
    string Nickname="",bool Public=false,CareerAim Aim=CareerAim.None,int Portrait=0,
    string Birthplace="",string? OriginCountry=null)
{
    public SelfDescription Profile()=>SelfDescription.Blank with {
        PrivateNames=Names,Birthplace=Birthplace,OriginCountry=OriginCountry };
    public bool ValidFor(Character person)=>Profile().Valid() && (Identity==null || Identity.IsValid()) &&
        Nickname!=null && Nameplate.Valid(Nickname) && (!Public || Nickname.Length>0) &&
        Enum.IsDefined(Aim) && (Portrait==0 || Portrait is >=CareerPortrait.First and <=CareerPortrait.Last &&
            CareerPortrait.Available(person));
}

public sealed partial class CampaignSimulator
{
    public void BeginWithProfile(CharacterId id,CareerOpening opening,CareerApplication application)
    {
        // Check the whole draft before any history, work or savings exist.
        if (application==null || !Enum.IsDefined(opening) || !application.ValidFor(GetCharacter(id)))
            throw new InvalidOperationException("The selected career details are incomplete.");
        BeginPersonalCareer(id,opening);
        if (application.Identity!=null) SetSupporterIdentity(application.Identity);
        var card=application.Profile();
        if (!card.Same(SelfDescription.Blank)) DescribeSelf(card);
        if (application.Nickname!="") SetSignature(application.Nickname,application.Public);
        if (application.Portrait!=0) RecordCareerPortrait(application.Portrait);
        if (application.Aim!=CareerAim.None) SetPersonalAim(application.Aim);
    }
}
