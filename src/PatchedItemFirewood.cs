using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace VSRoofing;

public class PatchedItemFirewood : ItemFirewood
{
	public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
	{
		if (blockSel != null && byEntity?.World != null && byEntity.Controls.ShiftKey)
		{
			BlockPos position = blockSel.Position;
			Block block = byEntity.World.BlockAccessor.GetBlock(position);
			if (block is BlockFirepit || block is BlockPitkiln || block is BlockClayOven)
			{
				return;
			}
		}
		CollectibleBehavior[] collectibleBehaviors = CollectibleBehaviors;
		EnumHandHandling handHandling = EnumHandHandling.NotHandled;
		CollectibleBehavior[] array = collectibleBehaviors;
		foreach (CollectibleBehavior obj in array)
		{
			EnumHandling handling2 = EnumHandling.PassThrough;
			obj.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handHandling, ref handling2);
			if (handling2 != EnumHandling.PassThrough)
			{
				handling = handHandling;
			}
			if (handling2 == EnumHandling.PreventSubsequent)
			{
				return;
			}
		}
		base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
	}
}
