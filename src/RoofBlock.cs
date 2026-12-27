using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace VSRoofing;

public class RoofBlock : Block
{
	public static Dictionary<string, AutoRoofFrame> Frames = new Dictionary<string, AutoRoofFrame>();

	protected static ConcurrentDictionary<string, MeshData[]> BeamMeshData = new ConcurrentDictionary<string, MeshData[]>();

	protected static ConcurrentDictionary<string, MeshData[]> FenceMeshData = new ConcurrentDictionary<string, MeshData[]>();

	public static Dictionary<string, AutoRoofVariant> AutoRoofVariants = new Dictionary<string, AutoRoofVariant>();

	public static ConcurrentDictionary<string, Shape> RoofShapes = new ConcurrentDictionary<string, Shape>();

	public static Dictionary<string, AutoFence> Fences;

	private static bool dataLoadedServer = false;

	private static bool dataLoadedClient = false;

	private static JsonObject AttributesWithoutRoofData;

	private const int ParticleColorSampleCount = 32;

	public RoofBlock()
	{
		PlacedPriorityInteract = true;
	}

	public override void OnLoaded(ICoreAPI api)
	{
		base.OnLoaded(api);
		if (api.Side == EnumAppSide.Client)
		{
			if (dataLoadedClient)
			{
				return;
			}
			dataLoadedClient = true;
		}
		else if (api.Side == EnumAppSide.Server)
		{
			if (dataLoadedServer)
			{
				return;
			}
			dataLoadedServer = true;
		}
		LoadFrames();
		LoadRoofs();
		LoadAttributesWithoutRoofData();
		if (api.Side != EnumAppSide.Client)
		{
			return;
		}
		LoadFences();
		string key;
		foreach (KeyValuePair<string, AutoRoofVariant> autoRoofVariant2 in AutoRoofVariants)
		{
			autoRoofVariant2.Deconstruct(out key, out var value);
			string key2 = key;
			AutoRoofVariant autoRoofVariant = value;
			foreach (CompositeTexture value3 in autoRoofVariant.Textures.Values)
			{
				value3.Bake(api.Assets);
				(api as ICoreClientAPI).BlockTextureAtlas.GetOrInsertTexture(value3, out var _, out var _);
			}
			autoRoofVariant.Key = key2;
		}
		foreach (KeyValuePair<string, AutoRoofFrame> frame in Frames)
		{
			frame.Deconstruct(out key, out var value2);
			string key3 = key;
			value2.Key = key3;
		}
	}

	public override void OnUnloaded(ICoreAPI api)
	{
		base.OnUnloaded(api);
		foreach (MeshData[] value in BeamMeshData.Values)
		{
			for (int i = 0; i < value.Length; i++)
			{
				value[i]?.Dispose();
			}
		}
		foreach (MeshData[] value2 in FenceMeshData.Values)
		{
			for (int j = 0; j < value2.Length; j++)
			{
				value2[j]?.Dispose();
			}
		}
		Frames?.Clear();
		BeamMeshData.Clear();
		FenceMeshData.Clear();
		AutoRoofVariants?.Clear();
		RoofShapes.Clear();
		Fences?.Clear();
		dataLoadedServer = false;
		dataLoadedClient = false;
	}

	public override bool DisplacesLiquids(IBlockAccessor blockAccess, BlockPos pos)
	{
		if (blockAccess.GetBlockEntity(pos) is AutoRoofEntityChiseled autoRoofEntityChiseled)
		{
			return autoRoofEntityChiseled.DisplacesLiquid();
		}
		return false;
	}

	public override float GetLiquidBarrierHeightOnSide(BlockFacing face, BlockPos pos)
	{
		if (api.World.BlockAccessor.GetBlockEntity(pos) is AutoRoofEntityChiseled autoRoofEntityChiseled)
		{
			return autoRoofEntityChiseled.sideAlmostSolid[face.Index] ? 1 : 0;
		}
		return 0f;
	}

	public override bool CanCreatureSpawnOn(IBlockAccessor blockAccessor, BlockPos pos, EntityProperties type, BaseSpawnConditions sc)
	{
		return false;
	}

	public override bool SideIsSolid(BlockPos pos, int faceIndex)
	{
		return SideIsSolid(api.World.BlockAccessor, pos, faceIndex);
	}

	public override bool SideIsSolid(IBlockAccessor blockAccessor, BlockPos pos, int faceIndex)
	{
		if (blockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			return autoRoofEntity.SideIsSolid(faceIndex);
		}
		return false;
	}

	private void LoadRoofs()
	{
		AutoRoofVariants = Attributes["Roofs"].AsObject(new Dictionary<string, AutoRoofVariant>());
	}

	private void LoadAttributesWithoutRoofData()
	{
		AttributesWithoutRoofData = Attributes.WithoutKeys("Roofs", "Frames", "Fences");
	}

	private void LoadFrames()
	{
		Frames = Attributes["Frames"].AsObject(new Dictionary<string, AutoRoofFrame>());
	}

	private void LoadFences()
	{
		Fences = Attributes["Fences"].AsObject(new Dictionary<string, AutoFence>());
	}

	public override JsonObject GetAttributes(IBlockAccessor blockAccessor, BlockPos pos)
	{
		if (blockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			JsonObject jsonObject = AttributesWithoutRoofData;
			if (Frames.TryGetValue(autoRoofEntity.FrameVariant, out var value) && value.Attributes != null)
			{
				jsonObject = jsonObject.MergeWith(value.Attributes);
			}
			if (AutoRoofVariants.TryGetValue(autoRoofEntity.RoofVariant, out var value2) && value2.Attributes != null)
			{
				jsonObject = jsonObject.MergeWith(value2.Attributes);
			}
			ItemStack plant = autoRoofEntity.Plant;
			if (plant != null && plant.Collectible?.Attributes?.IsTrue("beeFeed") == true)
			{
				jsonObject = jsonObject.MergeWith(new JsonObject(new JObject { ["beeFeed"] = true }));
			}
			return jsonObject;
		}
		return base.GetAttributes(blockAccessor, pos);
	}

	public bool CreateFrame(IWorldAccessor world, BlockSelection blockSel, IPlayer player, ItemStack itemStack, out BlockPos framePosition)
	{
		BlockSelection blockSelection = blockSel.Clone();
		if (!CanPlaceFrameAt(world, player, blockSelection))
		{
			blockSelection.Position.Add(blockSel.Face);
			if (!CanPlaceFrameAt(world, player, blockSelection))
			{
				framePosition = null;
				return false;
			}
		}
		framePosition = blockSelection.Position.Copy();
		return PlaceFrame(world, blockSelection, player, itemStack);
	}

	private bool CanPlaceFrameAt(IWorldAccessor world, IPlayer player, BlockSelection blockSel)
	{
		string failureCode = "";
		if (world.Claims.TryAccess(player, blockSel.Position, EnumBlockAccessFlags.BuildOrBreak))
		{
			return CanPlaceBlock(world, player, blockSel, ref failureCode);
		}
		return false;
	}

