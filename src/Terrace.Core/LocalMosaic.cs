using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A private, acknowledged PNG trace. Only compact seat masks enter the campaign.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LocalMosaic(string SourceSha256, int SourceBytes, int SourceWidth, int SourceHeight,
    int Rows, int Columns, string Mask, bool RightsAcknowledged, string Status)
{
    public const string PrivateStatus = "local-unverified-v1";
    public const string Stencil = "private-png-v1";
    public const int MaximumFileBytes = 2 * 1024 * 1024;
    public const int MaximumSide = 512;
    public const int MaximumRows = 6, MaximumColumns = 16, MaximumLayers = 8;

    public bool Valid() => RightsAcknowledged && Status == PrivateStatus &&
        SourceBytes is >= 57 and <= MaximumFileBytes && SourceWidth is > 0 and <= MaximumSide &&
        SourceHeight is > 0 and <= MaximumSide && SourceSha256 is { Length: 64 } &&
        SourceSha256.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F') &&
        Rows is > 0 and <= MaximumRows && Columns is > 0 and <= MaximumColumns &&
        Mask?.Length == Rows * Columns && Mask.Contains('1') && Mask.All(c => c is '0' or '1');

    // Sample the immutable grid after undoing the placement's rotation and reflection.
    internal bool Covers(int row, int column, int width, int height)
    {
        if (Rows is < 1 or > MaximumRows || Columns is < 1 or > MaximumColumns || Mask?.Length != Rows * Columns)
            return false;
        int y = (int)((2L * row + 1) * Rows / (2L * height));
        int x = (int)((2L * column + 1) * Columns / (2L * width));
        return Mask[y * Columns + x] == '1';
    }
}
