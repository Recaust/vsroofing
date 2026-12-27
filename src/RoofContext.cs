namespace VSRoofing;

public readonly struct RoofContext
{
	public AutoSlopeInfo? ForwardInfo { get; init; }

	public AutoSlopeInfo? ForwardPerpendicularInfo { get; init; }

	public string? ForwardPerpendicularDirection { get; init; }

	public AutoSlopeInfo? BackwardInfo { get; init; }

	public AutoSlopeInfo? BackwardPerpendicularInfo { get; init; }

	public string? BackwardPerpendicularDirection { get; init; }

	public AutoRoofType BackwardPerpendicularRoofType { get; init; }

	public EaveVariant BackwardPerpendicularSideEaveVariant { get; init; }

	public AutoSlopeCornerInfo? BackwardRidgeCw { get; init; }

	public AutoSlopeCornerInfo? BackwardRidgeCcw { get; init; }

	public AutoSlopeCornerType BackwardCornerType { get; init; }

	public AutoSlopeCornerInfo? BackwardCornerInfo { get; init; }

	public AutoSlopeCornerInfo? BackwardSecondaryCornerInfo { get; init; }

	public AutoSlopeInfo? UpInfo { get; init; }

	public AutoSlopeInfo? DownInfo { get; init; }

	public AutoSlopeInfo? CwInfo { get; init; }

	public AutoSlopeInfo? CcwInfo { get; init; }

	public required string CwDirection { get; init; }

	public required string CcwDirection { get; init; }

	public EaveVariant SideEaveVariant { get; init; }

	public int MaxSlope { get; init; }
}
