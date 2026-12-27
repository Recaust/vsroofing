using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace VSRoofing;

public class CollectibleBehaviorRoofChisel : CollectibleBehavior
{
	private ICoreAPI Api;

	public CollectibleBehaviorRoofChisel(CollectibleObject collObj)
		: base(collObj)
	{
	}

	public override void OnLoaded(ICoreAPI api)
	{
		Api = api;
	}

	public override void OnHeldAttackStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, ref EnumHandHandling handHandling, ref EnumHandling handling)
	{
		IPlayer player = (byEntity as EntityPlayer)?.Player;
		if (blockSel?.Position == null)
		{
			return;
		}
		BlockPos position = blockSel.Position;
		Block block = byEntity.World.BlockAccessor.GetBlock(position);
		if (!(block is RoofBlock))
		{
			return;
		}
		ItemSlot leftHandItemSlot = byEntity.LeftHandItemSlot;
		if ((leftHandItemSlot == null || leftHandItemSlot.Itemstack?.Collectible?.Tool != EnumTool.Hammer) && (player == null || player.WorldData.CurrentGameMode != EnumGameMode.Creative))
		{
			(Api as ICoreClientAPI)?.TriggerIngameError(this, "nohammer", Lang.Get("vsroofing:missing-hammer"));
			handHandling = EnumHandHandling.PreventDefault;
		}
		else if (!byEntity.World.Claims.TryAccess(player, position, EnumBlockAccessFlags.BuildOrBreak))
		{
			player.InventoryManager.ActiveHotbarSlot.MarkDirty();
		}
		else if (block is RoofBlock)
		{
			AutoRoofEntityChiseled obj = byEntity.World.BlockAccessor.GetBlockEntity(blockSel.Position) as AutoRoofEntityChiseled;
			if (obj != null && obj.VoxelCuboids.Count > 0)
			{
				OnBlockInteract(byEntity.World, player, blockSel, isBreak: true, ref handHandling, ref handling);
			}
		}
	}

	public override void OnHeldInteractStart(ItemSlot itemslot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handHandling, ref EnumHandling handling)
	{
		if (handHandling == EnumHandHandling.PreventDefault)
		{
			return;
		}
		IPlayer player = (byEntity as EntityPlayer)?.Player;
		if (blockSel?.Position == null)
		{
			return;
		}
		BlockPos position = blockSel.Position;
		if (byEntity.World.BlockAccessor.GetBlock(position) is RoofBlock)
		{
			ItemSlot leftHandItemSlot = byEntity.LeftHandItemSlot;
			if ((leftHandItemSlot == null || leftHandItemSlot.Itemstack?.Collectible?.Tool != EnumTool.Hammer) && (player == null || player.WorldData.CurrentGameMode != EnumGameMode.Creative))
			{
				(Api as ICoreClientAPI)?.TriggerIngameError(this, "nohammer", Lang.Get("vsroofing:missing-hammer"));
				handHandling = EnumHandHandling.PreventDefault;
				handling = EnumHandling.PreventSubsequent;
			}
			else if (byEntity.World.BlockAccessor.GetBlockEntity(blockSel.Position) is AutoRoofEntityChiseled autoRoofEntityChiseled && autoRoofEntityChiseled.VoxelCuboids.Count > 0)
			{
				OnBlockInteract(byEntity.World, player, blockSel, isBreak: false, ref handHandling, ref handling);
			}
		}
	}

	public void OnBlockInteract(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel, bool isBreak, ref EnumHandHandling handHandling, ref EnumHandling handling)
	{
		if (!world.Claims.TryAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.BuildOrBreak))
		{
			byPlayer.InventoryManager.ActiveHotbarSlot.MarkDirty();
		}
		else if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is AutoRoofEntityChiseled autoRoofEntityChiseled)
		{
			int num = byPlayer.InventoryManager.ActiveHotbarSlot.Itemstack.Attributes.GetInt("materialId", -1);
			if (num >= 0)
			{
				autoRoofEntityChiseled.SetNowMaterialId(num);
			}
			autoRoofEntityChiseled.OnBlockInteract(byPlayer, blockSel, isBreak);
			handHandling = EnumHandHandling.PreventDefault;
			handling = EnumHandling.PreventSubsequent;
		}
	}
}
