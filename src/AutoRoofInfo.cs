using ProtoBuf;

namespace VSRoofing;

[ProtoContract]
public struct AutoRoofInfo
{
	[ProtoMember(1)]
	public bool LeftBeam;

	[ProtoMember(2)]
	public bool RightBeam;

	[ProtoMember(3)]
	public bool TopBeam;

	[ProtoMember(4)]
	public bool CornerRightBeam;

	[ProtoMember(5)]
	public bool LeftEdge;

	[ProtoMember(6)]
	public bool RightEdge;

	[ProtoMember(7)]
	public bool BottomBeam;

	public override readonly string ToString()
	{
		return $"{LeftBeam}-{RightBeam}-{TopBeam}-{BottomBeam}";
	}
}
