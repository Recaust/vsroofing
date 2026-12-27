using ProtoBuf;

namespace VSRoofing;

[ProtoContract]
public struct AutoSlopeCornerInfo
{
	[ProtoMember(1)]
	public int Slope;

	[ProtoMember(2)]
	public AutoSlopePlacement Placement;

	[ProtoMember(3)]
	public string Direction;

	[ProtoMember(4)]
	public EaveVariant SideEaveVariant;

	[ProtoMember(5)]
	public AutoRoofType SourceRoofType;

	public override readonly string ToString()
	{
		return $"{Direction}: {Slope}-{Placement}";
	}

	public static explicit operator AutoSlopeInfo(AutoSlopeCornerInfo self)
	{
		return new AutoSlopeInfo
		{
			Slope = self.Slope,
			Placement = self.Placement
		};
	}
}
