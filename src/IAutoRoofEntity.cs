using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace VSRoofing;

public interface IAutoRoofEntity
{
	AutoRoofData RoofData { get; }

	AutoRoofType RoofType => RoofData.RoofType;

	AutoSlopeInfo Info => RoofData.Info;

	AutoSlopeCornerType RoofCornerType => RoofData.RoofCornerType;

	AutoSlopeCornerInfo? CornerInfo => RoofData.CornerInfo;

	(AutoSlopeCornerInfo? cw, AutoSlopeCornerInfo? ccw)? RidgeCornerInfo => RoofData.RidgeCornerInfo;

	AutoSlopeInfo?[] RidgeInfo => RoofData.RidgeInfo;

	EaveVariant[]? RidgeRoofInfo => RoofData.RidgeRoofInfo;

	Block Block => RoofData.Owner.Block;

	EaveVariant SideEaveVariant => RoofData.SideEaveVariant;

	string FrameVariant => RoofData.FrameVariant;

	string RoofVariant => RoofData.RoofVariant;

	bool HardLocked => RoofData.HardLocked;

	int LightAbsorption => RoofData.LightAbsorption;

	List<AutoRoofMaterialCollection> Materials => RoofData.Materials;

	IReadOnlyList<AutoRoofMaterialCollection> MaterialsReadOnly => RoofData.MaterialsReadOnly;

	ItemStack Plant
	{
		get
		{
			return RoofData.Plant;
		}
		set
		{
			RoofData.Plant = value;
		}
	}

	int SnowCovered
	{
		get
		{
			return RoofData.SnowCovered;
		}
		set
		{
			RoofData.SnowCovered = value;
		}
	}

	Item Frame => RoofData.Frame;

	FrameOffhand Offhand => RoofData.Offhand;

	MeshData FenceConnectMesh
	{
		get
		{
			return RoofData.FenceConnectMesh;
		}
		set
		{
			RoofData.FenceConnectMesh = value;
		}
	}

	bool BuildingMode => RoofData.BuildingMode;

	IReadOnlyList<string> HiddenBeams => RoofData.HiddenBeams;

	bool CanAddMaterial(CollectibleObject collectible, CollectibleObject offhand)
	{
		return RoofData.CanAddMaterial(collectible, offhand);
	}

	AutoSlopeInfo?[] CalculateRidgeInfo()
	{
		return RoofData.CalculateRidgeInfo();
	}

	AutoSlopeInfo?[] RoofDerivedRidgeInfo()
	{
		return RoofData.RoofDerivedRidgeInfo();
	}

	int GetRetention(BlockFacing facing, EnumRetentionType type)
	{
		return RoofData.GetRetention(facing, type);
	}

	void ClearMeshData()
	{
		RoofData.ClearMeshData();
	}

	ITexPositionSource GenerateBlockTextureSource()
	{
		return RoofData.GenerateBlockTextureSource();
	}

	EnumBlockMaterial GetBlockMaterial()
	{
		return RoofData.GetBlockMaterial();
	}

	BlockSounds GetRoofSounds()
	{
		return RoofData.GetRoofSounds();
	}

	void RemoveMaterial()
	{
		RoofData.RemoveMaterial();
	}

	void SyncTypeVariant()
	{
		RoofData.SyncTypeVariant();
	}

	void GenerateCollisionBoxes()
	{
		RoofData.GenerateCollisionBoxes();
	}

	void GenerateSelectionBoxes()
	{
		RoofData.GenerateSelectionBoxes();
	}

	bool OnCollectibleInteraction(IPlayer byPlayer, CollectibleObject collectible)
	{
		return RoofData.OnCollectibleInteraction(byPlayer, collectible);
	}

	bool OnPlantInteraction(IPlayer byPlayer, BlockPlant plant)
	{
		return RoofData.OnPlantInteraction(byPlayer, plant);
	}

	bool OnHammerInteraction(IPlayer byPlayer)
	{
		return RoofData.OnHammerInteraction(byPlayer);
	}

	bool OnSawInteraction(IPlayer byPlayer, BlockSelection blockSel)
	{
		return RoofData.OnSawInteraction(byPlayer, blockSel);
	}

	bool ReconfigureEntity(bool initialise = false, bool reconfigureChisel = true)
	{
		return RoofData.ReconfigureEntity(initialise, reconfigureChisel);
	}

	void ToPickBlockAttributes(ITreeAttribute tree)
	{
		RoofData.ToPickBlockAttributes(tree);
	}

	bool SideIsSolid(int faceIndex)
	{
		return RoofData.SideIsSolid(faceIndex);
	}

	Cuboidf[] GetCollisionBoxesAutoRoof(IBlockAccessor blockAccessor, BlockPos pos)
	{
		return RoofData.GetCollisionBoxesAutoRoof(blockAccessor, pos);
	}

	bool DoEmitSideAoAutoRoof(int facing)
	{
		return RoofData.DoEmitSideAoAutoRoof(facing);
	}

	MeshData GetBeamHighlightMesh(Vec3f hitPosition, out string beamKey)
	{
		return RoofData.GetBeamHighlightMesh(hitPosition, out beamKey);
	}

	MeshData GetHiddenBeamsHighlightMesh(out string beamKey)
	{
		return RoofData.GetHiddenBeamsHighlightMesh(out beamKey);
	}

	bool OnAddFillInteraction(IPlayer byPlayer, Block block);

	bool OnBlockWattleFenceInteraction(IWorldAccessor world, IPlayer byPlayer);

	bool OnDaubInteraction(IWorldAccessor world, IPlayer byPlayer, Item daubraw);

	bool OnWrenchInteraction(IPlayer byPlayer);

	Cuboidf[] GetSelectionBoxes(IBlockAccessor world, BlockPos pos, IPlayer forPlayer = null);
}