	private bool PlaceFrame(IWorldAccessor world, BlockSelection blockSel, IPlayer player, ItemStack itemStack)
	{
		if (itemStack.Item == null)
		{
			return false;
		}
		ToolModePage asInt = (ToolModePage)itemStack.Attributes.GetAsInt("vsroofing.page");
		if ((asInt == ToolModePage.AdvancedFull || asInt == ToolModePage.AdvancedSlopes) && itemStack.Attributes.GetInt("vsroofing.slope") == 0)
		{
			return false;
		}
		string code;
		if (itemStack.Attributes.HasAttribute("vsroofing.orientation"))
		{
			int num = itemStack.Attributes.GetInt("vsroofing.orientation");
			code = BlockFacing.ALLFACES[num].Code;
		}
		else
		{
			code = Block.SuggestedHVOrientation(player, blockSel)[0].Code;
		}
		Block block = world.BlockAccessor.GetBlock(CodeWithParts(code));
		if (block == null)
		{
			return false;
		}
		world.BlockAccessor.SetBlock(block.Id, blockSel.Position, itemStack);
		world.PlaySoundAt(Sounds.Place, blockSel.Position, -0.5);
		return true;
	}

	public override void OnServerGameTick(IWorldAccessor world, BlockPos pos, object extra = null)
	{
	}

	public override bool ShouldReceiveServerGameTicks(IWorldAccessor world, BlockPos pos, Random offThreadRandom, out object extra)
	{
		extra = null;
		return false;
	}

	public override Block GetSnowCoveredVariant(BlockPos pos, float snowLevel)
	{
		if (snowLevel < 0f)
		{
			snowLevel = 0f;
		}
		if ((int)snowLevel != (api?.World.BlockAccessor.GetBlockEntity(pos) as IAutoRoofEntity)?.SnowCovered)
		{
			return api.World.GetBlock("game:snowblock");
		}
		return this;
	}

	public override float GetSnowLevel(BlockPos pos)
	{
		if ((object)pos != null && api?.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			return autoRoofEntity.SnowCovered;
		}
		return 0f;
	}

	public override bool AllowSnowCoverage(IWorldAccessor world, BlockPos blockPos)
	{
		return false;
	}

	public override bool CanAcceptFallOnto(IWorldAccessor world, BlockPos pos, Block block, TreeAttribute blockEntityAttributes)
	{
		return true;
	}

	public override bool OnFallOnto(IWorldAccessor world, BlockPos pos, Block block, TreeAttribute blockEntityAttributes)
	{
		return true;
	}

	public override void PerformSnowLevelUpdate(IBlockAccessor ba, BlockPos pos, Block newBlock, float snowLevel)
	{
		if (ba.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			int num = (int)snowLevel;
			if (num != autoRoofEntity.SnowCovered)
			{
				autoRoofEntity.SnowCovered = num;
				autoRoofEntity.RoofData.Owner.MarkDirty(redrawOnClient: true);
			}
		}
		if (ba.GetBlock(pos.AddCopy(BlockFacing.DOWN)) is RoofBlock)
		{
			PerformSnowLevelUpdate(ba, pos.AddCopy(BlockFacing.DOWN), newBlock, snowLevel);
		}
	}

	private bool TryGetBeamMeshKey(string frameType, ref string beamType, Item item, int snowCovered, out string key)
	{
		key = null;
		if (item == null || !Frames.TryGetValue(frameType, out var value))
		{
			return false;
		}
		if (!value.Shapes.ContainsKey(beamType))
		{
			beamType = "primary";
		}
		key = frameType + "-" + beamType + "-" + item.Id;
		if (snowCovered > 0)
		{
			key += $"-{snowCovered}";
		}
		return true;
	}

	public MeshData[] GetBeamMesh(string frameType, string beamType, Item item, int snowCovered)
	{
		if (!TryGetBeamMeshKey(frameType, ref beamType, item, snowCovered, out var key))
		{
			return null;
		}
		BeamMeshData.TryGetValue(key, out var value);
		return value;
	}

	public MeshData[] GetOrCreateBeamMesh(ITesselatorAPI tesselator, string frameType, string beamType, Item item, int snowCovered)
	{
		if (!TryGetBeamMeshKey(frameType, ref beamType, item, snowCovered, out var key))
		{
			return null;
		}
		if (!BeamMeshData.TryGetValue(key, out var value))
		{
			value = new MeshData[4];
			CompositeShape[] array = Frames[frameType].Shapes[beamType];
			for (int i = 0; i < array.Length; i++)
			{
				Shape shapeBase = (api as ICoreClientAPI).Assets.TryGet(array[i].Base)?.ToObject<Shape>();
				tesselator.TesselateShape(frameType, shapeBase, out var modeldata, new FrameTextureSource(api as ICoreClientAPI, item, Frames[frameType], snowCovered), null, 0, 0, 0);
				value[i] = modeldata;
			}
			BeamMeshData[key] = value;
		}
		return value;
	}

	public MeshData[] GetOrCreateFenceMesh(ITesselatorAPI tesselator, string fencetype, Block block)
	{
		string key = fencetype + "-" + block.Id;
		if (!FenceMeshData.TryGetValue(key, out var value))
		{
			value = new MeshData[4];
			CompositeShape[] shapes = Fences[fencetype].Shapes;
			for (int i = 0; i < shapes.Length; i++)
			{
				Shape shape = (api as ICoreClientAPI).Assets.TryGet(shapes[i].Base)?.ToObject<Shape>();
				tesselator.TesselateShape(block, shape, out var modeldata);
				value[i] = modeldata;
			}
			FenceMeshData[key] = value;
		}
		return value;
	}

	public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
	{
		RoofInteraction roofInteraction = OnRoofInteractStart(world, byPlayer, blockSel);
		if (roofInteraction == RoofInteraction.Rejected && world.Side == EnumAppSide.Server)
		{
			world.BlockAccessor.MarkBlockDirty(blockSel.Position);
			world.BlockAccessor.GetBlockEntity(blockSel.Position)?.MarkDirty(redrawOnClient: true);
			byPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
			byPlayer.InventoryManager.OffhandHotbarSlot?.MarkDirty();
		}
		return roofInteraction == RoofInteraction.Done;
	}

