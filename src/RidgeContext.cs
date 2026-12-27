namespace VSRoofing;

public readonly struct RidgeContext
{
	public required AutoSlopeInfo?[] BelowRidgeInfo { get; init; }

	public required AutoSlopeInfo?[] BackInfo { get; init; }

	public required AutoSlopeInfo?[] BackDownInfo { get; init; }

	public required (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] MatchingRidgeConnect { get; init; }

	public required bool[] RidgeNeighbour { get; init; }

	public bool ConnectsToRoofShapedRidge { get; init; }

	public int SideIndex { get; init; }

	public AutoSlopeInfo OwnInfo { get; init; }
}
