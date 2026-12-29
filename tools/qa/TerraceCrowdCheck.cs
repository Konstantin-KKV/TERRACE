// Compiled only with -p:TerraceCrowdQa=1. The ordinary client has neither
// a synthetic audience setter nor a stream of per-spectator data.
using Godot;
using System.Collections.Generic;
using Terrace.Application;

public partial class StandSectionProof
{
    private bool _study, _during;
    private int _priorMonth;
    private readonly List<Vector2> _marks=new(2500);
    private readonly Dictionary<int,Vector2> _party=new();
    private readonly List<Vector4> _studyDresses=new(2500);
    private Vector2 _cropOrigin;
    private float _cropScale;

    internal bool StartAudienceStudy(int seed)
    {
        if (_study || IsResult || _audience!=null || Name!="design-sector-proof") return false;
        _priorMonth=_seasonMonth;
        _seasonMonth=System.Array.IndexOf(OS.GetCmdlineUserArgs(),"--july")>=0 ? 7 : 1;
        _study=true;
        IsResult=true;
        _audience=new EndAtmosphere(seed,null,null,null,null);
        SetMeta("audit_markers",System.Array.Empty<Vector2>());
        QueueRedraw();
        return true;
    }

    internal void StudyGroupRail(bool enabled)
    {
        if (!_study) return;
        GroupBanner=enabled;
        if (!enabled && HasMeta("audit_anchor")) RemoveMeta("audit_anchor");
        QueueRedraw();
    }

    partial void StudyAnchor(Vector2 post)
    {
        if (_study) SetMeta("audit_anchor",post/_cropScale+_cropOrigin);
    }

    internal void EndAudienceStudy()
    {
        if (!_study) return;
        StudyGroupRail(false);
        _study=_during=IsResult=false;
        _seasonMonth=_priorMonth;
        _audience=null;
        RemoveMeta("audit_markers");
        RemoveMeta("audit_wardrobe");
        RemoveMeta("audit_gallery");
        if (HasMeta("audit_party")) RemoveMeta("audit_party");
        QueueRedraw();
    }

    partial void StudyProjection(Vector2 origin,float scale)
    {
        if (!_study) return;
        _cropOrigin=origin;
        _cropScale=scale;
        _during=true;
        _marks.Clear();
        _studyDresses.Clear();
        _party.Clear();
    }

    partial void StudySpectator(Vector2 feet, float height, int silhouette, int garment, bool mirror)
    {
        if (!_during) return;
        _marks.Add(feet/_cropScale+_cropOrigin);
        _studyDresses.Add(new(height/_cropScale,silhouette,garment,mirror ? 1 : 0));
    }

    partial void StudyTicket(Vector2 feet,int rank)
    {
        if (_study && _people>0 && _gripCount==0) _party.Add(rank,feet/_cropScale+_cropOrigin);
    }

    partial void StudyParty()
    {
        if (!_study) return;
        var seats=new Vector2[_party.Count];
        for (int i=0;i<seats.Length;i++) seats[i]=_party[i];
        SetMeta("audit_party",seats);
    }

    partial void StudyBoundary(bool gallery)
    {
        if (!_during) return;
        if (gallery) SetMeta("audit_gallery",_marks.Count);
        else
        {
            _during=false;
            SetMeta("audit_markers",_marks.ToArray());
            SetMeta("audit_wardrobe",_studyDresses.ToArray());
        }
    }
}