	private RoofInteraction OnRoofInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
	{
		CollectibleObject collectibleObject = byPlayer.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible;
		if (collectibleObject == null)
		{
			return RoofInteraction.NotARoofInteraction;
		}
		IAutoRoofEntity autoRoofEntity = world.BlockAccessor.GetBlockEntity(blockSel.Position) as IAutoRoofEntity;
		bool flag;
		if (collectibleObject.Tool == EnumTool.Wrench)
		{
			flag = autoRoofEntity?.OnWrenchInteraction(byPlayer) ?? false;
		}
		else if (collectibleObject.Tool == EnumTool.Hammer)
		{
			flag = autoRoofEntity?.OnHammerInteraction(byPlayer) ?? false;
		}
		else if (collectibleObject.Tool == EnumTool.Saw)
		{
			flag = autoRoofEntity?.OnSawInteraction(byPlayer, blockSel) ?? false;
		}
		else if (collectibleObject.Tool == EnumTool.Shovel)
		{
			flag = TryRemoveSnowFirst(world, blockSel.Position, byPlayer);
		}
		else if (byPlayer != null && byPlayer.Entity.Controls.CtrlKey && collectibleObject is BlockWattleFence)
		{
			flag = autoRoofEntity?.OnBlockWattleFenceInteraction(world, byPlayer) ?? false;
		}
		else if (byPlayer != null && byPlayer.Entity.Controls.CtrlKey && collectibleObject.ItemClass == EnumItemClass.Block)
		{
			flag = autoRoofEntity?.OnAddFillInteraction(byPlayer, collectibleObject as Block) ?? false;
		}
		else if (byPlayer != null && byPlayer.Entity.Controls.ShiftKey)
		{
			flag = autoRoofEntity?.OnCollectibleInteraction(byPlayer, collectibleObject) ?? false;
		}
		else if (byPlayer != null && !byPlayer.Entity.Controls.CtrlKey && byPlayer != null && !byPlayer.Entity.Controls.ShiftKey && collectibleObject is BlockPlant)
		{
			flag = autoRoofEntity?.OnPlantInteraction(byPlayer, collectibleObject as BlockPlant) ?? false;
		}
		else
		{
			if (byPlayer == null || byPlayer.Entity.Controls.CtrlKey || byPlayer == null || byPlayer.Entity.Controls.ShiftKey || !collectibleObject.Code.Path.StartsWith("daubraw"))
			{
				return RoofInteraction.NotARoofInteraction;
			}
			flag = autoRoofEntity?.OnDaubInteraction(world, byPlayer, collectibleObject as Item) ?? false;
		}
		if (!flag)
		{
			return RoofInteraction.Rejected;
		}
		return RoofInteraction.Done;
	}

	public override string GetPlacedBlockInfo(IWorldAccessor world, BlockPos pos, IPlayer forPlayer)
	{
		if (world.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			string text = "";
			switch (autoRoofEntity.RoofType)
			{
			case AutoRoofType.Standard:
				if (autoRoofEntity.SideEaveVariant != EaveVariant.Left)
				{
					text = ((autoRoofEntity.SideEaveVariant != EaveVariant.Right) ? (Lang.Get("vsroofing:place-frame-standard") ?? "") : (Lang.Get("vsroofing:place-frame-standard-right") ?? ""));
				}
				else
				{
					text = Lang.Get("vsroofing:place-frame-standard-left") ?? "";
				}
				break;
			case AutoRoofType.Eave:
				if (autoRoofEntity.SideEaveVariant != EaveVariant.Left)
				{
					text = ((autoRoofEntity.SideEaveVariant != EaveVariant.Right) ? (Lang.Get("vsroofing:place-frame-eave") ?? "") : (Lang.Get("vsroofing:place-frame-eave-right") ?? ""));
				}
				else
				{
					text = Lang.Get("vsroofing:place-frame-eave-left") ?? "";
				}
				break;
			case AutoRoofType.Ridge:
				text = Lang.Get("vsroofing:place-frame-ridge") ?? "";
				break;
			}
			if (autoRoofEntity.HardLocked)
			{
				text = text + " " + Lang.Get("vsroofing:locked");
			}
			return text;
		}
		return "";
	}

	public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
	{
		WorldInteraction[] array = base.GetPlacedBlockInteractionHelp(world, selection, forPlayer);
		Block block = forPlayer.InventoryManager.ActiveHotbarSlot?.Itemstack?.Block;
		if (!(world.BlockAccessor.GetBlockEntity(selection.Position) is IAutoRoofEntity autoRoofEntity))
		{
			return array;
		}
		if (forPlayer.InventoryManager.ActiveHotbarSlot?.Itemstack != null && IsItemInteractable(forPlayer.InventoryManager.ActiveHotbarSlot.Itemstack.Collectible, autoRoofEntity.MaterialsReadOnly, AutoRoofVariants.Values))
		{
			array = array.Append(new WorldInteraction
			{
				ActionLangCode = "vsroofing:add-roof-material",
				HotKeyCode = "shift",
				MouseButton = EnumMouseButton.Right
			});
		}
		bool flag = autoRoofEntity is AutoRoofEntityChiseled autoRoofEntityChiseled && autoRoofEntityChiseled.VoxelCuboids.Count > 0;
		if (!flag && block != null)
		{
			array = array.Append(new WorldInteraction
			{
				ActionLangCode = "vsroofing:add-fill",
				HotKeyCode = "ctrl",
				MouseButton = EnumMouseButton.Right
			});
		}
		else if (flag)
		{
			array = array.Append(new WorldInteraction
			{
				ActionLangCode = "vsroofing:rotate-textures",
				Itemstacks = (from item in world.SearchItems(new AssetLocation("game:wrench-*"))
					select new ItemStack(item)).ToArray(),
				MouseButton = EnumMouseButton.Right
			}, new WorldInteraction
			{
				ActionLangCode = "vsroofing:add-material",
				HotKeyCode = "ctrl",
				MouseButton = EnumMouseButton.Right
			}, new WorldInteraction
			{
				ActionLangCode = "vsroofing:remove-fill",
				HotKeyCode = "ctrl",
				MouseButton = EnumMouseButton.Left
			});
		}
		if (autoRoofEntity.RoofVariant.Contains("sod") && block is BlockPlant && autoRoofEntity.Plant == null)
		{
			array = array.Append(new WorldInteraction
			{
				ActionLangCode = "vsroofing:add-plant",
				MouseButton = EnumMouseButton.Right
			});
		}
		ItemSlot? activeHotbarSlot = forPlayer.InventoryManager.ActiveHotbarSlot;
		if (activeHotbarSlot != null && activeHotbarSlot.Itemstack?.Collectible?.Tool == EnumTool.Hammer)
		{
			array = array.Append(new WorldInteraction
			{
				ActionLangCode = (autoRoofEntity.HardLocked ? "vsroofing:unlock" : "vsroofing:lock"),
				MouseButton = EnumMouseButton.Right,
				Itemstacks = (from item in world.SearchItems(new AssetLocation("game:hammer-*"))
					select new ItemStack(item)).ToArray()
			});
		}
		ItemSlot? activeHotbarSlot2 = forPlayer.InventoryManager.ActiveHotbarSlot;
		if (activeHotbarSlot2 != null && activeHotbarSlot2.Itemstack?.Collectible?.Tool == EnumTool.Saw)
		{
			array = array.Append(new WorldInteraction
			{
				ActionLangCode = "vsroofing:toggle-beam",
				MouseButton = EnumMouseButton.Right,
				Itemstacks = (from item in world.SearchItems(new AssetLocation("game:saw-*"))
					select new ItemStack(item)).ToArray()
			});
			if (autoRoofEntity.HiddenBeams.Count > 0)
			{
				array = array.Append(new WorldInteraction
				{
					ActionLangCode = "vsroofing:reset-beams",
					HotKeyCode = "shift",
					MouseButton = EnumMouseButton.Right,
					Itemstacks = (from item in world.SearchItems(new AssetLocation("game:saw-*"))
						select new ItemStack(item)).ToArray()
				});
			}
		}
		if (autoRoofEntity.SnowCovered > 0)
		{
			array = array.Append(new WorldInteraction
			{
				ActionLangCode = "vsroofing:remove-snow",
				MouseButton = EnumMouseButton.Right,
				Itemstacks = (from item in world.SearchItems(new AssetLocation("game:shovel-*"))
					select new ItemStack(item)).ToArray()
			});
		}
		return array;
	}

