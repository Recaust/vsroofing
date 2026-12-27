using Vintagestory.API.MathTools;

namespace VSRoofing;

public class AutoRoofShape
{
	public AutoRoofSlope[] Slopes;

	public int[] Rows;

	public int Columns;

	public Vec3f Offset = new Vec3f();

	public bool Frostable;
}
