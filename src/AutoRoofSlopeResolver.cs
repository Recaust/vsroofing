using System.Diagnostics.CodeAnalysis;

namespace VSRoofing;

public static class AutoRoofSlopeResolver
{
	private static (AutoSlopeCornerType cornerType, AutoSlopeCornerInfo? cornerInfo, AutoSlopeCornerInfo? secondaryCornerInfo) ResolveBackwardCorner(RoofContext ctx)
	{
		return (cornerType: ctx.BackwardCornerType, cornerInfo: ctx.BackwardCornerInfo, secondaryCornerInfo: ctx.BackwardSecondaryCornerInfo);
	}

	private static (AutoSlopeCornerType cornerType, AutoSlopeCornerInfo? cornerInfo, AutoSlopeCornerInfo? secondaryCornerInfo) ResolveBackwardInnerCorner(RoofContext ctx)
	{
		if (ctx.BackwardPerpendicularInfo.HasValue && BackwardPerpendicularCanFormCorner(ctx))
		{
			AutoSlopeInfo value = ctx.BackwardPerpendicularInfo.Value;
			AutoSlopeCornerInfo value2 = new AutoSlopeCornerInfo
			{
				Slope = value.Slope,
				Placement = value.Placement,
				Direction = ctx.BackwardPerpendicularDirection,
				SourceRoofType = ctx.BackwardPerpendicularRoofType
			};
			return (cornerType: AutoSlopeCornerType.Inner, cornerInfo: value2, secondaryCornerInfo: null);
		}
		if (ctx.BackwardRidgeCw.HasValue || ctx.BackwardRidgeCcw.HasValue)
		{
			return (cornerType: AutoSlopeCornerType.InnerRidge, cornerInfo: ctx.BackwardRidgeCw, secondaryCornerInfo: ctx.BackwardRidgeCcw);
		}
		return (cornerType: AutoSlopeCornerType.None, cornerInfo: null, secondaryCornerInfo: null);
	}

	private static bool BackwardPerpendicularCanFormCorner(RoofContext ctx)
	{
		if (ctx.BackwardPerpendicularRoofType != AutoRoofType.Eave)
		{
			return true;
		}
		return ctx.BackwardPerpendicularSideEaveVariant switch
		{
			EaveVariant.None => true, 
			EaveVariant.Left => ctx.BackwardPerpendicularDirection == ctx.CwDirection, 
			EaveVariant.Right => ctx.BackwardPerpendicularDirection == ctx.CcwDirection, 
			_ => false, 
		};
	}

