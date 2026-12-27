using System.ComponentModel;
using ProtoBuf;

namespace VSRoofing;

[ProtoContract]
public class ConfigData
{
	[ProtoMember(1)]
	[DefaultValue(true)]
	public bool FallThroughFrames { get; set; } = true;

	[ProtoMember(2)]
	public bool SimpleSelectionBoxesWhileBuilding { get; set; } = true;

	[ProtoMember(3)]
	public bool ChiselBlockAlwaysInsulates { get; set; }
}
