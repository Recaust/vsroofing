using Vintagestory.API.Common;

namespace VSRoofing;

public class CollectibleBehaviorOffhand : CollectibleBehavior
{
	public CollectibleBehaviorOffhand(CollectibleObject collObj)
		: base(collObj)
	{
	}

	public override EnumItemStorageFlags GetStorageFlags(ItemStack stack, ref EnumHandling handling)
	{
		EnumItemStorageFlags storageFlags = stack.Collectible.StorageFlags;
		handling = EnumHandling.Handled;
		return storageFlags | EnumItemStorageFlags.Offhand;
	}
}