	public static (AutoSlopeInfo info, AutoSlopeCornerType cornerType, (AutoSlopeCornerInfo? cw, AutoSlopeCornerInfo? ccw) corner) ResolveStandardSlope(RoofContext ctx)
	{
		AutoSlopeInfo item = new AutoSlopeInfo
		{
			Slope = 3,
			Placement = AutoSlopePlacement.Middle
		};
		AutoSlopeCornerType item2;
		AutoSlopeCornerInfo? item3;
		AutoSlopeCornerInfo? item4;
		if (ctx.ForwardInfo.HasValue && ctx.BackwardInfo.HasValue)
		{
			item.Slope = 1;
			item.Placement = AutoSlopePlacement.Middle;
			(item2, item3, item4) = ResolveBackwardCorner(ctx);
			return (info: item, cornerType: item2, corner: (item3, item4));
		}
		if (ctx.ForwardInfo.HasValue)
		{
			AutoSlopeInfo? forwardInfo = ctx.ForwardInfo;
			item.Slope = ((forwardInfo.HasValue && forwardInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Middle) ? 1 : 2);
			item.Placement = AutoSlopePlacement.Lower;
			(item2, item3, item4) = ResolveBackwardInnerCorner(ctx);
			return (info: item, cornerType: item2, corner: (item3, item4));
		}
		if (ctx.ForwardPerpendicularInfo.HasValue && ctx.SideEaveVariant == EaveVariant.None)
		{
			AutoSlopeInfo value = ctx.ForwardPerpendicularInfo.Value;
			if (!((ctx.ForwardPerpendicularDirection == ctx.CwDirection) ? ctx.CcwInfo : ctx.CwInfo).HasValue)
			{
				item = value;
				item2 = AutoSlopeCornerType.Outer;
				item3 = new AutoSlopeCornerInfo
				{
					Slope = value.Slope,
					Placement = value.Placement,
					Direction = ctx.ForwardPerpendicularDirection
				};
				return (info: item, cornerType: item2, corner: (cw: item3, ccw: null));
			}
			if (ctx.BackwardInfo.HasValue)
			{
				AutoSlopeInfo? forwardInfo = ctx.BackwardInfo;
				item.Slope = ((forwardInfo.HasValue && forwardInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Middle) ? 1 : 2);
				item.Placement = AutoSlopePlacement.Upper;
				(item2, item3, item4) = ResolveBackwardCorner(ctx);
				return (info: item, cornerType: item2, corner: (item3, item4));
			}
			item = value;
			return (info: item, cornerType: AutoSlopeCornerType.None, corner: (cw: null, ccw: null));
		}
		if (ctx.BackwardInfo.HasValue)
		{
			AutoSlopeInfo? forwardInfo = ctx.BackwardInfo;
			item.Slope = ((forwardInfo.HasValue && forwardInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Middle) ? 1 : 2);
			item.Placement = AutoSlopePlacement.Upper;
			(item2, item3, item4) = ResolveBackwardCorner(ctx);
			return (info: item, cornerType: item2, corner: (item3, item4));
		}
		if (ctx.MaxSlope > 4)
		{
			if (ctx.UpInfo.HasValue && ctx.DownInfo.HasValue)
			{
				item.Slope = 5;
				item.Placement = AutoSlopePlacement.Middle;
			}
			else if (ctx.UpInfo.HasValue)
			{
				AutoSlopeInfo? forwardInfo = ctx.UpInfo;
				item.Slope = ((forwardInfo.HasValue && forwardInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Middle) ? 5 : 4);
				item.Placement = AutoSlopePlacement.Lower;
			}
			else if (ctx.DownInfo.HasValue)
			{
				AutoSlopeInfo? forwardInfo = ctx.DownInfo;
				item.Slope = ((forwardInfo.HasValue && forwardInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Middle) ? 5 : 4);
				item.Placement = AutoSlopePlacement.Upper;
			}
		}
		else if (ctx.MaxSlope > 3)
		{
			if (ctx.UpInfo.HasValue)
			{
				item.Slope = 4;
				item.Placement = AutoSlopePlacement.Lower;
			}
			else if (ctx.DownInfo.HasValue)
			{
				item.Slope = 4;
				item.Placement = AutoSlopePlacement.Upper;
			}
		}
		(item2, item3, item4) = ResolveBackwardInnerCorner(ctx);
		return (info: item, cornerType: item2, corner: (item3, item4));
	}

	public static (AutoSlopeInfo info, AutoSlopeCornerType cornerType, AutoSlopeCornerInfo? corner) ResolveEaveSlope(EaveContext ctx)
	{
		AutoSlopeInfo item = new AutoSlopeInfo
		{
			Slope = 3,
			Placement = AutoSlopePlacement.Middle
		};
		AutoSlopeCornerInfo? item2 = null;
		AutoSlopeCornerType item3 = AutoSlopeCornerType.None;
		if (ctx.UpForwardInfo.HasValue)
		{
			item.Slope = ctx.UpForwardInfo?.Slope ?? 3;
			AutoSlopeInfo? upForwardInfo = ctx.UpForwardInfo;
			item.Placement = ((upForwardInfo.HasValue && upForwardInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Middle) ? AutoSlopePlacement.Middle : AutoSlopePlacement.Upper);
			if (IsBottomOfSlope(ctx.UpForwardCwInfo))
			{
				AutoSlopeInfo value = ctx.UpForwardCwInfo.Value;
				item3 = AutoSlopeCornerType.Inner;
				item2 = new AutoSlopeCornerInfo
				{
					Slope = value.Slope,
					Placement = ((value.Placement == AutoSlopePlacement.Middle) ? AutoSlopePlacement.Middle : AutoSlopePlacement.Upper),
					Direction = ctx.CwDirection,
					SideEaveVariant = ctx.UpForwardCwSideEaveVariant
				};
			}
			else if (IsBottomOfSlope(ctx.UpForwardCcwInfo))
			{
				AutoSlopeInfo value2 = ctx.UpForwardCcwInfo.Value;
				item3 = AutoSlopeCornerType.Inner;
				item2 = new AutoSlopeCornerInfo
				{
					Slope = value2.Slope,
					Placement = ((value2.Placement == AutoSlopePlacement.Middle) ? AutoSlopePlacement.Middle : AutoSlopePlacement.Upper),
					Direction = ctx.CcwDirection,
					SideEaveVariant = ctx.UpForwardCcwSideEaveVariant
				};
			}
		}
		else if (ctx.ForwardPerpendicularInfo.HasValue)
		{
			item = ctx.ForwardPerpendicularInfo.Value;
			item3 = AutoSlopeCornerType.Outer;
			item2 = new AutoSlopeCornerInfo
			{
				Slope = item.Slope,
				Placement = item.Placement,
				Direction = ctx.ForwardPerpendicularDirection
			};
		}
		return (info: item, cornerType: item3, corner: item2);
	}

