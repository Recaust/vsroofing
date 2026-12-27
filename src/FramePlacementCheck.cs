using ProtoBuf;
using Vintagestory.API.MathTools;

namespace VSRoofing;

[ProtoContract]
public class FramePlacementCheck
{
	[ProtoMember(1)]
	public BlockPos Position;

	[ProtoMember(2)]
	public int ServerBlockId;
}
