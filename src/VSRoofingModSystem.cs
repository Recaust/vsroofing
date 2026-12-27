using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace VSRoofing;

public class VSRoofingModSystem : ModSystem
{
	private const string CONFIG_FILENAME = "VSRoofingConfig.json";

	public static ConfigData Config;

	private ICoreServerAPI serverApi;

	private ICoreClientAPI clientApi;

	public static AutoRoofBeamHighlightRenderer BeamHighlightRenderer { get; private set; }

	private void TryToLoadConfig(ICoreAPI api)
	{
		try
		{
			Config = api.LoadModConfig<ConfigData>("VSRoofingConfig.json");
			if (Config == null)
			{
				Config = new ConfigData();
			}
			api.StoreModConfig(Config, "VSRoofingConfig.json");
		}
		catch (Exception e)
		{
			Mod.Logger.Error("Could not load config! Loading default settings instead.");
			Mod.Logger.Error(e);
			Config = new ConfigData();
		}
	}

	public override void StartPre(ICoreAPI api)
	{
		base.StartPre(api);
		TryToLoadConfig(api);
	}

	public override void StartServerSide(ICoreServerAPI api)
	{
		api.Event.PlayerJoin += (IServerPlayer byPlayer) =>
		{
			Event_PlayerJoin(byPlayer, api);
		};
		serverApi = api;
		api.Network.GetChannel("vsroofing").SetMessageHandler<FramePlacementCheck>(OnFramePlacementCheck);
		api.ChatCommands.GetOrCreate("vsroofing").RequiresPrivilege(Privilege.chat).BeginSubCommand("reconfigure")
			.WithDescription("Reconfigure roof blocks in a radius.")
			.RequiresPrivilege(Privilege.chat)
			.WithArgs(new IntArgParser("radius", 20, isMandatoryArg: true))
			.HandleWith(OnReconfigure)
			.EndSubCommand();
	}

	private void OnFramePlacementCheck(IServerPlayer fromPlayer, FramePlacementCheck check)
	{
		if ((object)check.Position != null && !(fromPlayer.Entity.Pos.AsBlockPos.DistanceTo(check.Position) > fromPlayer.WorldData.PickingRange + 3f))
		{
			Block block = serverApi.World.BlockAccessor.GetBlock(check.Position);
			if (!(block is RoofBlock))
			{
				check.ServerBlockId = block.Id;
				serverApi.Network.GetChannel("vsroofing").SendPacket(check, fromPlayer);
				fromPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
				fromPlayer.InventoryManager.OffhandHotbarSlot?.MarkDirty();
			}
		}
	}

	private void Event_PlayerJoin(IServerPlayer byPlayer, ICoreServerAPI api)
	{
		api.Network.GetChannel("vsroofing").SendPacket(Config, byPlayer);
	}

	private TextCommandResult OnReconfigure(TextCommandCallingArgs args)
	{
		int num = (int)args.Parsers[0].GetValue();
		BlockPos asBlockPos = args.Caller.Player.Entity.Pos.AsBlockPos;
		for (int i = -num; i < num; i++)
		{
			for (int j = -num; j < num; j++)
			{
				for (int k = -num; k < num; k++)
				{
					BlockPos position = asBlockPos.AddCopy(i, j, k);
					(serverApi.World.BlockAccessor.GetBlockEntity(position) as IAutoRoofEntity)?.ReconfigureEntity(initialise: true, reconfigureChisel: false);
				}
			}
		}
		return TextCommandResult.Success("Successfully reconfigured roof blocks.");
	}

	public override void StartClientSide(ICoreClientAPI api)
	{
		clientApi = api;
		api.Network.GetChannel("vsroofing").SetMessageHandler<ConfigData>(OnServerConfigReceived).SetMessageHandler<FramePlacementCheck>(OnFramePlacementResult);
		BeamHighlightRenderer = new AutoRoofBeamHighlightRenderer(api);
		api.Event.RegisterRenderer(BeamHighlightRenderer, EnumRenderStage.Opaque, "vsroofing.AutoRoofBeamHighlightRenderer");
	}

	private void OnFramePlacementResult(FramePlacementCheck check)
	{
		IBlockAccessor blockAccessor = clientApi.World.BlockAccessor;
		if (blockAccessor.GetBlock(check.Position) is RoofBlock)
		{
			blockAccessor.SetBlock(check.ServerBlockId, check.Position);
		}
	}

	private void OnServerConfigReceived(ConfigData configFromServer)
	{
		if (configFromServer != null && !clientApi.IsSinglePlayer)
		{
			Config.FallThroughFrames = configFromServer.FallThroughFrames;
			Config.ChiselBlockAlwaysInsulates = configFromServer.ChiselBlockAlwaysInsulates;
		}
	}

	public override void Start(ICoreAPI api)
	{
		api.RegisterCollectibleBehaviorClass("vsroofing.PlaceFrame", typeof(CollectibleBehaviorPlaceFrame));
		api.RegisterCollectibleBehaviorClass("vsroofing.ChiselRoof", typeof(CollectibleBehaviorRoofChisel));
		api.RegisterCollectibleBehaviorClass("vsroofing.Offhand", typeof(CollectibleBehaviorOffhand));
		api.RegisterBlockClass("vsroofing.RoofBlock", typeof(RoofBlock));
		api.RegisterBlockEntityClass("vsroofing.AutoRoofEntity", typeof(AutoRoofEntityChiseled));
		api.RegisterBlockEntityClass("vsroofing.AutoRoofEntityBasic", typeof(AutoRoofEntity));
		api.World.ClassRegistry.RegisterParticlePropertyProvider("vsroofing.AutoRoofBlockBrokenParticleProps", typeof(AutoRoofBlockBrokenParticleProps));
		api.RegisterItemClass("vsroofing.PatchedItemFirewood", typeof(PatchedItemFirewood));
		api.Network.RegisterChannel("vsroofing").RegisterMessageType(typeof(ConfigData)).RegisterMessageType(typeof(FramePlacementCheck));
	}

	public override void Dispose()
	{
		clientApi?.Event.UnregisterRenderer(BeamHighlightRenderer, EnumRenderStage.Opaque);
		BeamHighlightRenderer = null;
		base.Dispose();
	}
}
