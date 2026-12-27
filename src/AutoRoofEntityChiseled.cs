using System;
using System.Collections.Generic;
using System.IO;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace VSRoofing;

public class AutoRoofEntityChiseled : BlockEntityChisel, IRotatable, IAutoRoofEntity
{
	private static string[] OrientationStates = new string[3] { "ns", "we", "ud" };

	public AutoRoofData RoofData { get; private set; }

	public AutoRoofEntityChiseled()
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

	public static bool HasChiselData(ITreeAttribute tree)
	{
		IntArrayAttribute obj = tree["cuboids"] as IntArrayAttribute;
		if (obj == null)
		{
			return false;
		}
		return obj.value?.Length > 0;
	}

	public static AutoRoofEntity DowngradeToBasic(IWorldAccessor world, BlockPos pos, Block fallbackBlock = null)
	{
		if (!(world.BlockAccessor.GetBlockEntity(pos) is AutoRoofEntityChiseled { RoofData: var roofData }))
		{
			if (fallbackBlock != null && world.BlockAccessor.GetBlock(pos).Id == 0)
			{
				world.BlockAccessor.SetBlock(fallbackBlock.BlockId, pos);
			}
			return world.BlockAccessor.GetBlockEntity(pos) as AutoRoofEntity;
		}
		roofData.Owner = null;
		world.BlockAccessor.SpawnBlockEntity("vsroofing.AutoRoofEntityBasic", pos);
		AutoRoofEntity obj = world.BlockAccessor.GetBlockEntity(pos) as AutoRoofEntity;
		obj?.AttachRoofData(roofData);
		roofData.SyncTypeVariant();
		return obj;
	}

	public override void OnBlockPlaced(ItemStack byItemStack = null)
	{
		RoofData.OnBlockPlaced(byItemStack);
		base.OnBlockPlaced(byItemStack);
	}

	public override void OnPlacementBySchematic(ICoreServerAPI api, IBlockAccessor blockAccessor, BlockPos pos, Dictionary<int, Dictionary<int, int>> replaceBlocks, int centerrockblockid, Block layerBlock, bool resolveImports)
	{
		base.OnPlacementBySchematic(api, blockAccessor, pos, replaceBlocks, centerrockblockid, layerBlock, resolveImports);
		RoofData.OnPlacementBySchematic();
	}

	public override void OnBlockRemoved()
	{
		base.OnBlockRemoved();
		if (RoofData.Owner == this)
		{
			RoofData.RoofMesh?.Dispose();
			RoofData.FenceConnectMesh?.Dispose();
		}
		Mesh?.Dispose();
	}

	public override void HistoryStateRestore()
	{
		base.HistoryStateRestore();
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
		Mesh?.Dispose();
	}

	public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
	{
		int lightAbsorption = RoofData.LightAbsorption;
		base.FromTreeAttributes(tree, worldAccessForResolve);
		RoofData.MarkLightAbsorptionChanged(lightAbsorption);
		RoofData.FromTreeAttributes(tree, worldAccessForResolve);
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
		if (BlockIds != null && BlockIds.Length != 0)
		{
			base.OnTesselation(mesher, tessThreadTesselator);
		}
		RoofData.AddRoofMeshes(mesher, tessThreadTesselator);
		return true;
	}

	public bool OnAddFillInteraction(IPlayer byPlayer, Block block)
	{
		if (VoxelCuboids.Count == 0)
		{
			if (RoofData.IsValidFillMaterial(block))
			{
				EnableChisel(block);
				if (byPlayer != null && byPlayer.WorldData.CurrentGameMode == EnumGameMode.Survival)
				{
					byPlayer.InventoryManager.ActiveHotbarSlot?.TakeOut(1);
					byPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
				}
				MarkDirty(redrawOnClient: true, byPlayer);
				return true;
			}
		}
		else if (RoofData.IsValidFillMaterial(block))
		{
			AddMaterial(block, out var isFull, compareToPickBlock: false);
			if (!isFull)
			{
				if (byPlayer != null && byPlayer.WorldData.CurrentGameMode == EnumGameMode.Survival)
				{
					byPlayer.InventoryManager.ActiveHotbarSlot?.TakeOut(1);
					byPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
				}
				MarkDirty();
				return true;
			}
		}
		return false;
	}

