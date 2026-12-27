using System;
using Vintagestory.API.MathTools;

namespace VSRoofing;

internal static class Utils
{
	private static readonly (int DEPTH, int HEIGHT)[,] DEPTH_HEIGHT_OFFSET = new (int, int)[5, 3]
	{
		{
			(0, 0),
			(-1, 0),
			(-2, 0)
		},
		{
			(0, 0),
			(0, 0),
			(-1, 0)
		},
		{
			(0, 0),
			(0, 0),
			(0, 0)
		},
		{
			(0, 0),
			(0, 0),
			(0, -1)
		},
		{
			(0, 0),
			(0, -1),
			(0, -2)
		}
	};

	public static float DistanceToSegment(Vec3f point, Vec3f start, Vec3f end)
	{
		Vec3f vec3f = end - start;
		float num = vec3f.Dot(vec3f);
		float num2 = 0f;
		if (num > 0f)
		{
			num2 = GameMath.Clamp((point - start).Dot(vec3f) / num, 0f, 1f);
		}
		Vec3f vec3f2 = start + vec3f * num2;
		return (point - vec3f2).Length();
	}

	public static Vec3f RotateAboutCenter(Vec3f vec, float deg)
	{
		Vec3f vec3f = vec.Clone();
		vec3f.Sub(new Vec3f(0.5f, 0f, 0.5f));
		Vec3f vec3f2 = vec3f.RotatedCopy(deg);
		vec3f2.Add(new Vec3f(0.5f, 0f, 0.5f));
		return vec3f2;
	}

	public static Vec3f SolveVectorAtZValue(Vec3f p1, Vec3f p2, float zVal)
	{
		Vec3f vec3f = p2 - p1;
		float num = (zVal - p1.Z) / vec3f.Z;
		float num2 = ZeroClamp(p1.X + num * vec3f.X);
		float num3 = ZeroClamp(p1.Y + num * vec3f.Y);
		if (num3 > 1f)
		{
			Vec3f vec3f2 = p1.Clone();
			Vec3f vec3f3 = p2.Clone();
			vec3f2.Z = (vec3f3.Z = zVal);
			return SolveVectorAtYValue(vec3f2, vec3f3, 1f);
		}
		if (num3 < 0f)
		{
			Vec3f vec3f4 = p1.Clone();
			Vec3f vec3f5 = p2.Clone();
			vec3f4.Z = (vec3f5.Z = zVal);
			return SolveVectorAtYValue(vec3f4, vec3f5, 0f);
		}
		if (num2 > 1f)
		{
			Vec3f vec3f6 = p1.Clone();
			Vec3f vec3f7 = p2.Clone();
			vec3f6.Z = (vec3f7.Z = zVal);
			return SolveVectorAtXValue(vec3f6, vec3f7, 1f);
		}
		if (num2 < 0f)
		{
			Vec3f vec3f8 = p1.Clone();
			Vec3f vec3f9 = p2.Clone();
			vec3f8.Z = (vec3f9.Z = zVal);
			return SolveVectorAtXValue(vec3f8, vec3f9, 0f);
		}
		return new Vec3f(num2, num3, zVal);
	}

	public static Vec3f SolveVectorAtXValue(Vec3f p1, Vec3f p2, float xVal)
	{
		Vec3f vec3f = p2 - p1;
		float num = (xVal - p1.X) / vec3f.X;
		float num2 = ZeroClamp(p1.Z + num * vec3f.Z);
		float num3 = ZeroClamp(p1.Y + num * vec3f.Y);
		if (num3 > 1f)
		{
			Vec3f vec3f2 = p1.Clone();
			Vec3f vec3f3 = p2.Clone();
			vec3f2.X = (vec3f3.X = xVal);
			return SolveVectorAtYValue(vec3f2, vec3f3, 1f);
		}
		if (num3 < 0f)
		{
			Vec3f vec3f4 = p1.Clone();
			Vec3f vec3f5 = p2.Clone();
			vec3f4.X = (vec3f5.X = xVal);
			return SolveVectorAtYValue(vec3f4, vec3f5, 0f);
		}
		if (num2 > 1f)
		{
			Vec3f vec3f6 = p1.Clone();
			Vec3f vec3f7 = p2.Clone();
			vec3f6.X = (vec3f7.X = xVal);
			return SolveVectorAtZValue(vec3f6, vec3f7, 1f);
		}
		if (num2 < 0f)
		{
			Vec3f vec3f8 = p1.Clone();
			Vec3f vec3f9 = p2.Clone();
			vec3f8.X = (vec3f9.X = xVal);
			return SolveVectorAtZValue(vec3f8, vec3f9, 0f);
		}
		return new Vec3f(xVal, num3, num2);
	}

