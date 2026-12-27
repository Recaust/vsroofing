using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace VSRoofing;

public class CollectibleBehaviorPlaceFrame : CollectibleBehavior
{
	private SkillItem[] toolModes;

	private SkillItem[] advancedToolModes;

	private SkillItem[] advancedEaveToolModes;

	private SkillItem[] advancedRidgeToolModes;

	private LoadedTexture[] standardTextures;

	private LoadedTexture[] eaveTextures;

	private LoadedTexture[] ridgetextures;

	private LoadedTexture[] orientationTextures;

	private ICoreAPI Api;

	private static readonly string[] RoofAttributes = new string[9] { "vsroofing.roofMode", "vsroofing.page", "vsroofing.roofType", "vsroofing.eaveVariant", "vsroofing.slope", "vsroofing.placement", "vsroofing.advancedToolMode", "vsroofing.advancedSlopesToolMode", "vsroofing.orientation" };

	public CollectibleBehaviorPlaceFrame(CollectibleObject collObj)
		: base(collObj)
	{
	}

	public override void OnLoaded(ICoreAPI api)
	{
		base.OnLoaded(api);
		Api = api;
		string[] roofAttributes = RoofAttributes;
		foreach (string value in roofAttributes)
		{
			if (!GlobalConstants.IgnoredStackAttributes.Contains(value))
			{
				GlobalConstants.IgnoredStackAttributes = GlobalConstants.IgnoredStackAttributes.Append(value);
			}
		}
		ICoreClientAPI capi = api as ICoreClientAPI;
		if (capi != null)
		{
			standardTextures = ObjectCacheUtil.GetOrCreate(api, "standard-icons", () => new LoadedTexture[6]
			{
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-l.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-r.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard.svg"), 48, 48, 5, -1),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-l.svg"), 48, 48, 5, -1),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-r.svg"), 48, 48, 5, -1)
			});
			eaveTextures = ObjectCacheUtil.GetOrCreate(api, "eave-icons", () => new LoadedTexture[6]
			{
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-l.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-r.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave.svg"), 48, 48, 5, -1),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-l.svg"), 48, 48, 5, -1),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-r.svg"), 48, 48, 5, -1)
			});
			ridgetextures = ObjectCacheUtil.GetOrCreate(api, "ridge-icons", () => new LoadedTexture[2]
			{
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/ridge.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/ridge.svg"), 48, 48, 5, -1)
			});
			orientationTextures = ObjectCacheUtil.GetOrCreate(api, "orientation-icons", () => new LoadedTexture[8]
			{
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/north.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/east.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/south.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/west.svg"), 48, 48, 5, ColorUtil.ToRgba(255, 120, 120, 120)),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/north.svg"), 48, 48, 5, -1),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/east.svg"), 48, 48, 5, -1),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/south.svg"), 48, 48, 5, -1),
				capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/west.svg"), 48, 48, 5, -1)
			});
			toolModes = ObjectCacheUtil.GetOrCreate(api, "roofToolModes", () => new SkillItem[14]
			{
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, standardTextures[3]),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-left"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, standardTextures[1]),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-right"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, standardTextures[2]),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-adv-standard"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/configure-2.svg"), 48, 48, 6, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-eave"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, eaveTextures[0]),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-eave-left"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, eaveTextures[1]),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-eave-right"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, eaveTextures[2]),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-adv-eave"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/configure-2.svg"), 48, 48, 6, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-ridge"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, ridgetextures[0]),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-adv-ridge"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/configure-2.svg"), 48, 48, 6, -1)),
				new SkillItem
				{
					Name = Lang.Get("game:facing-north"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, orientationTextures[0]),
				new SkillItem
				{
					Name = Lang.Get("game:facing-east"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, orientationTextures[1]),
				new SkillItem
				{
					Name = Lang.Get("game:facing-south"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, orientationTextures[2]),
				new SkillItem
				{
					Name = Lang.Get("game:facing-west"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, orientationTextures[3])
			});
			advancedToolModes = ObjectCacheUtil.GetOrCreate(api, "advancedRoofToolModes", () => new SkillItem[16]
			{
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope1-lower"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope1-lower.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope1-middle"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope1-middle.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope1-upper"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope1-upper.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope2-lower"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope2-lower.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-none"),
					TexturePremultipliedAlpha = false
				},
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope2-upper"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope2-upper.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-none"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				},
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope3-middle"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope3-middle.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-none"),
					TexturePremultipliedAlpha = false
				},
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope4-lower"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope4-lower.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-none"),
					TexturePremultipliedAlpha = false
				},
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope4-upper"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope4-upper.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope5-lower"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope5-lower.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope5-middle"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope5-middle.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-standard-slope5-upper"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/standard-slope5-upper.svg"), 48, 48, 5, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-back"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/back.svg"), 48, 48, 8, -1))
			});
			advancedEaveToolModes = ObjectCacheUtil.GetOrCreate(api, "advancedEaveRoofToolModes", () => new SkillItem[6]
			{
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-eave-slope1"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-slope1.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-eave-slope2"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-slope2.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-eave-slope3"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-slope3.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-eave-slope4"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-slope4.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-eave-slope5"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/eave-slope5.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-back"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/back.svg"), 48, 48, 8, -1))
			});
			advancedRidgeToolModes = ObjectCacheUtil.GetOrCreate(api, "advancedRidgeRoofToolModes", () => new SkillItem[6]
			{
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-ridge-slope1"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/ridge-slope1.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-ridge-slope2"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/ridge-slope2.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-ridge-slope3"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/ridge-slope3.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-ridge-slope4"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/ridge-slope4.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-ridge-slope5"),
					TexturePremultipliedAlpha = false
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/ridge-slope5.svg"), 48, 48, 8, -1)),
				new SkillItem
				{
					Name = Lang.Get("vsroofing:place-frame-back"),
					TexturePremultipliedAlpha = false,
					Linebreak = true
				}.WithIcon(capi, capi.Gui.LoadSvgWithPadding(new AssetLocation("vsroofing:textures/icons/back.svg"), 48, 48, 8, -1))
			});
		}
	}

	public override void OnUnloaded(ICoreAPI api)
	{
		int num = 0;
		while (toolModes != null && num < toolModes.Length)
		{
			toolModes[num]?.Dispose();
			num++;
		}
		int num2 = 0;
		while (advancedToolModes != null && num2 < advancedToolModes.Length)
		{
			advancedToolModes[num2]?.Dispose();
			num2++;
		}
		int num3 = 0;
		while (advancedEaveToolModes != null && num3 < advancedEaveToolModes.Length)
		{
			advancedEaveToolModes[num3]?.Dispose();
			num3++;
		}
		int num4 = 0;
		while (advancedRidgeToolModes != null && num4 < advancedRidgeToolModes.Length)
		{
			advancedRidgeToolModes[num4]?.Dispose();
			num4++;
		}
		int num5 = 0;
		while (standardTextures != null && num5 < standardTextures.Length)
		{
			standardTextures[num5].Dispose();
			num5++;
		}
		int num6 = 0;
		while (eaveTextures != null && num6 < eaveTextures.Length)
		{
			eaveTextures[num6].Dispose();
			num6++;
		}
		int num7 = 0;
		while (ridgetextures != null && num7 < ridgetextures.Length)
		{
			ridgetextures[num7].Dispose();
			num7++;
		}
		int num8 = 0;
		while (orientationTextures != null && num8 < orientationTextures.Length)
		{
			orientationTextures[num8].Dispose();
			num8++;
		}
	}

	public override void OnHeldInteractStart(ItemSlot itemslot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handHandling, ref EnumHandling handling)
	{
		if (byEntity.Controls.ShiftKey || byEntity.Controls.CtrlKey)
		{
			handling = EnumHandling.PassThrough;
			return;
		}
		IWorldAccessor worldAccessor = byEntity?.World;
		if (!(worldAccessor.GetBlock(new AssetLocation("vsroofing:roof-bare-north")) is RoofBlock roofBlock))
		{
			return;
		}
		IPlayer player = null;
		if (byEntity is EntityPlayer)
		{
			player = worldAccessor.PlayerByUid(((EntityPlayer)byEntity).PlayerUID);
		}
		if (player == null || blockSel == null || player.InventoryManager.OffhandHotbarSlot == null || player.InventoryManager.OffhandHotbarSlot.Itemstack?.Collectible == null || itemslot?.Itemstack?.Item == null)
		{
			return;
		}
		EnumTool? tool = player.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Tool;
		FrameOffhand offhand = (tool.HasValue ? new FrameOffhand
		{
			Tool = player.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Tool,
			Collectible = null
		} : new FrameOffhand
		{
			Tool = null,
			Collectible = player.InventoryManager.OffhandHotbarSlot.Itemstack
		});
		string key = RoofBlock.FrameVariant(itemslot.Itemstack.Item, offhand);
		if (!RoofBlock.Frames.TryGetValue(key, out var value) || itemslot.Itemstack.StackSize < value.Material.Quantity)
		{
			return;
		}
		bool flag = false;
		tool = value.Offhand.Tool;
		if (tool.HasValue)
		{
			flag = value.Offhand.Tool == player.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Tool;
		}
		else if (value.Offhand.Material != null)
		{
			AssetLocation[] code = value.Offhand.Material.Code;
			foreach (AssetLocation needle in code)
			{
				if (flag = player.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible != null && WildcardUtil.Match(needle, player.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Code) && player.InventoryManager.OffhandHotbarSlot.Itemstack.StackSize >= value.Offhand.Material.Quantity)
				{
					break;
				}
			}
		}
		if (!flag)
		{
			return;
		}
		EnumTool? tool2 = value.Offhand.Tool;
		if (tool2.HasValue)
		{
			itemslot.Itemstack.TempAttributes.SetInt("tool", (int)value.Offhand.Tool.Value);
		}
		else
		{
			itemslot.Itemstack.TempAttributes.SetItemstack("offhand", new ItemStack(player.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible, value.Offhand.Material.Quantity));
		}
		if (roofBlock.CreateFrame(byEntity.World, blockSel, player, itemslot.Itemstack, out var framePosition))
		{
			if (Api is ICoreClientAPI capi)
			{
				SendFramePlacementCheck(capi, framePosition);
			}
			if (player.WorldData.CurrentGameMode == EnumGameMode.Survival)
			{
				if (value.Material.Quantity > 0)
				{
					itemslot?.TakeOut(value.Material.Quantity);
				}
				if (flag)
				{
					AutoRoofMaterialInfo material = value.Offhand.Material;
					if (material != null && material.Quantity > 0)
					{
						player.InventoryManager.OffhandHotbarSlot?.TakeOut(value.Offhand.Material.Quantity);
						player.InventoryManager.OffhandHotbarSlot?.MarkDirty();
					}
				}
			}
			handHandling = EnumHandHandling.Handled;
			handling = EnumHandling.PreventSubsequent;
			itemslot.MarkDirty();
		}
		ICoreAPI api = Api;
		if (api != null && api.Side == EnumAppSide.Server)
		{
			byEntity.World.BlockAccessor.MarkBlockDirty(blockSel.Position);
		}
	}

	private static void SendFramePlacementCheck(ICoreClientAPI capi, BlockPos framePosition)
	{
		FramePlacementCheck check = new FramePlacementCheck
		{
			Position = framePosition
		};
		capi.Event.EnqueueMainThreadTask(() =>
		{
			capi.Network.GetChannel("vsroofing").SendPacket(check);
		}, "vsroofing.frameplacementcheck");
	}

	public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot, ref EnumHandling handling)
	{
		handling = EnumHandling.PassThrough;
		return new WorldInteraction[1]
		{
			new WorldInteraction
			{
				ActionLangCode = "vsroofing:place-frame",
				MouseButton = EnumMouseButton.Right
			}
		};
	}

	public override int GetToolMode(ItemSlot slot, IPlayer byPlayer, BlockSelection blockSel)
	{
		return ((ToolModePage)slot.Itemstack.Attributes.GetAsInt("vsroofing.page")) switch
		{
			ToolModePage.Standard => slot.Itemstack.Attributes.GetInt("vsroofing.roofMode"), 
			ToolModePage.AdvancedFull => slot.Itemstack.Attributes.GetInt("vsroofing.advancedToolMode"), 
			ToolModePage.AdvancedSlopes => slot.Itemstack.Attributes.GetInt("vsroofing.advancedSlopesToolMode"), 
			_ => 0, 
		};
	}

	public override void SetToolMode(ItemSlot slot, IPlayer byPlayer, BlockSelection blockSel, int roofMode)
	{
		switch ((ToolModePage)slot.Itemstack.Attributes.GetAsInt("vsroofing.page"))
		{
		case ToolModePage.Standard:
			if (roofMode == 3)
			{
				slot.Itemstack.Attributes.SetInt("vsroofing.page", 1);
				slot.Itemstack.Attributes.SetInt("vsroofing.roofType", 0);
				byPlayer.Entity.World.Api.Event.PushEvent("keepopentoolmodedlg");
				break;
			}
			if (roofMode == 7)
			{
				slot.Itemstack.Attributes.SetInt("vsroofing.page", 1);
				slot.Itemstack.Attributes.SetInt("vsroofing.roofType", 1);
				byPlayer.Entity.World.Api.Event.PushEvent("keepopentoolmodedlg");
				break;
			}
			if (roofMode == 9)
			{
				slot.Itemstack.Attributes.SetInt("vsroofing.page", 2);
				slot.Itemstack.Attributes.SetInt("vsroofing.roofType", 2);
				byPlayer.Entity.World.Api.Event.PushEvent("keepopentoolmodedlg");
				break;
			}
			if (roofMode < 10)
			{
				SelectStandardRoofMode(slot, roofMode);
				break;
			}
			if (slot.Itemstack.Attributes.GetInt("vsroofing.orientation", -1) == roofMode - 10)
			{
				slot.Itemstack.Attributes.RemoveAttribute("vsroofing.orientation");
			}
			else
			{
				slot.Itemstack.Attributes.SetInt("vsroofing.orientation", roofMode - 10);
			}
			byPlayer.Entity.World.Api.Event.PushEvent("keepopentoolmodedlg");
			break;
		case ToolModePage.AdvancedFull:
			switch (roofMode)
			{
			case 15:
				slot.Itemstack.Attributes.SetInt("vsroofing.page", 0);
				SelectStandardRoofMode(slot, slot.Itemstack.Attributes.GetInt("vsroofing.roofMode"));
				byPlayer.Entity.World.Api.Event.PushEvent("keepopentoolmodedlg");
				break;
			case 4:
			case 6:
			case 8:
			case 10:
				byPlayer.Entity.World.Api.Event.PushEvent("keepopentoolmodedlg");
				break;
			default:
			{
				int value = roofMode / 3 + 1;
				AutoSlopePlacement value2 = (AutoSlopePlacement)(roofMode % 3);
				slot.Itemstack.Attributes.SetInt("vsroofing.slope", value);
				slot.Itemstack.Attributes.SetInt("vsroofing.placement", (int)value2);
				slot.Itemstack.Attributes.SetInt("vsroofing.advancedToolMode", roofMode);
				break;
			}
			}
			break;
		case ToolModePage.AdvancedSlopes:
			if (roofMode == 5)
			{
				slot.Itemstack.Attributes.SetInt("vsroofing.page", 0);
				SelectStandardRoofMode(slot, slot.Itemstack.Attributes.GetInt("vsroofing.roofMode"));
				byPlayer.Entity.World.Api.Event.PushEvent("keepopentoolmodedlg");
			}
			else
			{
				slot.Itemstack.Attributes.SetInt("vsroofing.advancedSlopesToolMode", roofMode);
				slot.Itemstack.Attributes.SetInt("vsroofing.slope", roofMode + 1);
			}
			break;
		}
	}

	private static void SelectStandardRoofMode(ItemSlot slot, int roofMode)
	{
		AutoRoofType value = (AutoRoofType)(roofMode / 4);
		EaveVariant value2 = (EaveVariant)(roofMode % 4);
		slot.Itemstack.Attributes.SetInt("vsroofing.roofType", (int)value);
		slot.Itemstack.Attributes.SetInt("vsroofing.eaveVariant", (int)value2);
		slot.Itemstack.Attributes.SetInt("vsroofing.roofMode", roofMode);
	}

	public override SkillItem[] GetToolModes(ItemSlot slot, IClientPlayer forPlayer, BlockSelection blockSel)
	{
		if (slot?.Itemstack?.Item == null)
		{
			return null;
		}
		if (forPlayer.InventoryManager == null)
		{
			return null;
		}
		if (forPlayer.InventoryManager.OffhandHotbarSlot == null)
		{
			return null;
		}
		if (forPlayer.InventoryManager.OffhandHotbarSlot.Itemstack == null)
		{
			return null;
		}
		if (forPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible == null)
		{
			return null;
		}
		EnumTool? tool = forPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Tool;
		FrameOffhand offhand = (tool.HasValue ? new FrameOffhand
		{
			Tool = forPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Tool,
			Collectible = null
		} : new FrameOffhand
		{
			Tool = null,
			Collectible = forPlayer.InventoryManager.OffhandHotbarSlot.Itemstack
		});
		string key = RoofBlock.FrameVariant(slot.Itemstack.Item, offhand);
		if (!RoofBlock.Frames.TryGetValue(key, out var value))
		{
			return null;
		}
		bool flag = false;
		tool = value.Offhand.Tool;
		if (tool.HasValue)
		{
			flag = value.Offhand.Tool == forPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Tool;
		}
		else if (value.Offhand.Material != null)
		{
			AssetLocation[] code = value.Offhand.Material.Code;
			for (int i = 0; i < code.Length; i++)
			{
				if (flag = WildcardUtil.Match(code[i], forPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Code) && forPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.StackSize >= value.Offhand.Material.Quantity)
				{
					break;
				}
			}
		}
		SkillItem[] result = null;
		switch ((ToolModePage)slot.Itemstack.Attributes.GetAsInt("vsroofing.page"))
		{
		case ToolModePage.Standard:
			result = toolModes;
			break;
		case ToolModePage.AdvancedFull:
			result = advancedToolModes;
			break;
		case ToolModePage.AdvancedSlopes:
			switch ((AutoRoofType)slot.Itemstack.Attributes.GetInt("vsroofing.roofType"))
			{
			case AutoRoofType.Eave:
				result = advancedEaveToolModes;
				break;
			case AutoRoofType.Ridge:
				result = advancedRidgeToolModes;
				break;
			}
			break;
		}
		if (Api.Side == EnumAppSide.Client)
		{
			int num = slot.Itemstack.Attributes.GetInt("vsroofing.roofMode");
			int num2 = slot.Itemstack.Attributes.GetInt("vsroofing.orientation", -1);
			AutoRoofType autoRoofType = (AutoRoofType)(num / 4);
			for (int j = 0; j < 3; j++)
			{
				toolModes[j].Texture = ((j == num) ? standardTextures[j + 3] : standardTextures[j]);
				toolModes[j + 4].Texture = ((j + 4 == num) ? eaveTextures[j + 3] : eaveTextures[j]);
			}
			toolModes[8].Texture = ((autoRoofType == AutoRoofType.Ridge) ? ridgetextures[1] : ridgetextures[0]);
			for (int k = 0; k < 4; k++)
			{
				toolModes[k + 10].Texture = ((k == num2) ? orientationTextures[k + 4] : orientationTextures[k]);
			}
		}
		if (!flag)
		{
			return null;
		}
		return result;
	}
}