	private static bool IsBottomOfSlope([NotNullWhen(true)] AutoSlopeInfo? info)
	{
		if (!info.HasValue || info.GetValueOrDefault().Placement != AutoSlopePlacement.Lower)
		{
			if (!info.HasValue)
			{
				return false;
			}
			return info.GetValueOrDefault().Slope == 3;
		}
		return true;
	}

	public static AutoSlopeInfo? ResolveRidgeDirectionSlope(AutoSlopeInfo? backInfo, AutoSlopeInfo? backDownInfo)
	{
		if (backInfo.HasValue)
		{
			AutoSlopeInfo value = backInfo.Value;
			if (value.Slope == 1 && value.Placement == AutoSlopePlacement.Lower)
			{
				return new AutoSlopeInfo
				{
					Slope = 1,
					Placement = AutoSlopePlacement.Middle
				};
			}
			return new AutoSlopeInfo
			{
				Slope = ((value.Placement == AutoSlopePlacement.Middle) ? 1 : 2),
				Placement = AutoSlopePlacement.Upper
			};
		}
		if (backDownInfo.HasValue)
		{
			AutoSlopeInfo value2 = backDownInfo.Value;
			return new AutoSlopeInfo
			{
				Slope = value2.Slope,
				Placement = ((value2.Slope == 3) ? AutoSlopePlacement.Middle : AutoSlopePlacement.Lower)
			};
		}
		return null;
	}

	public static (AutoSlopeInfo?[] ridgeInfo, (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] ridgeConnectInfo) ResolveRidgeSlope(RidgeContext ctx)
	{
		AutoSlopeInfo?[] array = new AutoSlopeInfo?[4];
		(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] array2 = new (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[4]
		{
			(null, null),
			(null, null),
			(null, null),
			(null, null)
		};
		for (int i = 0; i < array.Length; i++)
		{
			AutoSlopeInfo? autoSlopeInfo = ctx.BelowRidgeInfo[i];
			if (autoSlopeInfo.HasValue && autoSlopeInfo.GetValueOrDefault().Slope == 5)
			{
				AutoSlopeInfo value = autoSlopeInfo.Value;
				value.Placement = AutoSlopePlacement.Middle;
				array[i] = value;
			}
		}
		for (int j = 0; j < 4; j++)
		{
			if (!array[j].HasValue)
			{
				AutoSlopeInfo? autoSlopeInfo2 = ResolveRidgeDirectionSlope(ctx.BackInfo[j], ctx.BackDownInfo[j]);
				if (autoSlopeInfo2.HasValue)
				{
					array[j] = autoSlopeInfo2;
				}
				else
				{
					array2[j] = ctx.MatchingRidgeConnect[j];
				}
			}
		}
		if (NoRoofDefinesTheShape(array) && !ctx.ConnectsToRoofShapedRidge)
		{
			bool[] array3 = StandaloneRidgePanels(ctx.RidgeNeighbour, ctx.SideIndex);
			for (int k = 0; k < 4; k++)
			{
				if (array3[k])
				{
					array[k] = ctx.OwnInfo;
				}
			}
		}
		return (ridgeInfo: array, ridgeConnectInfo: array2);
	}

	private static int Opposite(int direction)
	{
		return (direction + 2) % 4;
	}

	public static bool NoRoofDefinesTheShape(AutoSlopeInfo?[] ridgeInfo)
	{
		for (int i = 0; i < 4; i++)
		{
			if (ridgeInfo[i].HasValue)
			{
				return false;
			}
		}
		return true;
	}

	public static bool[] StandaloneRidgePanels(bool[] ridgeNeighbour, int sideIndex)
	{
		int num = 0;
		int num2 = 0;
		for (int i = 0; i < 4; i++)
		{
			if (ridgeNeighbour[i])
			{
				num++;
				num2 = i;
			}
		}
		bool[] array = new bool[4];
		if (num > 1)
		{
			for (int j = 0; j < 4; j++)
			{
				array[j] = !ridgeNeighbour[j];
			}
			return array;
		}
		int num3 = ((num == 0) ? sideIndex : num2);
		for (int k = 0; k < 4; k++)
		{
			array[k] = k != num3 && k != Opposite(num3);
		}
		return array;
	}
}
