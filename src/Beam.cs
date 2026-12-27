using System;
using Vintagestory.API.MathTools;

namespace VSRoofing;

public class Beam
{
	public Vec3f Start;

	public Vec3f End;

	public string Key()
	{
		string text = PointKey(Start);
		string text2 = PointKey(End);
		if (string.CompareOrdinal(text, text2) <= 0)
		{
			return text + "|" + text2;
		}
		return text2 + "|" + text;
	}

	private static string PointKey(Vec3f point)
	{
		int value = (int)Math.Round(point.X * 32f);
		int value2 = (int)Math.Round(point.Y * 32f);
		int value3 = (int)Math.Round(point.Z * 32f);
		return $"{value},{value2},{value3}";
	}

	public static Beam FromKey(string key)
	{
		string[] array = key.Split('|');
		return new Beam
		{
			Start = PointFromKey(array[0]),
			End = PointFromKey(array[1])
		};
	}

	private static Vec3f PointFromKey(string pointKey)
	{
		string[] array = pointKey.Split(',');
		return new Vec3f((float)int.Parse(array[0]) / 32f, (float)int.Parse(array[1]) / 32f, (float)int.Parse(array[2]) / 32f);
	}

	public override string ToString()
	{
		return $"{Start} : {End}";
	}
}
