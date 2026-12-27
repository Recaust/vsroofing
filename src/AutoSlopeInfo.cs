using ProtoBuf;

namespace VSRoofing;

[ProtoContract]
public struct AutoSlopeInfo
{
	[ProtoMember(1)]
	public int Slope;

	[ProtoMember(2)]
	public AutoSlopePlacement Placement;

	public override readonly string ToString()
	{
		return $"{Slope}-{Placement}";
	}
}