	public static Vec3f SolveVectorAtYValue(Vec3f p1, Vec3f p2, float yVal)
	{
		Vec3f vec3f = p2 - p1;
		float num = (yVal - p1.Y) / vec3f.Y;
		float num2 = ZeroClamp(p1.X + num * vec3f.X);
		float num3 = ZeroClamp(p1.Z + num * vec3f.Z);
		if (num3 > 1f)
		{
			Vec3f vec3f2 = p1.Clone();
			Vec3f vec3f3 = p2.Clone();
			vec3f2.Z = (vec3f3.Z = yVal);
			return SolveVectorAtZValue(vec3f2, vec3f3, 1f);
		}
		if (num3 < 0f)
		{
			Vec3f vec3f4 = p1.Clone();
			Vec3f vec3f5 = p2.Clone();
			vec3f4.Z = (vec3f5.Z = yVal);
			return SolveVectorAtZValue(vec3f4, vec3f5, 0f);
		}
		if (num2 > 1f)
		{
			Vec3f vec3f6 = p1.Clone();
			Vec3f vec3f7 = p2.Clone();
			vec3f6.Z = (vec3f7.Z = yVal);
			return SolveVectorAtXValue(vec3f6, vec3f7, 1f);
		}
		if (num2 < 0f)
		{
			Vec3f vec3f8 = p1.Clone();
			Vec3f vec3f9 = p2.Clone();
			vec3f8.Z = (vec3f9.Z = yVal);
			return SolveVectorAtXValue(vec3f8, vec3f9, 0f);
		}
		return new Vec3f(num2, yVal, num3);
	}

	public static Vec3f ClampVectorToRange(Vec3f v, float min = 0f, float max = 1f)
	{
		v.X = Math.Clamp(v.X, min, max);
		v.Y = Math.Clamp(v.Y, min, max);
		v.Z = Math.Clamp(v.Z, min, max);
		return v;
	}

	public static (Vec3f Start, Vec3f End) CreateInnerCornerBeam(AutoSlopeInfo primary, AutoSlopeInfo secondary, bool isCCW)
	{
		float num = ((primary.Slope >= 3) ? ((float)(primary.Slope - 2)) : (1f / (float)(4 - primary.Slope)));
		float num2 = ((secondary.Slope >= 3) ? ((float)(secondary.Slope - 2)) : (1f / (float)(4 - secondary.Slope)));
		Vec3f vec3f = new Vec3f(0f - num, 1f, 0f);
		Vec3f vec3f2;
		Vec3f vec3f3;
		Vec3f vec3f4;
		if (isCCW)
		{
			vec3f2 = new Vec3f(0f, 1f, num2);
			vec3f3 = new Vec3f(0f, 0f, 1f);
			vec3f4 = new Vec3f(0f, 0f, 1f);
		}
		else
		{
			vec3f2 = new Vec3f(0f, 1f, 0f - num2);
			vec3f3 = new Vec3f(0f, 0f, 0f);
			vec3f4 = new Vec3f(0f, 0f, 0f);
		}
		vec3f3.X += DEPTH_HEIGHT_OFFSET[primary.Slope - 1, (int)primary.Placement].DEPTH;
		vec3f3.Y += DEPTH_HEIGHT_OFFSET[primary.Slope - 1, (int)primary.Placement].HEIGHT;
		vec3f4.Z += DEPTH_HEIGHT_OFFSET[secondary.Slope - 1, (int)secondary.Placement].DEPTH * ((!isCCW) ? 1 : (-1));
		vec3f4.Y += DEPTH_HEIGHT_OFFSET[secondary.Slope - 1, (int)secondary.Placement].HEIGHT;
		Vec3f vec3f5 = vec3f.Cross(vec3f2);
		float num3 = vec3f5.Length();
		Vec3f vec3f6 = (vec3f5.Cross(vec3f2) * (vec3f.Dot(vec3f3) * -1f) + vec3f.Cross(vec3f5) * (vec3f2.Dot(vec3f4) * -1f)) / (num3 * num3);
		bool flag = true;
		float num4 = float.NegativeInfinity;
		float num5 = float.PositiveInfinity;
		for (int i = 0; i < 3; i++)
		{
			if (Math.Abs(vec3f5[i]) < float.Epsilon)
			{
				if (!(0f <= vec3f6[i]) || !(vec3f6[i] <= 1f))
				{
					flag = false;
					break;
				}
				continue;
			}
			float val = (0f - vec3f6[i]) / vec3f5[i];
			float val2 = (1f - vec3f6[i]) / vec3f5[i];
			float val3 = Math.Min(val, val2);
			float val4 = Math.Max(val, val2);
			num4 = Math.Max(val3, num4);
			num5 = Math.Min(val4, num5);
			if (num4 >= num5)
			{
				flag = false;
				break;
			}
		}
		Vec3f item = (flag ? vec3f6.AddCopy(vec3f5 * num4) : null);
		Vec3f item2 = (flag ? vec3f6.AddCopy(vec3f5 * num5) : null);
		return (Start: item, End: item2);
	}

