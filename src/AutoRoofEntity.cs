using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace VSRoofing;

public class AutoRoofEntity : BlockEntity, IAutoRoofEntity, IRotatable
{
	private ITreeAttribute schematicChiselTree;

	private Dictionary<int, AssetLocation> schematicBlockIdMapping;

	private Dictionary<int, AssetLocation> schematicItemIdMapping;

	private int schematicSeedForChisel;

	public AutoRoofData RoofData { get; private set; }

	public AutoRoofEntity()
	{
		RoofData = new AutoRoofData
		{
			Owner = this
		};
	}

	internal void AttachRoofData(AutoRoofData data)
	{
		RoofData = data;
		RoofData.Owner = this;
	}

	public static AutoRoofEntityChiseled UpgradeToChiseled(IWorldAccessor world, BlockPos pos)
	{
		if (!(world.BlockAccessor.GetBlockEntity(pos) is AutoRoofEntity { RoofData: var roofData }))
		{
			return world.BlockAccessor.GetBlockEntity(pos) as AutoRoofEntityChiseled;
		}
		roofData.Owner = null;
		world.BlockAccessor.SpawnBlockEntity("vsroofing.AutoRoofEntity", pos);
		AutoRoofEntityChiseled obj = world.BlockAccessor.GetBlockEntity(pos) as AutoRoofEntityChiseled;
		obj.AttachRoofData(roofData);
		return obj;
	}

	public override void OnBlockPlaced(ItemStack byItemStack = null)
	{
		RoofData.OnBlockPlaced(byItemStack);
		base.OnBlockPlaced(byItemStack);
	}

	public void OnTransformed(IWorldAccessor worldAccessor, ITreeAttribute tree, int degreeRotation, Dictionary<int, AssetLocation> oldBlockIdMapping, Dictionary<int, AssetLocation> oldItemIdMapping, EnumAxis? flipAxis)
	{
		RoofData.OnTransformed(worldAccessor, tree, degreeRotation, oldBlockIdMapping, oldItemIdMapping, flipAxis);
		if (!flipAxis.HasValue && AutoRoofEntityChiseled.HasChiselData(tree))
		{
			BlockEntityMicroBlock blockEntityMicroBlock = new BlockEntityMicroBlock();
			blockEntityMicroBlock.Pos = Pos;
			blockEntityMicroBlock.OnTransformed(worldAccessor, tree, degreeRotation, oldBlockIdMapping, oldItemIdMapping, flipAxis);
		}
	}

	public override void OnPlacementBySchematic(ICoreServerAPI api, IBlockAccessor blockAccessor, BlockPos pos, Dictionary<int, Dictionary<int, int>> replaceBlocks, int centerrockblockid, Block layerBlock, bool resolveImports)
	{
		if (schematicChiselTree != null)
		{
			blockAccessor.SpawnBlockEntity("vsroofing.AutoRoofEntity", pos);
			AutoRoofEntityChiseled obj = blockAccessor.GetBlockEntity(pos) as AutoRoofEntityChiseled;
			obj.FromTreeAttributes(schematicChiselTree, api.World);
			obj.OnLoadCollectibleMappings(api.World, schematicBlockIdMapping, schematicItemIdMapping, schematicSeedForChisel, resolveImports);
			obj.OnPlacementBySchematic(api, blockAccessor, pos, replaceBlocks, centerrockblockid, layerBlock, resolveImports);
		}
		else
		{
			base.OnPlacementBySchematic(api, blockAccessor, pos, replaceBlocks, centerrockblockid, layerBlock, resolveImports);
			RoofData.OnPlacementBySchematic();
		}
	}

	public override void OnBlockRemoved()
	{
		base.OnBlockRemoved();
		if (RoofData.Owner == this)
		{
			RoofData.RoofMesh?.Dispose();
			RoofData.FenceConnectMesh?.Dispose();
		}
	}

	public override void Initialize(ICoreAPI api)
	{
		base.Initialize(api);
		RoofData.Initialize();
	}