	public bool OnBlockWattleFenceInteraction(IWorldAccessor world, IPlayer byPlayer)
	{
		Block block = null;
		ItemSlot daubslot = null;
		byPlayer.Entity.WalkInventory((ItemSlot slot) =>
		{
			if (slot.Empty)
			{
				return true;
			}
			ItemStack? itemstack = slot.Itemstack;
			if (itemstack != null && itemstack.Collectible?.Code?.Path.StartsWithFast("daubraw") == true && slot.Itemstack.StackSize >= 6)
			{
				string text = slot.Itemstack.Collectible.Variant["color"];
				block = world.GetBlock(new AssetLocation("daub-" + text + "-wattle"));
				daubslot = slot;
				return false;
			}
			return true;
		});
		if (block == null)
		{
			(Api as ICoreClientAPI)?.TriggerIngameError(this, "missing-daub", Lang.Get("vsroofing:missing-daub"));
			return false;
		}
		if (BlockIds != null && BlockIds.Contains(block.Id))
		{
			(Api as ICoreClientAPI)?.TriggerIngameError(this, "duplicate-daub", Lang.Get("vsroofing:duplicate-daub"));
			return false;
		}
		if (VoxelCuboids.Count == 0)
		{
			EnableChisel(block);
			if (byPlayer != null && byPlayer.WorldData.CurrentGameMode == EnumGameMode.Survival)
			{
				byPlayer.InventoryManager.ActiveHotbarSlot?.TakeOut(1);
				byPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
				daubslot?.TakeOut(6);
				daubslot?.MarkDirty();
			}
			MarkDirty(redrawOnClient: true, byPlayer);
			return true;
		}
		AddMaterial(block, out var isFull, compareToPickBlock: false);
		if (!isFull)
		{
			if (byPlayer != null && byPlayer.WorldData.CurrentGameMode == EnumGameMode.Survival)
			{
				byPlayer.InventoryManager.ActiveHotbarSlot?.TakeOut(1);
				byPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
				daubslot?.TakeOut(6);
				daubslot?.MarkDirty();
			}
			MarkDirty();
			return true;
		}
		return false;
	}

	public bool OnDaubInteraction(IWorldAccessor world, IPlayer byPlayer, Item daubraw)
	{
		if (VoxelCuboids.Count == 0)
		{
			return false;
		}
		Block block = null;
		int num = 0;
		for (int i = 0; i < BlockIds.Length; i++)
		{
			Block block2 = world.GetBlock(BlockIds[i]);
			if (!block2.Code.Path.StartsWith("daub"))
			{
				continue;
			}
			string text = block2.Variant["type"];
			string text2 = block2.Variant["color"];
			if (text != "normal" && text2 == daubraw.Variant["color"])
			{
				string text3;
				if (text == "wattle")
				{
					text3 = "-cracked";
				}
				else
				{
					text3 = ((!(text == "cracked")) ? "-wattle" : "-normal");
				}
				string text4 = text3;
				block = world.GetBlock(new AssetLocation("daub-" + text2 + text4));
				num = i;
				break;
			}
		}
		if (block == null)
		{
			return false;
		}
		if (BlockIds.Contains(block.Id))
		{
			return false;
		}
		int lightAbsorption = RoofData.LightAbsorption;
		BlockIds[num] = block.Id;
		RoofData.MarkLightAbsorptionChanged(lightAbsorption);
		if (byPlayer != null && byPlayer.WorldData.CurrentGameMode == EnumGameMode.Survival)
		{
			byPlayer.InventoryManager.ActiveHotbarSlot?.TakeOut(1);
			byPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
		}
		MarkDirty(redrawOnClient: true, byPlayer);
		return true;
	}

	public bool OnWrenchInteraction(IPlayer byPlayer)
	{
		if (VoxelCuboids.Count > 0)
		{
			bool flag = false;
			for (int i = 0; i < BlockIds.Length; i++)
			{
				bool flag2 = false;
				Block block = Api.World.BlockAccessor.GetBlock(BlockIds[i]);
				string text = block.Variant["orientation"];
				if (text == null)
				{
					text = block.Variant["rotation"];
					flag2 = true;
				}
				if (text == null)
				{
					continue;
				}
				int num = OrientationStates.IndexOf(text);
				if (num >= 0)
				{
					num++;
					if (num >= OrientationStates.Length)
					{
						num = 0;
					}
					AssetLocation code = block.CodeWithVariant(flag2 ? "rotation" : "orientation", OrientationStates[num]);
					Block block2 = Api.World.BlockAccessor.GetBlock(code);
					if (block2 != null)
					{
						BlockIds[i] = block2.Id;
						flag = true;
					}
				}
			}
			if (flag)
			{
				MarkDirty(redrawOnClient: true, byPlayer);
				return true;
			}
		}
		return false;
	}