	public static (Vec3f Start, Vec3f End) CreateInnerCornerBeam(AutoSlopeInfo primary, AutoSlopeInfo secondary, bool isCCW, Cuboidf boundingBox)
	{
		float num = ((primary.Slope >= 3) ? ((float)(primary.Slope - 2)) : (1f / (float)(4 - primary.Slope)));
		float num2 = ((secondary.Slope >= 3) ? ((float)(secondary.Slope - 2)) : (1f / (float)(4 - secondary.Slope)));
		Vec3f vec3f = new Vec3f(0f - num, 1f, 0f);
		Vec3f vec3f2;
		Vec3f vec3f3;
		Vec3f vec3f4;
		if (isCCW)
		{
			vec3f2 = new Vec3f(0f, 1f, num2);
			vec3f3 = new Vec3f(0f, 0f, 1f);
			vec3f4 = new Vec3f(0f, 0f, 1f);
		}
		else
		{
			vec3f2 = new Vec3f(0f, 1f, 0f - num2);
			vec3f3 = new Vec3f(0f, 0f, 0f);
			vec3f4 = new Vec3f(0f, 0f, 0f);
		}
		vec3f3.X += DEPTH_HEIGHT_OFFSET[primary.Slope - 1, (int)primary.Placement].DEPTH;
		vec3f3.Y += DEPTH_HEIGHT_OFFSET[primary.Slope - 1, (int)primary.Placement].HEIGHT;
		vec3f4.Z += DEPTH_HEIGHT_OFFSET[secondary.Slope - 1, (int)secondary.Placement].DEPTH * ((!isCCW) ? 1 : (-1));
		vec3f4.Y += DEPTH_HEIGHT_OFFSET[secondary.Slope - 1, (int)secondary.Placement].HEIGHT;
		Vec3f vec3f5 = vec3f.Cross(vec3f2);
		float num3 = vec3f5.Length();
		Vec3f vec3f6 = (vec3f5.Cross(vec3f2) * (vec3f.Dot(vec3f3) * -1f) + vec3f.Cross(vec3f5) * (vec3f2.Dot(vec3f4) * -1f)) / (num3 * num3);
		bool flag = true;
		float num4 = float.NegativeInfinity;
		float num5 = float.PositiveInfinity;
		for (int i = 0; i < 3; i++)
		{
			if (Math.Abs(vec3f5[i]) < float.Epsilon)
			{
				if (!(boundingBox[i] <= vec3f6[i]) || !(vec3f6[i] <= boundingBox[i + 3]))
				{
					flag = false;
					break;
				}
				continue;
			}
			float val = (boundingBox[i] - vec3f6[i]) / vec3f5[i];
			float val2 = (boundingBox[i + 3] - float.Epsilon - vec3f6[i]) / vec3f5[i];
			float val3 = Math.Min(val, val2);
			float val4 = Math.Max(val, val2);
			num4 = Math.Max(val3, num4);
			num5 = Math.Min(val4, num5);
			if (num4 >= num5)
			{
				flag = false;
				break;
			}
		}
		Vec3f item = (flag ? vec3f6.AddCopy(vec3f5 * num4) : null);
		Vec3f item2 = (flag ? vec3f6.AddCopy(vec3f5 * num5) : null);
		return (Start: item, End: item2);
	}

	public static bool AlmostEqual(float x, float y, float epsilon)
	{
		if (x == y)
		{
			return true;
		}
		float num = Math.Abs(x);
		float num2 = Math.Abs(y);
		float num3 = Math.Abs(x - y);
		if (x * y == 0f)
		{
			return num3 < epsilon * epsilon;
		}
		if (num + num2 == num3)
		{
			return num3 < epsilon;
		}
		return num3 / (num + num2) < epsilon;
	}

	public static float ZeroClamp(float value, float epsilon = 1E-06f)
	{
		if (!(Math.Abs(value) < epsilon))
		{
			return value;
		}
		return 0f;
	}

	public static float Snap01(float value, float epsilon = 1E-06f)
	{
		if (MathF.Abs(value) < epsilon)
		{
			return 0f;
		}
		if (MathF.Abs(value - 1f) < epsilon)
		{
			return 1f;
		}
		return value;
	}
}
