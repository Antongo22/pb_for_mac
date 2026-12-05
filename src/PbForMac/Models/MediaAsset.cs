namespace PbForMac.Models;

/// <summary>Embedded original bytes, so projects do not depend on a local Downloads folder.</summary>
public sealed record MediaAsset
{
    public string Name { get; init; } = "";
    public string Data { get; init; } = "";
}