	private void RebuildVoxelCuboidsFromChiselBoxes()
	{
		Cuboidf[] array = RoofData.GenerateChiselBoxes();
		foreach (Cuboidf cuboidf in array)
		{
			uint item = BlockEntityMicroBlock.ToUint((int)MathF.Round(16f * cuboidf.X1), (int)MathF.Round(16f * cuboidf.Y1), (int)MathF.Round(16f * cuboidf.Z1), (int)MathF.Round(16f * cuboidf.X2), (int)MathF.Round(16f * cuboidf.Y2), (int)MathF.Round(16f * cuboidf.Z2), 0);
			VoxelCuboids.Add(item);
		}
	}

	public void ToPickBlockAttributes(ITreeAttribute tree)
	{
		RoofData.ToPickBlockAttributes(tree);
		if (VoxelCuboids.Count > 0)
		{
			tree["Fill"] = new IntArrayAttribute(BlockIds);
		}
	}

	public void EnableChisel(params Block[] fillBlocks)
	{
		int lightAbsorption = RoofData.LightAbsorption;
		BlockIds = Array.Empty<int>();
		AvailMaterialQuantities = Array.Empty<ushort>();
		foreach (Block addblock in fillBlocks)
		{
			AddMaterial(addblock, out var _, compareToPickBlock: false);
		}
		RebuildVoxelCuboidsFromChiselBoxes();
		BlockName = "Fill";
		RebuildCuboidList();
		selectionBoxesVoxels = null;
		RoofData.SyncTypeVariant();
		RoofData.MarkLightAbsorptionChanged(lightAbsorption);
	}

	public void ReconfigureChisel()
	{
		int lightAbsorption = RoofData.LightAbsorption;
		VoxelCuboids.Clear();
		RebuildVoxelCuboidsFromChiselBoxes();
		RebuildCuboidList();
		RoofData.MarkLightAbsorptionChanged(lightAbsorption);
		selectionBoxesVoxels = Array.Empty<Cuboidf>();
		if (Api.Side == EnumAppSide.Client)
		{
			MarkMeshDirty();
		}
		MarkDirty(redrawOnClient: true);
	}

	public void RemoveChisel()
	{
		int lightAbsorption = RoofData.LightAbsorption;
		VoxelCuboids.Clear();
		RebuildCuboidList();
		BlockIds = Array.Empty<int>();
		selectionBoxesVoxels = Array.Empty<Cuboidf>();
		AvailMaterialQuantities = Array.Empty<ushort>();
		if (Api.Side == EnumAppSide.Client)
		{
			MarkMeshDirty();
			BlockEntityMicroBlock.UpdateNeighbors(this);
		}
		MarkDirty(redrawOnClient: true);
		DowngradeToBasic(Api.World, Pos, Block);
		RoofData.MarkLightAbsorptionChanged(lightAbsorption);
	}

	public override void OnReceivedClientPacket(IServerPlayer player, int packetId, SerializedData packetData, ref CachedAccessPerms perms)
	{
		if (packetId == 1010)
		{
			if (!perms.TryAccessingBlockAtPos(EnumBlockAccessFlags.Use, validatePickRange: true, "chisel"))
			{
				player.InventoryManager.ActiveHotbarSlot.MarkDirty();
				return;
			}
			BinarySpanReader binarySpanReader = packetData.AsBinaryReader();
			Vec3i voxelPos = new Vec3i(binarySpanReader.ReadInt32LE(), binarySpanReader.ReadInt32LE(), binarySpanReader.ReadInt32LE());
			bool isBreak = binarySpanReader.ReadBoolean();
			BlockFacing facing = BlockFacing.ALLFACES[binarySpanReader.ReadUInt16LE()];
			nowmaterialIndex = (byte)((BlockIds != null && BlockIds.Length > 0) ? Math.Clamp(binarySpanReader.ReadUInt8LE(), (byte)0, (byte)(BlockIds.Length - 1)) : 0);
			UpdateVoxel(player, player.InventoryManager.ActiveHotbarSlot, voxelPos, facing, isBreak);
			return;
		}
		base.OnReceivedClientPacket(player, packetId, packetData, ref perms);
	}

	internal void OnBlockInteract(IPlayer byPlayer, BlockSelection blockSel, bool isBreak)
	{
		if (Api.World.Side == EnumAppSide.Client && DetailingMode)
		{
			Cuboidf[] orCreateVoxelSelectionBoxes = GetOrCreateVoxelSelectionBoxes(byPlayer);
			if (blockSel.SelectionBoxIndex < orCreateVoxelSelectionBoxes.Length)
			{
				Cuboidf cuboidf = orCreateVoxelSelectionBoxes[blockSel.SelectionBoxIndex];
				Vec3i voxelPos = new Vec3i((int)(16f * cuboidf.X1), (int)(16f * cuboidf.Y1), (int)(16f * cuboidf.Z1));
				UpdateVoxel(byPlayer, byPlayer.InventoryManager.ActiveHotbarSlot, voxelPos, blockSel.Face, isBreak);
			}
		}
	}

