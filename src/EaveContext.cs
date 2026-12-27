namespace VSRoofing;

public readonly struct EaveContext
{
	public AutoSlopeInfo? UpForwardInfo { get; init; }

	public AutoSlopeInfo? ForwardPerpendicularInfo { get; init; }

	public string? ForwardPerpendicularDirection { get; init; }

	public AutoSlopeInfo? UpForwardCwInfo { get; init; }

	public EaveVariant UpForwardCwSideEaveVariant { get; init; }

	public required string CwDirection { get; init; }

	public AutoSlopeInfo? UpForwardCcwInfo { get; init; }

	public EaveVariant UpForwardCcwSideEaveVariant { get; init; }

	public required string CcwDirection { get; init; }
}
