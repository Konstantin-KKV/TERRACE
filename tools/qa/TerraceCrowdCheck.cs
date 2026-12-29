// Compiled only with -p:TerraceCrowdQa=1. The ordinary client has neither
// a synthetic audience setter nor a stream of per-spectator data.
using Godot;
using System.Collections.Generic;
using Terrace.Application;

public partial class StandSectionProof
{
    private bool _study, _during;
    private readonly List<Vector2> _marks=new(2500);
    private Vector2 _cropOrigin;
    private float _cropScale;

    internal bool StartAudienceStudy(int seed)
    {
        if (_study || IsResult || _audience!=null || Name!="design-sector-proof") return false;
        _study=true;
        IsResult=true;
        _audience=new EndAtmosphere(seed,null,null,null,null);
        SetMeta("audit_markers",System.Array.Empty<Vector2>());
        QueueRedraw();
        return true;
    }

    internal void EndAudienceStudy()
    {
        if (!_study) return;
        _study=_during=IsResult=false;
        _audience=null;
        RemoveMeta("audit_markers");
        RemoveMeta("audit_gallery");
        QueueRedraw();
    }

    partial void StudyProjection(Vector2 origin,float scale)
    {
        if (!_study) return;
        _cropOrigin=origin;
        _cropScale=scale;
        _during=true;
        _marks.Clear();
    }

    partial void StudySpectator(Vector2 feet)
    {
        if (_during) _marks.Add(feet/_cropScale+_cropOrigin);
    }

    partial void StudyBoundary(bool gallery)
    {
        if (!_during) return;
        if (gallery) SetMeta("audit_gallery",_marks.Count);
        else
        {
            _during=false;
            SetMeta("audit_markers",_marks.ToArray());
        }
    }
}
