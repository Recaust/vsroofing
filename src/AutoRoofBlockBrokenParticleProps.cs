using System.IO;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace VSRoofing;

public class AutoRoofBlockBrokenParticleProps : BlockBrokenParticleProps
{
	public int[] rgbaColors = new int[0];

	private int nextColorIndex;

	public override int GetRgbaColor(ICoreClientAPI capi)
	{
		if (rgbaColors.Length == 0)
		{
			return 0;
		}
		nextColorIndex = (nextColorIndex + 1) % rgbaColors.Length;
		return rgbaColors[nextColorIndex];
	}

	public override void ToBytes(BinaryWriter writer)
	{
		base.ToBytes(writer);
		writer.Write(rgbaColors.Length);
		int[] array = rgbaColors;
		foreach (int value in array)
		{
			writer.Write(value);
		}
	}

	public override void FromBytes(ref BinarySpanReader reader, IWorldAccessor resolver)
	{
		base.FromBytes(ref reader, resolver);
		rgbaColors = new int[reader.ReadInt32()];
		for (int i = 0; i < rgbaColors.Length; i++)
		{
			rgbaColors[i] = reader.ReadInt32();
		}
	}
}