	public override Cuboidf[] GetSelectionBoxes(IBlockAccessor blockAccessor, BlockPos pos)
	{
		if (blockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			return autoRoofEntity.GetSelectionBoxes(blockAccessor, pos);
		}
		return base.GetSelectionBoxes(blockAccessor, pos);
	}

	public override Cuboidf[] GetCollisionBoxes(IBlockAccessor blockAccessor, BlockPos pos)
	{
		if (blockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			return autoRoofEntity.GetCollisionBoxesAutoRoof(blockAccessor, pos);
		}
		return base.GetSelectionBoxes(blockAccessor, pos);
	}

	public override Cuboidf[] GetParticleCollisionBoxes(IBlockAccessor blockAccessor, BlockPos pos)
	{
		if (blockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			return autoRoofEntity.GetCollisionBoxesAutoRoof(blockAccessor, pos);
		}
		return base.GetSelectionBoxes(blockAccessor, pos);
	}

	public override bool DoPartialSelection(IWorldAccessor world, BlockPos pos)
	{
		if (world.BlockAccessor.GetBlockEntity<AutoRoofEntityChiseled>(pos) != null)
		{
			return true;
		}
		return false;
	}

	public Vec4f GetSelectionColorRoof(ICoreClientAPI capi, BlockPos pos)
	{
		IAutoRoofEntity autoRoofEntity = api.World.BlockAccessor.GetBlockEntity(pos) as IAutoRoofEntity;
		if (VSRoofingModSystem.Config.SimpleSelectionBoxesWhileBuilding && autoRoofEntity != null && autoRoofEntity.MaterialsReadOnly.Count == 0 && autoRoofEntity.BuildingMode)
		{
			return new Vec4f(1f, 1f, 1f, 1f);
		}
		CollectibleObject collectible = capi.World.Player?.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible;
		CollectibleObject offhand = capi.World.Player?.InventoryManager?.OffhandHotbarSlot?.Itemstack?.Collectible;
		if (autoRoofEntity != null && autoRoofEntity.CanAddMaterial(collectible, offhand))
		{
			return new Vec4f(1f, 1f, 1f, 0.5f);
		}
		return new Vec4f(0f, 0f, 0f, 0.5f);
	}

	public override Vec4f GetSelectionColor(ICoreClientAPI capi, BlockPos pos)
	{
		if (!(capi.World.Player.InventoryManager.ActiveHotbarSlot?.Itemstack?.Item is ItemChisel) && !BlockEntityChisel.ForceDetailingMode)
		{
			return GetSelectionColorRoof(capi, pos);
		}
		AutoRoofEntityChiseled autoRoofEntityChiseled = api.World.BlockAccessor.GetBlockEntity(pos) as AutoRoofEntityChiseled;
		if (autoRoofEntityChiseled?.BlockIds == null || autoRoofEntityChiseled.BlockIds.Length == 0)
		{
			return new Vec4f(0f, 0f, 0f, 0.6f);
		}
		int color = api.World.GetBlock(autoRoofEntityChiseled.BlockIds[0]).GetColor(capi, pos);
		if ((double)((float)((color & 0xFF) + ((color >> 8) & 0xFF) + ((color >> 16) & 0xFF)) / 3f) < 102.0)
		{
			return new Vec4f(1f, 1f, 1f, 0.6f);
		}
		return new Vec4f(0f, 0f, 0f, 0.5f);
	}

	public override int GetRetention(BlockPos pos, BlockFacing facing, EnumRetentionType type)
	{
		if (api.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity)
		{
			return autoRoofEntity.GetRetention(facing, type);
		}
		return base.GetRetention(pos, facing, type);
	}

	public override byte[] GetLightHsv(IBlockAccessor blockAccessor, BlockPos pos, ItemStack stack = null)
	{
		if (pos != null)
		{
			return (blockAccessor.GetBlockEntity(pos) as AutoRoofEntityChiseled)?.GetLightHsv(blockAccessor) ?? ((byte[])LightHsv);
		}
		int[] array = (stack.Attributes?["materials"] as IntArrayAttribute)?.value;
		byte[] array2 = new byte[3];
		if (array == null)
		{
			return array2;
		}
		int num = 0;
		for (int i = 0; i < array.Length; i++)
		{
			Block block = blockAccessor.GetBlock(array[i]);
			if (block.LightHsv[2] > 0)
			{
				array2[0] += block.LightHsv[0];
				array2[1] += block.LightHsv[1];
				array2[2] += block.LightHsv[2];
				num++;
			}
		}
		if (num == 0)
		{
			return array2;
		}
		array2[0] = (byte)(array2[0] / num);
		array2[1] = (byte)(array2[1] / num);
		array2[2] = (byte)(array2[2] / num);
		return array2;
	}

	public override int GetLightAbsorption(IBlockAccessor blockAccessor, BlockPos pos)
	{
		return GetLightAbsorption(blockAccessor.GetChunkAtBlockPos(pos), pos);
	}

	public override int GetLightAbsorption(IWorldChunk chunk, BlockPos pos)
	{
		return (chunk?.GetLocalBlockEntityAtBlockPos(pos) as IAutoRoofEntity)?.LightAbsorption ?? LightAbsorption;
	}

	public override EnumBlockMaterial GetBlockMaterial(IBlockAccessor blockAccessor, BlockPos pos, ItemStack stack = null)
	{
		if (blockAccessor is IWorldGenBlockAccessor)
		{
			return base.GetBlockMaterial(blockAccessor, pos, stack);
		}
		if (pos != null)
		{
			return (blockAccessor.GetBlockEntity(pos) as IAutoRoofEntity)?.GetBlockMaterial() ?? base.GetBlockMaterial(blockAccessor, pos, stack);
		}
		return EnumBlockMaterial.Wood;
	}

	public virtual bool IsSoilNonSoilMix(IBlockAccessor blockAccessor, BlockPos pos)
	{
		return IsSoilNonSoilMix(GetBlockEntity<AutoRoofEntityChiseled>(pos));
	}

	public virtual bool IsSoilNonSoilMix(AutoRoofEntityChiseled be)
	{
		if (be?.BlockIds == null)
		{
			return false;
		}
		bool flag = false;
		bool flag2 = false;
		for (int i = 0; i < be.BlockIds.Length; i++)
		{
			Block block = api.World.Blocks[be.BlockIds[i]];
			flag |= block.BlockMaterial == EnumBlockMaterial.Soil || block.BlockMaterial == EnumBlockMaterial.Sand || block.BlockMaterial == EnumBlockMaterial.Gravel;
			flag2 |= block.BlockMaterial != EnumBlockMaterial.Soil && block.BlockMaterial != EnumBlockMaterial.Sand && block.BlockMaterial != EnumBlockMaterial.Gravel;
		}
		return flag & flag2;
	}

