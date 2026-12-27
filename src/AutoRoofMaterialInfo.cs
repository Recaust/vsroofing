using Vintagestory.API.Common;

namespace VSRoofing;

public class AutoRoofMaterialInfo
{
	public AssetLocation[] Code;

	public int Quantity = 1;

	public override string ToString()
	{
		return $"{Quantity} x {Code}";
	}
}