	public override void OnBlockUnloaded()
	{
		base.OnBlockUnloaded();
		if (RoofData.Owner == this)
		{
			RoofData.RoofMesh?.Dispose();
			RoofData.FenceConnectMesh?.Dispose();
			RoofData.PlantMesh?.Dispose();
		}
	}

	public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
	{
		base.FromTreeAttributes(tree, worldAccessForResolve);
		RoofData.FromTreeAttributes(tree, worldAccessForResolve);
		schematicChiselTree = (AutoRoofEntityChiseled.HasChiselData(tree) ? tree : null);
	}

	public override void ToTreeAttributes(ITreeAttribute tree)
	{
		base.ToTreeAttributes(tree);
		RoofData.ToTreeAttributes(tree);
	}

	public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tessThreadTesselator)
	{
		if (RoofData.Frame == null || !(Block is RoofBlock))
		{
			return true;
		}
		RoofData.AddRoofMeshes(mesher, tessThreadTesselator);
		return true;
	}

	public Cuboidf[] GetSelectionBoxes(IBlockAccessor world, BlockPos pos, IPlayer forPlayer = null)
	{
		if (VSRoofingModSystem.Config.SimpleSelectionBoxesWhileBuilding && RoofData.MaterialsReadOnly.Count == 0 && RoofData.BuildingMode)
		{
			return new Cuboidf[1] { Cuboidf.Default() };
		}
		return RoofData.SelectionBoxes;
	}

	public override void OnStoreCollectibleMappings(Dictionary<int, AssetLocation> blockIdMapping, Dictionary<int, AssetLocation> itemIdMapping)
	{
		base.OnStoreCollectibleMappings(blockIdMapping, itemIdMapping);
		RoofData.StoreCollectibleMappings(blockIdMapping, itemIdMapping);
	}

	public override void OnLoadCollectibleMappings(IWorldAccessor worldForNewMappings, Dictionary<int, AssetLocation> oldBlockIdMapping, Dictionary<int, AssetLocation> oldItemIdMapping, int schematicSeed, bool resolveImports)
	{
		schematicBlockIdMapping = oldBlockIdMapping;
		schematicItemIdMapping = oldItemIdMapping;
		schematicSeedForChisel = schematicSeed;
		base.OnLoadCollectibleMappings(worldForNewMappings, oldBlockIdMapping, oldItemIdMapping, schematicSeed, resolveImports);
		RoofData.LoadCollectibleMappings(worldForNewMappings, oldBlockIdMapping, oldItemIdMapping);
	}

	public bool OnWrenchInteraction(IPlayer byPlayer)
	{
		return false;
	}

	public bool OnDaubInteraction(IWorldAccessor world, IPlayer byPlayer, Item daubraw)
	{
		return false;
	}

	public bool OnAddFillInteraction(IPlayer byPlayer, Block block)
	{
		if (!RoofData.IsValidFillMaterial(block))
		{
			return false;
		}
		return UpgradeToChiseled(Api.World, Pos).OnAddFillInteraction(byPlayer, block);
	}

	public bool OnBlockWattleFenceInteraction(IWorldAccessor world, IPlayer byPlayer)
	{
		bool hasDaub = false;
		byPlayer.Entity.WalkInventory((ItemSlot slot) =>
		{
			if (slot.Empty)
			{
				return true;
			}
			ItemStack? itemstack = slot.Itemstack;
			if (itemstack != null && itemstack.Collectible?.Code?.Path.StartsWithFast("daubraw") == true && slot.Itemstack.StackSize >= 6)
			{
				hasDaub = true;
				return false;
			}
			return true;
		});
		if (!hasDaub)
		{
			(Api as ICoreClientAPI)?.TriggerIngameError(this, "missing-daub", Lang.Get("vsroofing:missing-daub"));
			return false;
		}
		return UpgradeToChiseled(world, Pos).OnBlockWattleFenceInteraction(world, byPlayer);
	}
}