	public override bool DoEmitSideAo(IGeometryTester caller, BlockFacing facing)
	{
		return (caller.GetCurrentBlockEntityOnSide(facing.Opposite) as IAutoRoofEntity)?.DoEmitSideAoAutoRoof(facing.Index) ?? base.DoEmitSideAo(caller, facing);
	}

	public override bool DoEmitSideAoByFlag(IGeometryTester caller, Vec3iAndFacingFlags vec, int flags)
	{
		if (caller.GetCurrentBlockEntityOnSide(vec) is AutoRoofEntityChiseled autoRoofEntityChiseled)
		{
			return autoRoofEntityChiseled.DoEmitSideAoByFlag(flags);
		}
		return base.DoEmitSideAoByFlag(caller, vec, flags);
	}

	public override AssetLocation GetRotatedBlockCode(int angle)
	{
		BlockFacing facing = BlockFacing.FromCode(LastCodePart());
		return CodeWithParts(RotateHorizontalFacing(facing, angle).Code);
	}

	public static BlockFacing RotateHorizontalFacing(BlockFacing facing, int angle)
	{
		int num = GameMath.Mod(facing.HorizontalAngleIndex - angle / 90, 4);
		return BlockFacing.HORIZONTALS_ANGLEORDER[num];
	}

	public override string GetPlacedBlockName(IWorldAccessor world, BlockPos pos)
	{
		if (!(world.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity { Frame: not null } autoRoofEntity))
		{
			return Lang.Get("vsroofing:roof");
		}
		if (!Frames.TryGetValue(autoRoofEntity.FrameVariant, out var value))
		{
			return Lang.Get("vsroofing:roof");
		}
		string text = Lang.Get(value.DisplayName) + " " + Lang.Get("vsroofing:frame");
		if (AutoRoofVariants.TryGetValue(autoRoofEntity.RoofVariant, out var value2))
		{
			text = text + " - " + Lang.Get(value2.DisplayName) + " " + Lang.Get("vsroofing:roof");
		}
		return text;
	}