	internal void UpdateVoxel(IPlayer byPlayer, ItemSlot itemslot, Vec3i voxelPos, BlockFacing facing, bool isBreak)
	{
		if (!Api.World.Claims.TryAccess(byPlayer, Pos, EnumBlockAccessFlags.Use))
		{
			MarkDirty(redrawOnClient: true, byPlayer);
			return;
		}
		Block block = Block;
		int lightAbsorption = RoofData.LightAbsorption;
		if (GetChiselModeData(byPlayer).Apply(this, byPlayer, voxelPos, facing, isBreak, nowmaterialIndex))
		{
			RoofData.MarkLightAbsorptionChanged(lightAbsorption);
			if (Api.Side == EnumAppSide.Client)
			{
				MarkMeshDirty();
				BlockEntityMicroBlock.UpdateNeighbors(this);
			}
			RegenSelectionBoxes(Api.World, byPlayer);
			MarkDirty(redrawOnClient: true, byPlayer);
			if (Api.Side == EnumAppSide.Client)
			{
				SendUseOverPacket(voxelPos, facing, isBreak);
			}
			double posx = (float)Pos.X + (float)voxelPos.X / 16f;
			double posy = (float)Pos.InternalY + (float)voxelPos.Y / 16f;
			double posz = (float)Pos.Z + (float)voxelPos.Z / 16f;
			Api.World.PlaySoundAt(new AssetLocation("game:sounds/player/knap" + ((Api.World.Rand.Next(2) > 0) ? 1 : 2)), posx, posy, posz, byPlayer, randomizePitch: true, 12f);
			if (byPlayer.WorldData.CurrentGameMode != EnumGameMode.Creative && Api.World.Rand.Next(3) == 0)
			{
				itemslot.Itemstack?.Collectible.DamageItem(Api.World, byPlayer.Entity, itemslot);
			}
			if (VoxelCuboids.Count == 0)
			{
				MarkDirty(redrawOnClient: true);
				DowngradeToBasic(Api.World, Pos, block);
			}
		}
	}

	public override Cuboidf[] GetSelectionBoxes(IBlockAccessor world, BlockPos pos, IPlayer forPlayer = null)
	{
		if (VoxelCuboids.Count > 0)
		{
			ICoreAPI api = Api;
			if (api != null && api.Side == EnumAppSide.Client && DetailingMode)
			{
				if (forPlayer == null)
				{
					forPlayer = (Api.World as IClientWorldAccessor).Player;
				}
				int chiselSize = GetChiselSize(forPlayer);
				if (prevSize > 0 && prevSize != chiselSize)
				{
					selectionBoxesVoxels = null;
				}
				prevSize = chiselSize;
				return GetOrCreateVoxelSelectionBoxes(forPlayer);
			}
			return RoofData.SelectionBoxes.Append(base.GetSelectionBoxes(world, pos, forPlayer));
		}
		if (VSRoofingModSystem.Config.SimpleSelectionBoxesWhileBuilding && RoofData.MaterialsReadOnly.Count == 0 && RoofData.BuildingMode)
		{
			return new Cuboidf[1] { Cuboidf.Default() };
		}
		return RoofData.SelectionBoxes;
	}

	private Cuboidf[] GetOrCreateVoxelSelectionBoxes(IPlayer byPlayer)
	{
		if (selectionBoxesVoxels == null)
		{
			GenerateSelectionVoxelBoxes(byPlayer);
		}
		return selectionBoxesVoxels;
	}

	public override void OnStoreCollectibleMappings(Dictionary<int, AssetLocation> blockIdMapping, Dictionary<int, AssetLocation> itemIdMapping)
	{
		if (BlockIds != null)
		{
			base.OnStoreCollectibleMappings(blockIdMapping, itemIdMapping);
		}
		RoofData.StoreCollectibleMappings(blockIdMapping, itemIdMapping);
	}

	public override void OnLoadCollectibleMappings(IWorldAccessor worldForNewMappings, Dictionary<int, AssetLocation> oldBlockIdMapping, Dictionary<int, AssetLocation> oldItemIdMapping, int schematicSeed, bool resolveImports)
	{
		if (BlockIds != null)
		{
			base.OnLoadCollectibleMappings(worldForNewMappings, oldBlockIdMapping, oldItemIdMapping, schematicSeed, resolveImports);
		}
		RoofData.LoadCollectibleMappings(worldForNewMappings, oldBlockIdMapping, oldItemIdMapping);
	}
}
