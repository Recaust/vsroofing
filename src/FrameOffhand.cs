using Vintagestory.API.Common;

namespace VSRoofing;

public struct FrameOffhand
{
	public ItemStack Collectible;

	public EnumTool? Tool;

	public override readonly string ToString()
	{
		return $"Collectible: {Collectible} Tool: {Tool}";
	}
}
