using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum DisplaySetback { Cancelled, NoHolders, Incomplete, SecondEnd, Programme }

/// <summary>Reads the settled print. Current membership and today's ground
/// policy cannot change why an earlier performance was incomplete.</summary>
public sealed record DisplayShortfall(DisplaySetback Reason,EventId Record,int Present,int Required)
{
    public static DisplayShortfall? Read(Choreography order)
    {
        if(order.Cancellation is { } stop) return new(DisplaySetback.Cancelled,stop.HistoryId,0,order.MinimumParticipants);
        if(order.Outcome is not { } result) return null;
        if(result.Result!=ChoreographyResult.Complete)
            return new(result.Participants==0 ? DisplaySetback.NoHolders : DisplaySetback.Incomplete,
                result.HistoryId,result.Participants,order.MinimumParticipants);
        if(order.SecondSector is {Deployment:{ } side} second && second.Result!=ChoreographyResult.Complete)
            return new(DisplaySetback.SecondEnd,side.HistoryId,side.Holders.Count,second.Assignment.Copies*second.HandsPerCopy);
        return order.Edition?.Result==EditionResult.PermissionWithdrawn ?
            new(DisplaySetback.Programme,result.HistoryId,result.Participants,order.MinimumParticipants) : null;
    }
}

/// <summary>Only a separate, paid follow-up gets a receipt. A forecast is a
/// dated headcount. It grants no attendance, refund or permission.</summary>
public sealed record DisplayRevision(ChoreographyId Original,EventId Record,int Forecast)
{
    public const string EvidenceType="StandFollowUp";
    public HistoricalEvent Evidence(Choreography next)
    {
        Guid[] links=[next.OrganizationId.Value,Original.Value,Record.Value,next.Id.Value,next.FixtureId.Value,
            next.ConfirmationHistoryId.Value,next.TransactionId];
        string cost=next.Cost.ToString("G29",System.Globalization.CultureInfo.InvariantCulture);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {links,next.ConfirmedOn,next.LayoutId,next.MinimumParticipants,cost,Forecast});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,next.ConfirmedOn,EvidenceType,"New home display following a recorded setback.",links)
            { RestrictedTo=[next.OrganizationId], Provenance=DataProvenance.Simulated };
    }
}