	public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos)
	{
		if (!(world.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity))
		{
			return null;
		}
		TreeAttribute treeAttribute = new TreeAttribute();
		autoRoofEntity.ToPickBlockAttributes(treeAttribute);
		return new ItemStack(Id, EnumItemClass.Block, 1, treeAttribute, world);
	}

	public override bool CanAttachBlockAt(IBlockAccessor world, Block block, BlockPos pos, BlockFacing blockFace, Cuboidi attachmentArea = null)
	{
		if (world.GetBlockEntity(pos) is AutoRoofEntityChiseled autoRoofEntityChiseled)
		{
			return autoRoofEntityChiseled.CanAttachBlockAt(blockFace, attachmentArea);
		}
		return false;
	}

	public override void OnBlockPlaced(IWorldAccessor world, BlockPos blockPos, ItemStack byItemStack)
	{
		base.OnBlockPlaced(world, blockPos, byItemStack);
		BlockEntity blockEntity = world.BlockAccessor.GetBlockEntity(blockPos);
		if (!(blockEntity is IAutoRoofEntity autoRoofEntity) || byItemStack == null)
		{
			return;
		}
		ITreeAttribute treeAttribute = byItemStack.Attributes.Clone();
		if (!treeAttribute.HasAttribute("PickBlock"))
		{
			return;
		}
		treeAttribute.SetInt("posx", blockPos.X);
		treeAttribute.SetInt("posy", blockPos.InternalY);
		treeAttribute.SetInt("posz", blockPos.Z);
		blockEntity.FromTreeAttributes(treeAttribute, world);
		autoRoofEntity.ReconfigureEntity(initialise: true, reconfigureChisel: false);
		if (treeAttribute["Fill"] is IntArrayAttribute intArrayAttribute)
		{
			Block[] array = new Block[intArrayAttribute.value.Length];
			for (int i = 0; i < intArrayAttribute.value.Length; i++)
			{
				array[i] = world.GetBlock(intArrayAttribute.value[i]);
			}
			AutoRoofEntity.UpgradeToChiseled(world, blockPos).EnableChisel(array);
		}
		autoRoofEntity.SyncTypeVariant();
	}

	public override bool DoPlaceBlock(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel, ItemStack byItemStack)
	{
		if (byPlayer == null)
		{
			return base.DoPlaceBlock(world, byPlayer, blockSel, byItemStack);
		}
		string code = Block.SuggestedHVOrientation(byPlayer, blockSel)[0].Code;
		Block block = world.GetBlock(CodeWithParts(code));
		world.BlockAccessor.SetBlock(block.BlockId, blockSel.Position, byItemStack);
		return true;
	}

	public override BlockSounds GetSounds(IBlockAccessor blockAccessor, BlockSelection blockSel, ItemStack stack = null)
	{
		return (blockAccessor.GetBlockEntity(blockSel.Position) as IAutoRoofEntity)?.GetRoofSounds() ?? base.GetSounds(blockAccessor, blockSel, stack);
	}

	public override void OnBlockBroken(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1f)
	{
		if ((byPlayer == null || !byPlayer.Entity.Controls.CtrlKey || !TryToRemoveRoofFillFirst(world, pos, byPlayer)) && !TryRemovePlantFirst(world, pos, byPlayer) && !TryToRemoveRoofMaterialFirst(world, pos, byPlayer))
		{
			base.OnBlockBroken(world, pos, byPlayer, dropQuantityMultiplier);
		}
	}

	public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1f)
	{
		List<ItemStack> list = new List<ItemStack>();
		if (api.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity { Frame: not null } autoRoofEntity && Frames.TryGetValue(autoRoofEntity.FrameVariant, out var value))
		{
			list.Add(new ItemStack(autoRoofEntity.Frame, value.Material.Quantity));
			if (autoRoofEntity.Offhand.Collectible != null)
			{
				list.Add(autoRoofEntity.Offhand.Collectible);
			}
			if (AutoRoofVariants.TryGetValue(autoRoofEntity.RoofVariant, out var value2) && value2.ReturnMaterials)
			{
				foreach (AutoRoofMaterialCollection item in autoRoofEntity.MaterialsReadOnly)
				{
					list.Add(item.Primary);
					if (item.Additional != null)
					{
						foreach (ItemStack item2 in item.Additional)
						{
							list.Add(item2);
						}
					}
					if (item.OffhandCollectible != null)
					{
						list.Add(item.OffhandCollectible);
					}
				}
			}
			if (autoRoofEntity is AutoRoofEntityChiseled autoRoofEntityChiseled && autoRoofEntityChiseled.VoxelCuboids.Count > 0 && autoRoofEntityChiseled.BlockIds != null)
			{
				int[] blockIds = autoRoofEntityChiseled.BlockIds;
				foreach (int blockId in blockIds)
				{
					Block block = world.BlockAccessor.GetBlock(blockId);
					if (block != null)
					{
						list.Add(block.OnPickBlock(world, pos));
					}
				}
			}
			if (autoRoofEntity.Plant != null)
			{
				list.Add(autoRoofEntity.Plant);
			}
		}
		return list.ToArray();
	}

	public bool TryToRemoveRoofMaterialFirst(IWorldAccessor world, BlockPos pos, IPlayer byPlayer)
	{
		if (!(api.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity))
		{
			return false;
		}
		if (!AutoRoofVariants.TryGetValue(autoRoofEntity.RoofVariant, out var value))
		{
			return false;
		}
		AutoRoofMaterialCollection autoRoofMaterialCollection = autoRoofEntity.MaterialsReadOnly[autoRoofEntity.MaterialsReadOnly.Count - 1];
		if (world.Side == EnumAppSide.Server && byPlayer.WorldData.CurrentGameMode == EnumGameMode.Survival && value.ReturnMaterials)
		{
			world.SpawnItemEntity(autoRoofMaterialCollection.Primary, pos.ToVec3d());
			if (autoRoofMaterialCollection.Additional != null)
			{
				foreach (ItemStack item in autoRoofMaterialCollection.Additional)
				{
					world.SpawnItemEntity(item, pos.ToVec3d());
				}
			}
			if (autoRoofMaterialCollection.OffhandCollectible != null)
			{
				world.SpawnItemEntity(autoRoofMaterialCollection.OffhandCollectible, pos.ToVec3d());
			}
		}
		SoundAttributes? soundAttributes = value.Sounds?.GetBreakSound(byPlayer);
		if (soundAttributes.HasValue)
		{
			world.PlaySoundAt(soundAttributes.Value, pos, 0.0, byPlayer);
		}
		SpawnBrokenParticles(pos, byPlayer);
		autoRoofEntity.RemoveMaterial();
		autoRoofEntity.SyncTypeVariant();
		if (autoRoofEntity.Plant != null && !autoRoofEntity.RoofVariant.Contains("sod"))
		{
			world.SpawnItemEntity(autoRoofEntity.Plant, pos.ToVec3d());
			autoRoofEntity.Plant = null;
		}
		autoRoofEntity.GenerateCollisionBoxes();
		autoRoofEntity.GenerateSelectionBoxes();
		if (api.Side == EnumAppSide.Client)
		{
			autoRoofEntity.ClearMeshData();
		}
		autoRoofEntity.RoofData.Owner.MarkDirty(redrawOnClient: true, byPlayer);
		return true;
	}

	public bool TryRemoveSnowFirst(IWorldAccessor world, BlockPos pos, IPlayer byPlayer)
	{
		if (!(api.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity))
		{
			return false;
		}
		if (autoRoofEntity.SnowCovered > 0)
		{
			Block block = world.BlockAccessor.GetBlock(new AssetLocation("game:snowblock"));
			world.PlaySoundAt((block.Sounds?.Break).Value, pos, 0.0, byPlayer);
			SpawnSnowParticles(world, pos, byPlayer);
			autoRoofEntity.SnowCovered = 0;
			if (api.Side == EnumAppSide.Client)
			{
				autoRoofEntity.ClearMeshData();
			}
			autoRoofEntity.RoofData.Owner.MarkDirty(redrawOnClient: true, byPlayer);
			return true;
		}
		return false;
	}

	public bool TryRemovePlantFirst(IWorldAccessor world, BlockPos pos, IPlayer byPlayer)
	{
		if (!(api.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity))
		{
			return false;
		}
		if (autoRoofEntity.Plant != null)
		{
			world.PlaySoundAt((autoRoofEntity.Plant.Block.Sounds?.Break).Value, pos, 0.0, byPlayer);
			world.SpawnItemEntity(autoRoofEntity.Plant, pos.ToVec3d());
			autoRoofEntity.Plant.Block.SpawnBlockBrokenParticles(pos, byPlayer);
			autoRoofEntity.Plant = null;
			if (api.Side == EnumAppSide.Client)
			{
				autoRoofEntity.ClearMeshData();
			}
			autoRoofEntity.RoofData.Owner.MarkDirty(redrawOnClient: true, byPlayer);
			return true;
		}
		return false;
	}

	private void SpawnSnowParticles(IWorldAccessor world, BlockPos pos, IPlayer byPlayer)
	{
		BlockBrokenParticleProps blockBrokenParticleProps = new BlockBrokenParticleProps
		{
			blockdamage = new BlockDamage
			{
				Facing = BlockFacing.UP
			}
		};
		blockBrokenParticleProps.Init(world.Api);
		blockBrokenParticleProps.blockdamage.Block = world.BlockAccessor.GetBlock(new AssetLocation("game:snowblock"));
		blockBrokenParticleProps.blockdamage.Position = pos;
		blockBrokenParticleProps.boyant = blockBrokenParticleProps.blockdamage.Block.MaterialDensity < 1000;
		world.SpawnParticles(blockBrokenParticleProps, byPlayer);
	}

	private int[] SampleParticleColors(Block block, BlockPos pos)
	{
		if (api.Side != EnumAppSide.Client)
		{
			return new int[0];
		}
		int[] array = new int[32];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = block.GetRandomColor(api as ICoreClientAPI, pos, BlockFacing.UP);
		}
		return array;
	}

	public void SpawnBrokenParticles(BlockPos pos, IPlayer plr = null)
	{
		AutoRoofBlockBrokenParticleProps autoRoofBlockBrokenParticleProps = new AutoRoofBlockBrokenParticleProps
		{
			rgbaColors = SampleParticleColors(this, pos),
			blockdamage = new BlockDamage
			{
				Facing = BlockFacing.UP
			}
		};
		autoRoofBlockBrokenParticleProps.Init(api);
		autoRoofBlockBrokenParticleProps.blockdamage.Block = this;
		autoRoofBlockBrokenParticleProps.blockdamage.Position = pos;
		autoRoofBlockBrokenParticleProps.boyant = MaterialDensity < 1000;
		api.World.SpawnParticles(autoRoofBlockBrokenParticleProps, plr);
		if (plr != null && plr.WorldData?.CurrentGameMode == EnumGameMode.Creative)
		{
			api.World.SpawnParticles(autoRoofBlockBrokenParticleProps, plr);
		}
	}

	public bool TryToRemoveRoofFillFirst(IWorldAccessor world, BlockPos pos, IPlayer byPlayer)
	{
		AutoRoofEntityChiseled blockEntity = GetBlockEntity<AutoRoofEntityChiseled>(pos);
		if (blockEntity == null)
		{
			return false;
		}
		if (blockEntity.VoxelCuboids.Count == 0)
		{
			return false;
		}
		if (blockEntity.BlockIds == null)
		{
			return false;
		}
		if (blockEntity.BlockIds.Length == 0)
		{
			return false;
		}
		Block block = world.BlockAccessor.GetBlock(blockEntity.BlockIds[0]);
		if (block != null)
		{
			SpawnFillParticles(pos, block, byPlayer);
		}
		if (world.Side == EnumAppSide.Server && byPlayer.WorldData.CurrentGameMode == EnumGameMode.Survival)
		{
			int[] blockIds = blockEntity.BlockIds;
			foreach (int blockId in blockIds)
			{
				Block block2 = world.BlockAccessor.GetBlock(blockId);
				if (block2 != null)
				{
					ItemStack itemstack = block2.OnPickBlock(world, pos);
					world.SpawnItemEntity(itemstack, pos.ToVec3d());
				}
			}
		}
		blockEntity.RemoveChisel();
		return true;
	}

	public void SpawnFillParticles(BlockPos pos, Block block, IPlayer plr = null)
	{
		AutoRoofBlockBrokenParticleProps autoRoofBlockBrokenParticleProps = new AutoRoofBlockBrokenParticleProps
		{
			rgbaColors = SampleParticleColors(block, pos),
			blockdamage = new BlockDamage
			{
				Facing = BlockFacing.UP
			}
		};
		autoRoofBlockBrokenParticleProps.Init(api);
		autoRoofBlockBrokenParticleProps.blockdamage.Block = block;
		autoRoofBlockBrokenParticleProps.blockdamage.Position = pos;
		autoRoofBlockBrokenParticleProps.boyant = MaterialDensity < 1000;
		api.World.SpawnParticles(autoRoofBlockBrokenParticleProps, plr);
		if (plr != null && plr.WorldData?.CurrentGameMode == EnumGameMode.Creative)
		{
			api.World.SpawnParticles(autoRoofBlockBrokenParticleProps, plr);
		}
	}

	public override void GetDecal(IWorldAccessor world, BlockPos pos, ITexPositionSource decalTexSource, ref MeshData decalModelData, ref MeshData blockModelData)
	{
		if (world.BlockAccessor.GetBlockEntity(pos) is AutoRoofEntityChiseled autoRoofEntityChiseled)
		{
			autoRoofEntityChiseled.CreateDecalMeshes(decalTexSource, out blockModelData, out decalModelData);
		}
		else
		{
			decalModelData = new MeshData();
			base.GetDecal(world, pos, decalTexSource, ref decalModelData, ref blockModelData);
		}
	}

	public override int GetColorWithoutTint(ICoreClientAPI capi, BlockPos pos)
	{
		IAutoRoofEntity autoRoofEntity = capi.World.BlockAccessor.GetBlockEntity(pos) as IAutoRoofEntity;
		ITexPositionSource texPositionSource = autoRoofEntity?.GenerateBlockTextureSource();
		if (autoRoofEntity != null && texPositionSource != null)
		{
			string textureCode = ((autoRoofEntity.SnowCovered > 0) ? "snow-1" : "color");
			TextureAtlasPosition textureAtlasPosition = texPositionSource[textureCode];
			if (textureAtlasPosition != null)
			{
				return textureAtlasPosition.AvgColor;
			}
		}
		return 0;
	}

	public override int GetRandomColor(ICoreClientAPI capi, BlockPos pos, BlockFacing facing, int rndIndex = -1)
	{
		IAutoRoofEntity autoRoofEntity = capi.World.BlockAccessor.GetBlockEntity(pos) as IAutoRoofEntity;
		ITexPositionSource texPositionSource = autoRoofEntity?.GenerateBlockTextureSource();
		if (autoRoofEntity != null)
		{
			if (autoRoofEntity.MaterialsReadOnly.Count == 0 && autoRoofEntity is AutoRoofEntityChiseled autoRoofEntityChiseled && autoRoofEntityChiseled.VoxelCuboids.Count > 0 && autoRoofEntityChiseled.BlockIds.Length != 0)
			{
				return capi.World.BlockAccessor.GetBlock(autoRoofEntityChiseled.BlockIds[0]).GetRandomColor(capi, pos, facing, rndIndex);
			}
			if (texPositionSource != null)
			{
				string textureCode = ((autoRoofEntity.SnowCovered > 0) ? "snow-1" : "color");
				int num = capi.BlockTextureAtlas.GetRandomColor(texPositionSource[textureCode], rndIndex);
				switch (autoRoofEntity.RoofVariant)
				{
				case "sod":
				case "sod-bare":
				case "leaf":
				{
					ColorMapData? colorMapData = capi.World.GetColorMapData(this, pos.X, pos.Y, pos.Z);
					if (colorMapData.HasValue)
					{
						ColorMapData value = colorMapData.Value;
						num = capi.World.ApplyColorMapOnRgba("climatePlantTint", "seasonalGrass", num, value.Rainfall, value.Temperature);
					}
					break;
				}
				}
				return num;
			}
		}
		return 0;
	}

	public static string FrameVariant(CollectibleObject collectible, FrameOffhand offhand)
	{
		foreach (var (result, autoRoofFrame2) in Frames)
		{
			EnumTool? tool = autoRoofFrame2.Offhand.Tool;
			AssetLocation[] code;
			if (tool.HasValue)
			{
				if (offhand.Tool != autoRoofFrame2.Offhand.Tool)
				{
					continue;
				}
			}
			else if (autoRoofFrame2.Offhand.Material != null)
			{
				if (offhand.Collectible == null)
				{
					continue;
				}
				bool flag = false;
				code = autoRoofFrame2.Offhand.Material.Code;
				for (int i = 0; i < code.Length; i++)
				{
					if (flag = WildcardUtil.Match(code[i], offhand.Collectible.Collectible?.Code))
					{
						break;
					}
				}
				if (!flag)
				{
					continue;
				}
			}
			code = autoRoofFrame2.Material.Code;
			for (int i = 0; i < code.Length; i++)
			{
				if (WildcardUtil.Match(code[i], collectible.Code))
				{
					return result;
				}
			}
		}
		return "None";
	}

	public static float GetBaseRotation(string side)
	{
		return side switch
		{
			"west" => 180f, 
			"north" => 90f, 
			"south" => 270f, 
			_ => 0f, 
		};
	}

	public static Vec3f GetShapeTranslation(string side)
	{
		float num = 0.000468f;
		Vec3f result = null;
		if (!(side == "east"))
		{
			if (side == "north")
			{
				result = new Vec3f(num, 0f, 0f);
			}
		}
		else
		{
			result = new Vec3f(0f, 0f, num);
		}
		return result;
	}

	public static string RoofVariant(IReadOnlyList<AutoRoofMaterialCollection> materials, bool relaxed = false)
	{
		if (materials == null || AutoRoofVariants == null)
		{
			return "None";
		}
		int count = materials.Count;
		foreach (var (result, autoRoofVariant2) in AutoRoofVariants)
		{
			if (autoRoofVariant2?.Materials != null && autoRoofVariant2.Materials.Length == count && MatchesHistoryUpTo(autoRoofVariant2, materials, count, relaxed))
			{
				return result;
			}
		}
		return "None";
	}

	public static void ResolveOffhandTools(List<AutoRoofMaterialCollection> materials)
	{
		for (int i = 0; i < materials.Count; i++)
		{
			int num = i + 1;
			foreach (var (_, autoRoofVariant2) in AutoRoofVariants)
			{
				if ((autoRoofVariant2.Offhand?.Tool).HasValue && autoRoofVariant2.Materials != null && autoRoofVariant2.Materials.Length == num && MatchesHistoryUpTo(autoRoofVariant2, materials, num, relaxed: true))
				{
					materials[i].OffhandTool = autoRoofVariant2.Offhand.Tool;
					break;
				}
			}
		}
	}

	public override void OnBlockRemoved(IWorldAccessor world, BlockPos pos)
	{
		base.OnBlockRemoved(world, pos);
		for (int i = 0; i < 6; i++)
		{
			BlockPos position = pos.AddCopy(BlockFacing.ALLFACES[i]);
			(world.BlockAccessor.GetBlockEntity(position) as IAutoRoofEntity)?.ReconfigureEntity();
		}
		for (int j = 0; j < 4; j++)
		{
			BlockPos position2 = pos.AddCopy(BlockFacing.ALLFACES[j]).AddCopy(BlockFacing.UP);
			BlockPos position3 = pos.AddCopy(BlockFacing.ALLFACES[j]).AddCopy(BlockFacing.DOWN);
			(world.BlockAccessor.GetBlockEntity(position2) as IAutoRoofEntity)?.ReconfigureEntity();
			(world.BlockAccessor.GetBlockEntity(position3) as IAutoRoofEntity)?.ReconfigureEntity();
		}
	}

	public override void OnNeighbourBlockChange(IWorldAccessor world, BlockPos pos, BlockPos neibpos)
	{
		base.OnNeighbourBlockChange(world, pos, neibpos);
		if (world.Side != EnumAppSide.Client || !(world.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity) || pos.Y != neibpos.Y + 1)
		{
			return;
		}
		if (world.BlockAccessor.GetBlock(neibpos) is BlockFence)
		{
			if (autoRoofEntity.FenceConnectMesh == null)
			{
				autoRoofEntity.RoofData.Owner.MarkDirty(redrawOnClient: true);
			}
		}
		else if (autoRoofEntity.FenceConnectMesh != null)
		{
			autoRoofEntity.FenceConnectMesh = null;
			autoRoofEntity.RoofData.Owner.MarkDirty(redrawOnClient: true);
		}
	}

	public static ItemStack ResolveMaterials(IWorldAccessor worldAccessForResolve, ItemStack stack)
	{
		if (WildcardUtil.Match(new AssetLocation("game:metalsheet-copper-*"), stack.Collectible.Code))
		{
			Item item = worldAccessForResolve.GetItem(new AssetLocation("game:metalplate-copper"));
			if (item != null)
			{
				return new ItemStack(item, stack.StackSize);
			}
		}
		if (WildcardUtil.Match(new AssetLocation("game:hide-*"), stack.Collectible.Code) && stack.Collectible.Variant["type"] != "pelt")
		{
			Item item2 = worldAccessForResolve.GetItem(stack.Collectible.CodeWithVariant("type", "pelt"));
			if (item2 != null)
			{
				return new ItemStack(item2, stack.StackSize);
			}
		}
		if (WildcardUtil.Match(new AssetLocation("tailorsdelight:@leatherbundle-(raw|oiled)"), stack.Collectible.Code))
		{
			Item item3 = worldAccessForResolve.GetItem(new AssetLocation("tailorsdelight:leatherbundle-pelt"));
			if (item3 != null)
			{
				return new ItemStack(item3, stack.StackSize);
			}
		}
		return stack;
	}

	public static bool MatchesPrimaryAt(AutoRoofVariant variant, CollectibleObject collectible, int stepIndex, CollectibleObject offhand = null)
	{
		if (variant?.Materials == null || collectible?.Code == null)
		{
			return false;
		}
		if (stepIndex < 0 || stepIndex >= variant.Materials.Length)
		{
			return false;
		}
		AutoRoofMaterialInfo autoRoofMaterialInfo = variant.Materials[stepIndex]?.Primary;
		if (autoRoofMaterialInfo?.Code == null)
		{
			return false;
		}
		bool flag = false;
		AssetLocation[] code = autoRoofMaterialInfo.Code;
		foreach (AssetLocation assetLocation in code)
		{
			if (assetLocation != null && WildcardUtil.Match(assetLocation, collectible.Code))
			{
				flag = true;
				break;
			}
		}
		if (!flag)
		{
			return false;
		}
		if (stepIndex != variant.Materials.Length - 1 || variant.Offhand == null)
		{
			return true;
		}
		EnumTool? tool = variant.Offhand.Tool;
		if (tool.HasValue)
		{
			return variant.Offhand.Tool == offhand?.Tool;
		}
		if (variant.Offhand.Material != null)
		{
			if (offhand == null)
			{
				return false;
			}
			code = variant.Offhand.Material.Code;
			foreach (AssetLocation assetLocation2 in code)
			{
				if (assetLocation2 != null && WildcardUtil.Match(assetLocation2, offhand.Code))
				{
					return true;
				}
			}
			return false;
		}
		return true;
	}

	public static bool MatchesHistoryUpTo(AutoRoofVariant variant, IReadOnlyList<AutoRoofMaterialCollection> currentMaterials, int count, bool relaxed = false)
	{
		if (variant?.Materials == null || currentMaterials == null)
		{
			return false;
		}
		if (variant.Materials.Length < count)
		{
			return false;
		}
		if (count == 0)
		{
			return true;
		}
		for (int i = 0; i < count; i++)
		{
			AutoRoofMaterialInfoCollection autoRoofMaterialInfoCollection = variant.Materials[i];
			AutoRoofMaterialCollection autoRoofMaterialCollection = currentMaterials[i];
			if (autoRoofMaterialInfoCollection?.Primary?.Code == null || autoRoofMaterialCollection?.Primary?.Collectible?.Code == null)
			{
				return false;
			}
			bool flag = false;
			AssetLocation[] code = autoRoofMaterialInfoCollection.Primary.Code;
			foreach (AssetLocation assetLocation in code)
			{
				if (assetLocation != null && WildcardUtil.Match(assetLocation, autoRoofMaterialCollection.Primary.Collectible.Code))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				return false;
			}
		}
		if (!relaxed && variant.Offhand != null && count == variant.Materials.Length)
		{
			AutoRoofMaterialCollection autoRoofMaterialCollection2 = currentMaterials[count - 1];
			EnumTool? tool = variant.Offhand.Tool;
			if (tool.HasValue)
			{
				return variant.Offhand.Tool == autoRoofMaterialCollection2.OffhandTool;
			}
			if (variant.Offhand.Material != null)
			{
				if (autoRoofMaterialCollection2.OffhandCollectible == null)
				{
					return false;
				}
				AssetLocation[] code = variant.Offhand.Material.Code;
				foreach (AssetLocation assetLocation2 in code)
				{
					if (assetLocation2 != null && WildcardUtil.Match(assetLocation2, autoRoofMaterialCollection2.OffhandCollectible.Collectible.Code))
					{
						return true;
					}
				}
				return false;
			}
		}
		return true;
	}

	public static bool IsItemInteractable(CollectibleObject heldCollectible, IReadOnlyList<AutoRoofMaterialCollection> currentMaterials, IEnumerable<AutoRoofVariant> availableVariants)
	{
		if (heldCollectible == null)
		{
			return false;
		}
		int num = currentMaterials?.Count ?? 0;
		foreach (AutoRoofVariant availableVariant in availableVariants)
		{
			if (availableVariant?.Materials != null && availableVariant.Materials.Length > num && (num <= 0 || MatchesHistoryUpTo(availableVariant, currentMaterials, num)) && MatchesPrimaryAt(availableVariant, heldCollectible, num))
			{
				return true;
			}
		}
		return false;
	}
}
