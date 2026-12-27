using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace VSRoofing;

public class AutoRoofData : IRotatable
{
	[Flags]
	public enum CornerMatch
	{
		None = 0,
		Outer = 1,
		Inner = 2,
		InnerRidge = 4,
		All = Outer | Inner | InnerRidge
	}

	public BlockEntity Owner;

	private const int BUILD_NUMBER = 1;

	public AutoSlopeCornerType RoofCornerType;

	private static readonly AutoSlopeInfo?[] EmptyRidgeInfo = new AutoSlopeInfo?[4];

	private static readonly (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] EmptyRidgeConnectInfo = new (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[4]
	{
		(null, null),
		(null, null),
		(null, null),
		(null, null)
	};

	public List<string> HiddenBeams = new List<string>();

	private const float BEAM_TARGET_MAX_DISTANCE = 0.35f;

	private const float HIGHLIGHT_SCALE = 1.03f;

	public EaveVariant[]? RidgeRoofInfo;

	public EaveVariant SideEaveVariant;

	public FrameOffhand Offhand;

	private volatile List<AutoRoofMaterialCollection> _materials = new List<AutoRoofMaterialCollection>();

	protected internal MeshData RoofMesh;

	protected internal MeshData FenceConnectMesh;

	protected internal MeshData PlantMesh;

	public Cuboidf[] SelectionBoxes;

	protected Cuboidf[] CollisionBoxes;

	public ITexPositionSource BlockColorTextureSource;

	public bool Locked;

	public bool HardLocked;

	public int SnowCovered;

	private int BuildNumber = -1;

	private bool RidgeShapeResolved;

	public ItemStack Plant;

	private string _frameVariant = "None";

	private string _roofVariant = "None";

	private static readonly string[] ConfigurationAttributes = new string[9] { "Locked", "Info", "Type", "Frame", "Tool", "Offhand", "SideEaveVariant", "Materials", "Plant" };

	private static float[] TILT_LOOKUP = new float[5] { 18.4f, 26.6f, 45f, 0f, 0f };

	private static readonly float[] SOD_SURFACE_HEIGHT_ABOVE_BEAM = new float[5] { 0.12f, 0.135f, 0.23f, 0f, 0f };

	private const float FLAT_FACE_MIN_NORMAL_Y_SQUARED = 0.5f;

	private static readonly float[] FLAT_FACE_LIFT = new float[5] { 0.16f, 0.16f, 0.16f, 0f, 0f };

	private const float FLAT_FACE_DRAPE_MAX_HEIGHT = 0.25f;

	private const float VERTICAL_FACE_SHEAR_FRACTION = 0.5f;

	private static readonly Dictionary<string, float> FENCE_BEAM_OFFSETS = new Dictionary<string, float>
	{
		["wattle"] = 0.05f,
		["fence"] = 0.0625f,
		["rough"] = 0.0625f
	};

	private static readonly float[] ROOF_CONNECT_HEIGHT_OFFSET = new float[5] { 0.1665f, 0.25f, 0.5f, 1f, 1.5015f };

	private static readonly float[] RIDGE_ROOF_CONNECT_HEIGHT_OFFSET = new float[5] { 0.8333f, 0.75f, 0.5f, 1f, 1.5015f };

	private static readonly (float DEPTH, float HEIGHT)[,] COL_DEPTH_HEIGHT_OFFSET = new (float, float)[5, 3]
	{
		{
			(0f, 0f),
			(0f, 1f / 3f),
			(0f, 2f / 3f)
		},
		{
			(0f, 0f),
			(0f, 0f),
			(0f, 0.5f)
		},
		{
			(0f, 0f),
			(0f, 0f),
			(0f, 0f)
		},
		{
			(0f, 0f),
			(0f, 0f),
			(0.5f, 0f)
		},
		{
			(0f, 0f),
			(1f / 3f, 0f),
			(2f / 3f, 0f)
		}
	};

	private static readonly int[,] HEIGHT_DEPTH_OFFSET = new int[2, 3]
	{
		{ 0, 1, 2 },
		{ 0, 0, 1 }
	};

	public AutoRoofType RoofType { get; protected set; }

	public AutoSlopeInfo Info { get; protected set; } = new AutoSlopeInfo
	{
		Slope = 3,
		Placement = AutoSlopePlacement.Middle
	};

	public AutoSlopeCornerInfo? CornerInfo { get; protected set; }

	public (AutoSlopeCornerInfo? cw, AutoSlopeCornerInfo? ccw)? RidgeCornerInfo { get; protected set; }

	public AutoSlopeInfo?[] RidgeInfo { get; protected set; } = EmptyRidgeInfo;

	public (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] RidgeConnectInfo { get; protected set; } = EmptyRidgeConnectInfo;

	public AutoRoofInfo RoofInfo { get; protected set; } = new AutoRoofInfo
	{
		LeftBeam = true,
		RightBeam = true,
		TopBeam = false,
		BottomBeam = true
	};

	public Item Frame => FrameStack?.Item;

	public ItemStack FrameStack
	{
		get
		{
			return field;
		}
		set
		{
			field = value;
			UpdateFrameVariant();
		}
	}

	public List<AutoRoofMaterialCollection> Materials => _materials.ToList();

	internal IReadOnlyList<AutoRoofMaterialCollection> MaterialsReadOnly => _materials;

	public int LightAbsorption
	{
		get
		{
			int val = ((Owner is BlockEntityChisel blockEntityChisel && blockEntityChisel.VoxelCuboids.Count > 0) ? blockEntityChisel.GetLightAbsorption() : 0);
			AutoRoofVariant value;
			return Math.Max(RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out value) ? value.LightAbsorption : 0, val);
		}
	}

	public bool BuildingMode
	{
		get
		{
			ItemStack itemStack = ((Owner.Api.World as IClientWorldAccessor)?.Player?.InventoryManager?.ActiveHotbarSlot)?.Itemstack;
			ItemStack itemStack2 = ((Owner.Api.World as IClientWorldAccessor)?.Player?.InventoryManager?.OffhandHotbarSlot)?.Itemstack;
			if (Owner.Api.Side == EnumAppSide.Client && itemStack != null && itemStack.Item != null && itemStack2 != null)
			{
				foreach (var (_, autoRoofFrame2) in RoofBlock.Frames)
				{
					AssetLocation[] code = autoRoofFrame2.Material.Code;
					for (int i = 0; i < code.Length; i++)
					{
						if (!WildcardUtil.Match(code[i], itemStack.Item.Code))
						{
							continue;
						}
						EnumTool? tool = autoRoofFrame2.Offhand.Tool;
						if (tool.HasValue)
						{
							return autoRoofFrame2.Offhand.Tool == itemStack2.Collectible?.Tool;
						}
						if (autoRoofFrame2.Offhand.Material == null)
						{
							continue;
						}
						AssetLocation[] code2 = autoRoofFrame2.Offhand.Material.Code;
						foreach (AssetLocation needle in code2)
						{
							if (itemStack2.Collectible != null && WildcardUtil.Match(needle, itemStack2.Collectible.Code))
							{
								return true;
							}
						}
					}
				}
			}
			return false;
		}
	}

	public string FrameVariant => _frameVariant;

	public string RoofVariant => _roofVariant;

	private bool HasEaveInnerCorner
	{
		get
		{
			if (RoofCornerType == AutoSlopeCornerType.Inner)
			{
				AutoSlopeCornerInfo? cornerInfo = CornerInfo;
				if (!cornerInfo.HasValue)
				{
					return false;
				}
				return cornerInfo.GetValueOrDefault().SourceRoofType == AutoRoofType.Eave;
			}
			return false;
		}
	}

	public bool IsFilled
	{
		get
		{
			if (MaterialsReadOnly.Count <= 0)
			{
				if (Owner is BlockEntityChisel blockEntityChisel)
				{
					return blockEntityChisel.VoxelCuboids.Count > 0;
				}
				return false;
			}
			return true;
		}
	}

	public void AddMaterial(AutoRoofMaterialCollection material)
	{
		List<AutoRoofMaterialCollection> materials = new List<AutoRoofMaterialCollection>(_materials) { material };
		_materials = materials;
		UpdateRoofVariant();
	}

	public void RemoveMaterial()
	{
		List<AutoRoofMaterialCollection> materials = _materials;
		if (materials.Count != 0)
		{
			List<AutoRoofMaterialCollection> list = new List<AutoRoofMaterialCollection>(materials);
			list.RemoveAt(list.Count - 1);
			_materials = list;
			UpdateRoofVariant();
		}
	}

	public void ClearMaterials()
	{
		_materials = new List<AutoRoofMaterialCollection>();
		UpdateRoofVariant();
	}

	public void SetMaterials(List<AutoRoofMaterialCollection> materials)
	{
		_materials = new List<AutoRoofMaterialCollection>(materials);
		UpdateRoofVariant();
	}

	public void OnBlockPlaced(ItemStack byItemStack = null)
	{
		if (byItemStack?.Item == null)
		{
			return;
		}
		ToolModePage asInt = (ToolModePage)byItemStack.Attributes.GetAsInt("vsroofing.page");
		RoofType = (AutoRoofType)byItemStack.Attributes.GetAsInt("vsroofing.roofType");
		RoofInfo = default;
		SideEaveVariant = EaveVariant.None;
		switch (asInt)
		{
		case ToolModePage.Standard:
			if (RoofType == AutoRoofType.Ridge)
			{
				RidgeRoofInfo = new EaveVariant[4];
			}
			else
			{
				SideEaveVariant = (EaveVariant)byItemStack.Attributes.GetAsInt("vsroofing.eaveVariant");
			}
			break;
		case ToolModePage.AdvancedFull:
			Locked = true;
			Info = new AutoSlopeInfo
			{
				Slope = byItemStack.Attributes.GetInt("vsroofing.slope", 3),
				Placement = (AutoSlopePlacement)byItemStack.Attributes.GetInt("vsroofing.placement", 1)
			};
			SideEaveVariant = (EaveVariant)byItemStack.Attributes.GetAsInt("vsroofing.eaveVariant");
			break;
		case ToolModePage.AdvancedSlopes:
			Locked = true;
			if (RoofType == AutoRoofType.Eave)
			{
				Info = new AutoSlopeInfo
				{
					Slope = byItemStack.Attributes.GetInt("vsroofing.slope", 3),
					Placement = ((byItemStack.Attributes.GetInt("vsroofing.slope", 3) == 3) ? AutoSlopePlacement.Middle : AutoSlopePlacement.Upper)
				};
				SideEaveVariant = (EaveVariant)byItemStack.Attributes.GetAsInt("vsroofing.eaveVariant");
			}
			else if (RoofType == AutoRoofType.Ridge)
			{
				Info = new AutoSlopeInfo
				{
					Slope = byItemStack.Attributes.GetInt("vsroofing.slope", 3),
					Placement = ((byItemStack.Attributes.GetInt("vsroofing.slope", 3) == 3) ? AutoSlopePlacement.Middle : AutoSlopePlacement.Lower)
				};
				RidgeRoofInfo = new EaveVariant[4];
			}
			break;
		}
		ItemStack itemstack = byItemStack.TempAttributes.GetItemstack("offhand");
		int asInt2 = byItemStack.TempAttributes.GetAsInt("tool", -1);
		EnumTool? tool = ((asInt2 >= 0) ? new EnumTool?((EnumTool)asInt2) : ((EnumTool?)null));
		Offhand = new FrameOffhand
		{
			Collectible = itemstack,
			Tool = tool
		};
		FrameStack = new ItemStack(byItemStack.Item, byItemStack.StackSize);
		ReconfigureEntity(initialise: true);
	}

	public void OnPlacementBySchematic()
	{
		UpdateRoofVariant();
	}

	public void OnTransformed(IWorldAccessor worldAccessor, ITreeAttribute tree, int degreeRotation, Dictionary<int, AssetLocation> oldBlockIdMapping, Dictionary<int, AssetLocation> oldItemIdMapping, EnumAxis? flipAxis)
	{
		if (!flipAxis.HasValue)
		{
			RotateCornerInfo(tree, degreeRotation);
			if (tree.GetAsInt("Type") == 2)
			{
				RotateRidgeInfo(tree, degreeRotation);
			}
			RotateHiddenBeams(tree, degreeRotation);
		}
	}

	private static void RotateCornerInfo(ITreeAttribute tree, int angle)
	{
		byte[] bytes = tree.GetBytes("CornerInfo");
		if (bytes == null)
		{
			return;
		}
		switch ((AutoSlopeCornerType)tree.GetInt("CornerType"))
		{
		case AutoSlopeCornerType.Outer:
		case AutoSlopeCornerType.Inner:
		{
			AutoSlopeCornerInfo data = SerializerUtil.Deserialize<AutoSlopeCornerInfo>(bytes);
			data.Direction = RotateDirection(data.Direction, angle);
			tree.SetBytes("CornerInfo", SerializerUtil.Serialize(data));
			break;
		}
		case AutoSlopeCornerType.InnerRidge:
		{
			Dictionary<string, AutoSlopeCornerInfo> dictionary = SerializerUtil.Deserialize<Dictionary<string, AutoSlopeCornerInfo>>(bytes);
			foreach (string item in new List<string>(dictionary.Keys))
			{
				AutoSlopeCornerInfo value = dictionary[item];
				value.Direction = RotateDirection(value.Direction, angle);
				dictionary[item] = value;
			}
			tree.SetBytes("CornerInfo", SerializerUtil.Serialize(dictionary));
			break;
		}
		}
	}

	private static void RotateRidgeInfo(ITreeAttribute tree, int angle)
	{
		byte[] bytes = tree.GetBytes("RidgeInfo");
		if (bytes != null)
		{
			Dictionary<string, AutoSlopeInfo> dictionary = SerializerUtil.Deserialize<Dictionary<string, AutoSlopeInfo>>(bytes);
			Dictionary<string, AutoSlopeInfo> dictionary2 = new Dictionary<string, AutoSlopeInfo>();
			foreach (var (direction, value) in dictionary)
			{
				dictionary2[RotateDirection(direction, angle)] = value;
			}
			tree.SetBytes("RidgeInfo", SerializerUtil.Serialize(dictionary2));
		}
		byte[] bytes2 = tree.GetBytes("RidgeConnectInfo");
		if (bytes2 != null)
		{
			(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] array = SerializerUtil.Deserialize<(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[]>(bytes2);
			(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] array2 = new (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				int index = RoofBlock.RotateHorizontalFacing(BlockFacing.ALLFACES[i], angle).Index;
				array2[index] = (RotateCorner(array[i].Item1, angle), RotateCorner(array[i].Item2, angle));
			}
			tree.SetBytes("RidgeConnectInfo", SerializerUtil.Serialize(array2));
		}
		byte[] bytes3 = tree.GetBytes("RidgeRoofInfo");
		if (bytes3 != null)
		{
			EaveVariant[] array3 = SerializerUtil.Deserialize<EaveVariant[]>(bytes3);
			EaveVariant[] array4 = new EaveVariant[array3.Length];
			for (int j = 0; j < array3.Length; j++)
			{
				int index2 = RoofBlock.RotateHorizontalFacing(BlockFacing.ALLFACES[j], angle).Index;
				array4[index2] = array3[j];
			}
			tree.SetBytes("RidgeRoofInfo", SerializerUtil.Serialize(array4));
		}
	}

	private static void RotateHiddenBeams(ITreeAttribute tree, int angle)
	{
		string text = tree.GetString("HiddenBeams");
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		int num = GameMath.Mod(angle / 90, 4);
		string[] array = text.Split(';');
		for (int i = 0; i < array.Length; i++)
		{
			Beam beam = Beam.FromKey(array[i]);
			for (int j = 0; j < num; j++)
			{
				beam.Start = QuarterTurnAboutCenter(beam.Start);
				beam.End = QuarterTurnAboutCenter(beam.End);
			}
			array[i] = beam.Key();
		}
		tree.SetString("HiddenBeams", string.Join(";", array));
	}

	private static Vec3f QuarterTurnAboutCenter(Vec3f point)
	{
		return new Vec3f(1f - point.Z, point.Y, point.X);
	}

	private static AutoSlopeCornerInfo? RotateCorner(AutoSlopeCornerInfo? cornerInfo, int angle)
	{
		if (!cornerInfo.HasValue)
		{
			return null;
		}
		AutoSlopeCornerInfo value = cornerInfo.Value;
		value.Direction = RotateDirection(value.Direction, angle);
		return value;
	}

	private static string RotateDirection(string direction, int angle)
	{
		if (direction == null)
		{
			return null;
		}
		return RoofBlock.RotateHorizontalFacing(BlockFacing.FromCode(direction), angle).Code;
	}

	private void ReconfigureAfterLoad()
	{
		if (Owner?.Api != null && Owner.Api.World.BlockAccessor.GetBlockEntity(Owner.Pos) == Owner)
		{
			ReconfigureEntity(initialise: true);
		}
	}

	public void Initialize()
	{
		bool flag = RoofType == AutoRoofType.Ridge && !RidgeShapeResolved;
		if ((BuildNumber >= 0 && BuildNumber != 1) | flag)
		{
			Owner.Api?.Event.RegisterCallback((float _) =>
			{
				ReconfigureAfterLoad();
			}, 0);
		}
		GenerateCollisionBoxes();
		GenerateSelectionBoxes();
		if (Frame != null)
		{
			ICoreAPI api = Owner.Api;
			if (api != null && api.Side == EnumAppSide.Client)
			{
				LoadTexturesIntoAtlas();
			}
		}
	}

	public void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
	{
		Locked = tree.GetAsBool("Locked");
		HardLocked = tree.GetAsBool("HardLocked");
		Info = SerializerUtil.Deserialize<AutoSlopeInfo>(tree.GetBytes("Info"));
		RoofType = (AutoRoofType)tree.GetAsInt("Type");
		RidgeInfo = EmptyRidgeInfo;
		RidgeConnectInfo = EmptyRidgeConnectInfo;
		if (RoofType == AutoRoofType.Ridge)
		{
			RidgeInfo = new AutoSlopeInfo?[4];
			RidgeConnectInfo = new (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[4]
			{
				(null, null),
				(null, null),
				(null, null),
				(null, null)
			};
			RidgeRoofInfo = new EaveVariant[4];
			RidgeShapeResolved = tree.GetBool("RidgeShapeResolved");
			byte[] bytes = tree.GetBytes("RidgeInfo");
			if (bytes != null)
			{
				Dictionary<string, AutoSlopeInfo> dictionary = SerializerUtil.Deserialize<Dictionary<string, AutoSlopeInfo>>(bytes);
				foreach (string key in dictionary.Keys)
				{
					RidgeInfo[BlockFacing.FromCode(key).Index] = dictionary[key];
				}
			}
			byte[] bytes2 = tree.GetBytes("RidgeConnectInfo");
			if (bytes2 != null)
			{
				RidgeConnectInfo = SerializerUtil.Deserialize<(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[]>(bytes2);
			}
			byte[] bytes3 = tree.GetBytes("RidgeRoofInfo");
			if (bytes3 != null)
			{
				RidgeRoofInfo = SerializerUtil.Deserialize<EaveVariant[]>(bytes3);
			}
		}
		RoofCornerType = (AutoSlopeCornerType)tree.GetInt("CornerType");
		CornerInfo = null;
		RidgeCornerInfo = null;
		if (RoofCornerType != AutoSlopeCornerType.None)
		{
			switch (RoofCornerType)
			{
			case AutoSlopeCornerType.Outer:
			case AutoSlopeCornerType.Inner:
				CornerInfo = SerializerUtil.Deserialize<AutoSlopeCornerInfo>(tree.GetBytes("CornerInfo"));
				break;
			case AutoSlopeCornerType.InnerRidge:
			{
				AutoSlopeCornerInfo? item = null;
				AutoSlopeCornerInfo? item2 = null;
				Dictionary<string, AutoSlopeCornerInfo> dictionary2 = SerializerUtil.Deserialize<Dictionary<string, AutoSlopeCornerInfo>>(tree.GetBytes("CornerInfo"));
				if (dictionary2.ContainsKey("cw"))
				{
					item = dictionary2["cw"];
				}
				if (dictionary2.ContainsKey("ccw"))
				{
					item2 = dictionary2["ccw"];
				}
				RidgeCornerInfo = (item, item2);
				break;
			}
			}
		}
		ItemStack itemStack = tree.GetItemstack("Offhand");
		itemStack?.ResolveBlockOrItem(worldAccessForResolve);
		int asInt = tree.GetAsInt("Tool", -1);
		EnumTool? tool = ((asInt >= 0) ? new EnumTool?((EnumTool)asInt) : ((EnumTool?)null));
		if ((itemStack?.Collectible?.Tool).HasValue)
		{
			tool = itemStack.Collectible.Tool;
			itemStack = null;
		}
		Offhand = new FrameOffhand
		{
			Collectible = itemStack,
			Tool = tool
		};
		int asInt2 = tree.GetAsInt("Frame", -1);
		if (asInt2 >= 0)
		{
			FrameStack = new ItemStack(asInt2, EnumItemClass.Item, 1, new TreeAttribute(), worldAccessForResolve);
			if (!FrameStack.ResolveBlockOrItem(worldAccessForResolve) || FrameStack.Collectible.IsMissing)
			{
				Owner.Api?.ModLoader.GetModSystem<VSRoofingModSystem>().Mod.Logger.Error("Failed to resolve roof frame. Using fallback frame so you don't lose your roof.");
				FrameStack = new ItemStack(worldAccessForResolve.GetItem(new AssetLocation("game:plank-veryaged")));
				FrameStack.ResolveBlockOrItem(worldAccessForResolve);
			}
		}
		else
		{
			Owner.Api?.ModLoader.GetModSystem<VSRoofingModSystem>().Mod.Logger.Error("Fatal error - No Frame");
		}
		byte[] bytes4 = tree.GetBytes("RoofInfo");
		if (bytes4 != null)
		{
			RoofInfo = SerializerUtil.Deserialize<AutoRoofInfo>(bytes4);
		}
		string text = tree.GetString("HiddenBeams");
		HiddenBeams = (string.IsNullOrEmpty(text) ? new List<string>() : new List<string>(text.Split(';')));
		SideEaveVariant = (EaveVariant)tree.GetAsInt("SideEaveVariant");
		byte[] bytes5 = tree.GetBytes("Materials");
		if (bytes5 != null && bytes5.Length != 0)
		{
			bool flag = false;
			List<AutoRoofMaterialCollection> list = SerializerUtil.Deserialize<List<AutoRoofMaterialCollection>>(bytes5);
			foreach (AutoRoofMaterialCollection item3 in list)
			{
				if (!item3.Primary.ResolveBlockOrItem(worldAccessForResolve) || item3.Primary.Collectible.IsMissing)
				{
					flag = true;
					break;
				}
				item3.Primary = RoofBlock.ResolveMaterials(worldAccessForResolve, item3.Primary);
				if (item3.Additional != null)
				{
					for (int i = 0; i < item3.Additional.Count; i++)
					{
						ItemStack itemStack2 = item3.Additional[i];
						if (!itemStack2.ResolveBlockOrItem(worldAccessForResolve) || item3.Primary.Collectible.IsMissing)
						{
							flag = true;
							break;
						}
						item3.Additional[i] = RoofBlock.ResolveMaterials(worldAccessForResolve, itemStack2);
					}
				}
				ItemStack offhandCollectible = item3.OffhandCollectible;
				if (offhandCollectible != null && !offhandCollectible.ResolveBlockOrItem(worldAccessForResolve))
				{
					item3.OffhandCollectible = null;
				}
			}
			if (flag)
			{
				Owner.Api?.ModLoader.GetModSystem<VSRoofingModSystem>().Mod.Logger.Error("Failed to resolve roof material(s). Clearing roof materials.");
				ClearMaterials();
			}
			else
			{
				if (RoofBlock.RoofVariant(list) == "None" && RoofBlock.RoofVariant(list, relaxed: true) != "None")
				{
					RoofBlock.ResolveOffhandTools(list);
				}
				SetMaterials(list);
			}
		}
		else
		{
			ClearMaterials();
		}
		SnowCovered = tree.GetAsInt("SnowCovered");
		BuildNumber = tree.GetAsInt("BuildNumber");
		Plant = tree.GetItemstack("Plant");
		Plant?.ResolveBlockOrItem(worldAccessForResolve);
		if (Owner.Block is RoofBlock && Owner.Block.Variant.ContainsKey("side"))
		{
			GenerateCollisionBoxes();
			GenerateSelectionBoxes();
			ICoreAPI api = Owner.Api;
			if (api != null && api.Side == EnumAppSide.Client)
			{
				ClearMeshData();
				LoadTexturesIntoAtlas();
			}
		}
		else
		{
			Owner.Api?.ModLoader.GetModSystem<VSRoofingModSystem>().Mod.Logger.Error($"From tree attributes of Roof BE with invalid block: {Owner.Block.Code}... WTF VS");
		}
	}

	public void ToTreeAttributes(ITreeAttribute tree)
	{
		if (HardLocked)
		{
			tree.SetBool("HardLocked", value: true);
		}
		tree.SetBool("Locked", Locked);
		tree.SetBytes("Info", SerializerUtil.Serialize(Info));
		if (RoofType != AutoRoofType.Standard)
		{
			tree.SetInt("Type", (int)RoofType);
			if (RoofType == AutoRoofType.Ridge)
			{
				Dictionary<string, AutoSlopeInfo> dictionary = new Dictionary<string, AutoSlopeInfo>();
				for (int i = 0; i < 4; i++)
				{
					if (RidgeInfo[i].HasValue)
					{
						dictionary[BlockFacing.ALLFACES[i].Code] = RidgeInfo[i].Value;
					}
				}
				tree.SetBytes("RidgeInfo", SerializerUtil.Serialize(dictionary));
				tree.SetBytes("RidgeConnectInfo", SerializerUtil.Serialize(RidgeConnectInfo));
				tree.SetBytes("RidgeRoofInfo", SerializerUtil.Serialize(RidgeRoofInfo));
				tree.SetBool("RidgeShapeResolved", value: true);
			}
		}
		if (RoofCornerType != AutoSlopeCornerType.None)
		{
			tree.SetInt("CornerType", (int)RoofCornerType);
			switch (RoofCornerType)
			{
			case AutoSlopeCornerType.Outer:
			case AutoSlopeCornerType.Inner:
				tree.SetBytes("CornerInfo", SerializerUtil.Serialize(CornerInfo));
				break;
			case AutoSlopeCornerType.InnerRidge:
			{
				Dictionary<string, AutoSlopeCornerInfo> dictionary2 = new Dictionary<string, AutoSlopeCornerInfo>();
				(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)? ridgeCornerInfo = RidgeCornerInfo;
				if (ridgeCornerInfo.HasValue && ridgeCornerInfo.GetValueOrDefault().Item1.HasValue)
				{
					dictionary2["cw"] = (RidgeCornerInfo?.cw).Value;
				}
				ridgeCornerInfo = RidgeCornerInfo;
				if (ridgeCornerInfo.HasValue && ridgeCornerInfo.GetValueOrDefault().Item2.HasValue)
				{
					dictionary2["ccw"] = (RidgeCornerInfo?.ccw).Value;
				}
				tree.SetBytes("CornerInfo", SerializerUtil.Serialize(dictionary2));
				break;
			}
			}
		}
		tree.SetInt("Frame", FrameStack.Id);
		EnumTool? tool = Offhand.Tool;
		if (tool.HasValue)
		{
			tree.SetInt("Tool", (int)Offhand.Tool.Value);
		}
		if (Offhand.Collectible != null)
		{
			tree.SetItemstack("Offhand", Offhand.Collectible);
		}
		tree.SetInt("SideEaveVariant", (int)SideEaveVariant);
		tree.SetBytes("RoofInfo", SerializerUtil.Serialize(RoofInfo));
		if (HiddenBeams.Count > 0)
		{
			tree.SetString("HiddenBeams", string.Join(";", HiddenBeams));
		}
		IReadOnlyList<AutoRoofMaterialCollection> materialsReadOnly = MaterialsReadOnly;
		if (materialsReadOnly.Count > 0)
		{
			tree.SetBytes("Materials", SerializerUtil.Serialize(materialsReadOnly.ToList()));
		}
		tree.SetInt("SnowCovered", SnowCovered);
		tree.SetInt("BuildNumber", 1);
		if (Plant != null)
		{
			tree.SetItemstack("Plant", Plant);
		}
	}

	public void ToPickBlockAttributes(ITreeAttribute tree)
	{
		TreeAttribute treeAttribute = new TreeAttribute();
		tree.SetBool("PickBlock", value: true);
		ToTreeAttributes(treeAttribute);
		string[] configurationAttributes = ConfigurationAttributes;
		foreach (string key in configurationAttributes)
		{
			if (treeAttribute.HasAttribute(key))
			{
				tree[key] = treeAttribute[key];
			}
		}
	}

	public void StoreCollectibleMappings(Dictionary<int, AssetLocation> blockIdMapping, Dictionary<int, AssetLocation> itemIdMapping)
	{
		itemIdMapping[FrameStack.Id] = FrameStack.Item.Code;
		ItemStack collectible = Offhand.Collectible;
		if (collectible != null && collectible.Class == EnumItemClass.Item)
		{
			itemIdMapping[Offhand.Collectible.Id] = Offhand.Collectible.Item.Code;
		}
		else
		{
			ItemStack collectible2 = Offhand.Collectible;
			if (collectible2 != null && collectible2.Class == EnumItemClass.Block)
			{
				blockIdMapping[Offhand.Collectible.Id] = Offhand.Collectible.Block.Code;
			}
		}
		foreach (AutoRoofMaterialCollection material in Materials)
		{
			if (material.Primary.Class == EnumItemClass.Item)
			{
				itemIdMapping[material.Primary.Item.Id] = material.Primary.Item.Code;
			}
			else
			{
				blockIdMapping[material.Primary.Block.BlockId] = material.Primary.Block.Code;
			}
			if (material.Additional == null)
			{
				continue;
			}
			foreach (ItemStack item in material.Additional)
			{
				if (item.Class == EnumItemClass.Item)
				{
					itemIdMapping[item.Item.Id] = item.Item.Code;
				}
				else
				{
					blockIdMapping[item.Block.BlockId] = item.Block.Code;
				}
			}
		}
		if (Plant != null)
		{
			blockIdMapping[Plant.Id] = Plant.Block.Code;
		}
	}

	public void LoadCollectibleMappings(IWorldAccessor worldForNewMappings, Dictionary<int, AssetLocation> oldBlockIdMapping, Dictionary<int, AssetLocation> oldItemIdMapping)
	{
		if (!FrameStack.FixMapping(oldBlockIdMapping, oldItemIdMapping, worldForNewMappings))
		{
			Owner.Api?.ModLoader.GetModSystem<VSRoofingModSystem>().Mod.Logger.Error($"Failed to resolve frame item id {FrameStack.Id}, falling back to stick so it isn't broken.");
			FrameStack = new ItemStack(worldForNewMappings.GetItem(new AssetLocation("game:stick")));
		}
		Offhand.Collectible?.FixMapping(oldBlockIdMapping, oldItemIdMapping, worldForNewMappings);
		foreach (AutoRoofMaterialCollection material in Materials)
		{
			bool flag = false;
			if (!material.Primary.FixMapping(oldBlockIdMapping, oldItemIdMapping, worldForNewMappings))
			{
				flag = true;
			}
			if (material.Additional != null)
			{
				foreach (ItemStack item in material.Additional)
				{
					if (!item.FixMapping(oldBlockIdMapping, oldItemIdMapping, worldForNewMappings))
					{
						flag = true;
						break;
					}
				}
			}
			if (flag)
			{
				Owner.Api?.ModLoader.GetModSystem<VSRoofingModSystem>().Mod.Logger.Error("Failed to resolve roof material(s). Clearing roof materials.");
				ClearMaterials();
				break;
			}
		}
		Plant?.FixMapping(oldBlockIdMapping, oldItemIdMapping, worldForNewMappings);
	}

	public bool ReconfigureEntity(bool initialise = false, bool reconfigureChisel = true)
	{
		if (!(Owner.Block is RoofBlock) || !Owner.Block.Variant.ContainsKey("side") || HardLocked)
		{
			return false;
		}
		bool flag = false;
		AutoSlopeInfo info = Info;
		AutoSlopeCornerType roofCornerType = RoofCornerType;
		AutoSlopeCornerInfo? cornerInfo = CornerInfo;
		(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)? ridgeCornerInfo = RidgeCornerInfo;
		AutoSlopeInfo?[] ridgeInfo = RidgeInfo;
		(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] ridgeConnectInfo = RidgeConnectInfo;
		switch (RoofType)
		{
		default:
		{
			(AutoSlopeInfo, AutoSlopeCornerType, (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)) tuple3 = AutoRoofSlopeResolver.ResolveStandardSlope(BuildStandardContext());
			(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?) item = tuple3.Item3;
			(Info, RoofCornerType, _) = tuple3;
			var (autoSlopeCornerInfo, item2) = item;
			switch (RoofCornerType)
			{
			default:
				CornerInfo = null;
				RidgeCornerInfo = null;
				break;
			case AutoSlopeCornerType.Outer:
			case AutoSlopeCornerType.Inner:
				CornerInfo = autoSlopeCornerInfo;
				break;
			case AutoSlopeCornerType.InnerRidge:
				RidgeCornerInfo = (autoSlopeCornerInfo, item2);
				break;
			}
			break;
		}
		case AutoRoofType.Eave:
			(Info, RoofCornerType, CornerInfo) = AutoRoofSlopeResolver.ResolveEaveSlope(BuildEaveContext());
			break;
		case AutoRoofType.Ridge:
			(RidgeInfo, RidgeConnectInfo) = AutoRoofSlopeResolver.ResolveRidgeSlope(BuildRidgeContext());
			break;
		}
		if (Locked)
		{
			Info = info;
			RidgeInfo = LockRidgeInfo(RidgeInfo);
			for (int i = 0; i < 4; i++)
			{
				AutoSlopeCornerInfo? item3 = RidgeConnectInfo[i].Item1;
				if (item3.HasValue)
				{
					RidgeConnectInfo[i].Item1 = new AutoSlopeCornerInfo
					{
						Slope = LockedRidgeSlope().Slope,
						Placement = LockedRidgeSlope().Placement,
						Direction = RidgeConnectInfo[i].Item1?.Direction,
						SideEaveVariant = (RidgeConnectInfo[i].Item1?.SideEaveVariant ?? EaveVariant.None)
					};
				}
				item3 = RidgeConnectInfo[i].Item2;
				if (item3.HasValue)
				{
					RidgeConnectInfo[i].Item2 = new AutoSlopeCornerInfo
					{
						Slope = LockedRidgeSlope().Slope,
						Placement = LockedRidgeSlope().Placement,
						Direction = RidgeConnectInfo[i].Item2?.Direction,
						SideEaveVariant = (RidgeConnectInfo[i].Item2?.SideEaveVariant ?? EaveVariant.None)
					};
				}
			}
		}
		bool flag2 = RoofCornerType != roofCornerType;
		if (!flag2)
		{
			int num;
			int num2;
			(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)? ridgeCornerInfo2;
			switch (RoofCornerType)
			{
			case AutoSlopeCornerType.Outer:
			case AutoSlopeCornerType.Inner:
				flag2 = (!CornerInfo.HasValue && cornerInfo.HasValue) || (CornerInfo.HasValue && !cornerInfo.HasValue) || (CornerInfo.HasValue && cornerInfo.HasValue && !CornerInfo.Equals(cornerInfo));
				break;
			case AutoSlopeCornerType.InnerRidge:
				{
					ridgeCornerInfo2 = RidgeCornerInfo;
					if ((ridgeCornerInfo2.HasValue && ridgeCornerInfo2.GetValueOrDefault().Item1.HasValue) || !ridgeCornerInfo.HasValue || !ridgeCornerInfo.GetValueOrDefault().Item1.HasValue)
					{
						ridgeCornerInfo2 = RidgeCornerInfo;
						if (!ridgeCornerInfo2.HasValue || !ridgeCornerInfo2.GetValueOrDefault().Item1.HasValue || (ridgeCornerInfo.HasValue && ridgeCornerInfo.GetValueOrDefault().Item1.HasValue))
						{
							ridgeCornerInfo2 = RidgeCornerInfo;
							if (ridgeCornerInfo2.HasValue && ridgeCornerInfo2.GetValueOrDefault().Item1.HasValue && ridgeCornerInfo.HasValue && ridgeCornerInfo.GetValueOrDefault().Item1.HasValue)
							{
								ridgeCornerInfo2 = RidgeCornerInfo;
								num = ((ridgeCornerInfo2.HasValue && !ridgeCornerInfo2.GetValueOrDefault().Item1.Equals(ridgeCornerInfo?.Item1)) ? 1 : 0);
							}
							else
							{
								num = 0;
							}
							goto IL_0543;
						}
					}
					num = 1;
					goto IL_0543;
				}
				IL_06a0:
				flag2 = (byte)num2 != 0;
				break;
				IL_0543:
				flag2 = (byte)num != 0;
				if (flag2)
				{
					break;
				}
				ridgeCornerInfo2 = RidgeCornerInfo;
				if ((ridgeCornerInfo2.HasValue && ridgeCornerInfo2.GetValueOrDefault().Item2.HasValue) || !ridgeCornerInfo.HasValue || !ridgeCornerInfo.GetValueOrDefault().Item2.HasValue)
				{
					ridgeCornerInfo2 = RidgeCornerInfo;
					if (!ridgeCornerInfo2.HasValue || !ridgeCornerInfo2.GetValueOrDefault().Item2.HasValue || (ridgeCornerInfo.HasValue && ridgeCornerInfo.GetValueOrDefault().Item2.HasValue))
					{
						ridgeCornerInfo2 = RidgeCornerInfo;
						if (ridgeCornerInfo2.HasValue && ridgeCornerInfo2.GetValueOrDefault().Item2.HasValue && ridgeCornerInfo.HasValue && ridgeCornerInfo.GetValueOrDefault().Item2.HasValue)
						{
							ridgeCornerInfo2 = RidgeCornerInfo;
							num2 = ((ridgeCornerInfo2.HasValue && !ridgeCornerInfo2.GetValueOrDefault().Item2.Equals(ridgeCornerInfo?.Item2)) ? 1 : 0);
						}
						else
						{
							num2 = 0;
						}
						goto IL_06a0;
					}
				}
				num2 = 1;
				goto IL_06a0;
			}
		}
		bool flag3 = false;
		if (RoofType == AutoRoofType.Ridge)
		{
			for (int j = 0; j < 4; j++)
			{
				flag3 = (!RidgeInfo[j].HasValue && ridgeInfo[j].HasValue) || (RidgeInfo[j].HasValue && !ridgeInfo[j].HasValue) || (RidgeInfo[j].HasValue && ridgeInfo[j].HasValue && !RidgeInfo[j].Equals(ridgeInfo[j]));
				if (flag3)
				{
					break;
				}
			}
		}
		if ((initialise || !info.Equals(Info)) | flag2 | flag3)
		{
			UpdateNeighbourEntities();
			flag = true;
			if (reconfigureChisel && Owner is AutoRoofEntityChiseled autoRoofEntityChiseled && autoRoofEntityChiseled.VoxelCuboids.Count > 0)
			{
				autoRoofEntityChiseled.ReconfigureChisel();
			}
		}
		AutoRoofInfo roofInfo = RoofInfo;
		RoofInfo = CalculateRoofInfo();
		if (RoofType == AutoRoofType.Ridge)
		{
			EaveVariant[]? ridgeRoofInfo = RidgeRoofInfo;
			RidgeRoofInfo = CalculateRidgeRoofInfo();
			if (!SameRidgeRoofInfo(ridgeRoofInfo, RidgeRoofInfo))
			{
				flag = true;
			}
			flag |= !SameRidgeConnectInfo(ridgeConnectInfo, RidgeConnectInfo);
		}
		flag |= !roofInfo.Equals(RoofInfo);
		flag |= CheckSlopeSupport();
		if (flag)
		{
			GenerateCollisionBoxes();
			GenerateSelectionBoxes();
			ICoreAPI api = Owner.Api;
			if (api != null && api.Side == EnumAppSide.Client)
			{
				ClearMeshData();
			}
			Owner.MarkDirty(redrawOnClient: true);
		}
		return flag;
	}

	private static bool SameRidgeConnectInfo((AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] a, (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] b)
	{
		if (a == null || b == null)
		{
			if (a == null)
			{
				return b == null;
			}
			return false;
		}
		if (a.Length != b.Length)
		{
			return false;
		}
		for (int i = 0; i < a.Length; i++)
		{
			if (!a[i].Equals(b[i]))
			{
				return false;
			}
		}
		return true;
	}

	private static bool SameRidgeRoofInfo(EaveVariant[] a, EaveVariant[] b)
	{
		if (a == null || b == null)
		{
			if (a == null)
			{
				return b == null;
			}
			return false;
		}
		if (a.Length != b.Length)
		{
			return false;
		}
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i] != b[i])
			{
				return false;
			}
		}
		return true;
	}

	private void UpdateNeighbourEntities()
	{
		switch (RoofType)
		{
		case AutoRoofType.Standard:
		{
			for (int k = 0; k < 6; k++)
			{
				BlockPos position4 = Owner.Pos.AddCopy(BlockFacing.ALLFACES[k]);
				(Owner.Api?.World.BlockAccessor.GetBlockEntity(position4) as IAutoRoofEntity)?.ReconfigureEntity();
			}
			BlockPos position5 = Owner.Pos.AddCopy(BlockFacing.FromCode(Owner.Block.Variant["side"]).Opposite).AddCopy(BlockFacing.DOWN);
			(Owner.Api?.World.BlockAccessor.GetBlockEntity(position5) as IAutoRoofEntity)?.ReconfigureEntity();
			if (RoofCornerType == AutoSlopeCornerType.Outer)
			{
				position5 = Owner.Pos.AddCopy(BlockFacing.FromCode(CornerInfo?.Direction).Opposite).AddCopy(BlockFacing.DOWN);
				(Owner.Api?.World.BlockAccessor.GetBlockEntity(position5) as IAutoRoofEntity)?.ReconfigureEntity();
			}
			ReconfigureForwardUpNeighbours();
			break;
		}
		case AutoRoofType.Ridge:
		{
			for (int j = 0; j < 4; j++)
			{
				BlockPos position2 = Owner.Pos.AddCopy(BlockFacing.ALLFACES[j]);
				(Owner.Api?.World.BlockAccessor.GetBlockEntity(position2) as IAutoRoofEntity)?.ReconfigureEntity();
				BlockPos position3 = Owner.Pos.AddCopy(BlockFacing.ALLFACES[j]).AddCopy(BlockFacing.DOWN);
				(Owner.Api?.World.BlockAccessor.GetBlockEntity(position3) as IAutoRoofEntity)?.ReconfigureEntity();
			}
			break;
		}
		case AutoRoofType.Eave:
		{
			for (int i = 0; i < 4; i++)
			{
				BlockPos position = Owner.Pos.AddCopy(BlockFacing.ALLFACES[i]);
				(Owner.Api?.World.BlockAccessor.GetBlockEntity(position) as IAutoRoofEntity)?.ReconfigureEntity();
			}
			ReconfigureForwardUpNeighbours();
			break;
		}
		}
	}

	private void ReconfigureForwardUpNeighbours()
	{
		ReconfigureForwardUpNeighbour(Owner.Block.Variant["side"]);
		if (RoofCornerType == AutoSlopeCornerType.Outer || RoofCornerType == AutoSlopeCornerType.Inner)
		{
			ReconfigureForwardUpNeighbour(CornerInfo?.Direction);
		}
	}

	private void ReconfigureForwardUpNeighbour(string direction)
	{
		if (direction != null)
		{
			BlockPos position = Owner.Pos.AddCopy(BlockFacing.FromCode(direction)).AddCopy(BlockFacing.UP);
			(Owner.Api?.World.BlockAccessor.GetBlockEntity(position) as IAutoRoofEntity)?.ReconfigureEntity();
		}
	}

	protected RoofContext BuildStandardContext()
	{
		BlockFacing blockFacing = BlockFacing.FromCode(Owner.Block.Variant["side"]);
		AutoSlopeInfo? matchingAutoSlopeInfo = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing), CornerMatch.Outer);
		(AutoSlopeInfo?, string) perpendicularAutoSlopeInfo = GetPerpendicularAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing));
		AutoSlopeInfo? matchingAutoSlopeInfo2 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing.Opposite), CornerMatch.Inner, matchRidge: false);
		(AutoSlopeInfo?, string) perpendicularAutoSlopeInfo2 = GetPerpendicularAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing.Opposite), AutoRoofType.Standard);
		AutoRoofType backwardPerpendicularRoofType = AutoRoofType.Standard;
		EaveVariant backwardPerpendicularSideEaveVariant = EaveVariant.None;
		if (!perpendicularAutoSlopeInfo2.Item1.HasValue)
		{
			perpendicularAutoSlopeInfo2 = GetPerpendicularAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing.Opposite), AutoRoofType.Eave);
			if (perpendicularAutoSlopeInfo2.Item1.HasValue)
			{
				backwardPerpendicularRoofType = AutoRoofType.Eave;
				backwardPerpendicularSideEaveVariant = (Owner.Api?.World.BlockAccessor.GetBlockEntity(Owner.Pos.AddCopy(blockFacing.Opposite)) as IAutoRoofEntity)?.SideEaveVariant ?? EaveVariant.None;
			}
		}
		(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?) matchingRidgeAutoSlopeInfo = GetMatchingRidgeAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing.Opposite), Owner.Block.Variant["side"]);
		AutoSlopeInfo? matchingAutoSlopeInfo3 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(BlockFacing.UP));
		AutoSlopeInfo? matchingAutoSlopeInfo4 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(BlockFacing.DOWN));
		AutoSlopeInfo? matchingAutoSlopeInfo5 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing.GetCW()), CornerMatch.Outer);
		AutoSlopeInfo? matchingAutoSlopeInfo6 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing.GetCCW()), CornerMatch.Outer);
		var (backwardCornerType, (backwardCornerInfo, backwardSecondaryCornerInfo)) = GetAutoSlopeInnerCornerInfo(Owner.Pos.AddCopy(blockFacing.Opposite));
		return new RoofContext
		{
			ForwardInfo = matchingAutoSlopeInfo,
			ForwardPerpendicularInfo = perpendicularAutoSlopeInfo.Item1,
			ForwardPerpendicularDirection = perpendicularAutoSlopeInfo.Item2,
			BackwardInfo = matchingAutoSlopeInfo2,
			BackwardPerpendicularInfo = perpendicularAutoSlopeInfo2.Item1,
			BackwardPerpendicularDirection = perpendicularAutoSlopeInfo2.Item2,
			BackwardPerpendicularRoofType = backwardPerpendicularRoofType,
			BackwardPerpendicularSideEaveVariant = backwardPerpendicularSideEaveVariant,
			BackwardRidgeCw = matchingRidgeAutoSlopeInfo.Item1,
			BackwardRidgeCcw = matchingRidgeAutoSlopeInfo.Item2,
			BackwardCornerType = backwardCornerType,
			BackwardCornerInfo = backwardCornerInfo,
			BackwardSecondaryCornerInfo = backwardSecondaryCornerInfo,
			UpInfo = matchingAutoSlopeInfo3,
			DownInfo = matchingAutoSlopeInfo4,
			CwInfo = matchingAutoSlopeInfo5,
			CcwInfo = matchingAutoSlopeInfo6,
			CwDirection = blockFacing.GetCW().Code,
			CcwDirection = blockFacing.GetCCW().Code,
			SideEaveVariant = SideEaveVariant,
			MaxSlope = 5
		};
	}

	protected EaveContext BuildEaveContext()
	{
		BlockFacing blockFacing = BlockFacing.FromCode(Owner.Block.Variant["side"]);
		BlockPos blockPos = Owner.Pos.AddCopy(BlockFacing.UP).AddCopy(blockFacing.GetCW());
		BlockPos blockPos2 = Owner.Pos.AddCopy(BlockFacing.UP).AddCopy(blockFacing.GetCCW());
		AutoSlopeInfo? matchingAutoSlopeInfo = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(BlockFacing.UP).AddCopy(blockFacing));
		(AutoSlopeInfo?, string) perpendicularAutoSlopeInfo = GetPerpendicularAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing), AutoRoofType.Eave);
		AutoSlopeInfo? matchingAutoSlopeInfo2 = GetMatchingAutoSlopeInfo(blockPos, blockFacing.GetCW().Code);
		AutoSlopeInfo? matchingAutoSlopeInfo3 = GetMatchingAutoSlopeInfo(blockPos2, blockFacing.GetCCW().Code);
		EaveVariant upForwardCwSideEaveVariant = (matchingAutoSlopeInfo2.HasValue ? ((Owner.Api.World.BlockAccessor.GetBlockEntity(blockPos) as IAutoRoofEntity)?.SideEaveVariant ?? EaveVariant.None) : EaveVariant.None);
		EaveVariant upForwardCcwSideEaveVariant = (matchingAutoSlopeInfo3.HasValue ? ((Owner.Api.World.BlockAccessor.GetBlockEntity(blockPos2) as IAutoRoofEntity)?.SideEaveVariant ?? EaveVariant.None) : EaveVariant.None);
		return new EaveContext
		{
			UpForwardInfo = matchingAutoSlopeInfo,
			ForwardPerpendicularInfo = perpendicularAutoSlopeInfo.Item1,
			ForwardPerpendicularDirection = perpendicularAutoSlopeInfo.Item2,
			UpForwardCwInfo = matchingAutoSlopeInfo2,
			UpForwardCwSideEaveVariant = upForwardCwSideEaveVariant,
			CwDirection = blockFacing.GetCW().Code,
			UpForwardCcwInfo = matchingAutoSlopeInfo3,
			UpForwardCcwSideEaveVariant = upForwardCcwSideEaveVariant,
			CcwDirection = blockFacing.GetCCW().Code
		};
	}

	protected AutoSlopeInfo?[] RidgeInfoBelow()
	{
		IAutoRoofEntity autoRoofEntity = Owner.Api?.World.BlockAccessor.GetBlockEntity(Owner.Pos.AddCopy(BlockFacing.DOWN)) as IAutoRoofEntity;
		if (autoRoofEntity != null && autoRoofEntity.RoofType == AutoRoofType.Ridge)
		{
			return autoRoofEntity.RidgeInfo;
		}
		AutoSlopeInfo?[] array = new AutoSlopeInfo?[4];
		if (autoRoofEntity != null && autoRoofEntity.RoofType == AutoRoofType.Standard && autoRoofEntity.RoofCornerType == AutoSlopeCornerType.InnerRidge)
		{
			AutoSlopeCornerInfo?[] array2 = new AutoSlopeCornerInfo?[2]
			{
				autoRoofEntity.RidgeCornerInfo?.cw,
				autoRoofEntity.RidgeCornerInfo?.ccw
			};
			for (int i = 0; i < array2.Length; i++)
			{
				AutoSlopeCornerInfo? autoSlopeCornerInfo = array2[i];
				if (autoSlopeCornerInfo.HasValue && autoSlopeCornerInfo.GetValueOrDefault().Slope == 5 && autoSlopeCornerInfo.HasValue && autoSlopeCornerInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Lower)
				{
					array[BlockFacing.FromCode(autoSlopeCornerInfo?.Direction).Index] = new AutoSlopeInfo
					{
						Slope = 5,
						Placement = AutoSlopePlacement.Lower
					};
				}
			}
		}
		return array;
	}

	protected RidgeContext BuildRidgeContext()
	{
		AutoSlopeInfo?[] array = new AutoSlopeInfo?[4];
		AutoSlopeInfo?[] array2 = new AutoSlopeInfo?[4];
		(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] array3 = new (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[4];
		for (int i = 0; i < 4; i++)
		{
			BlockPos pos = Owner.Pos.AddCopy(BlockFacing.ALLFACES[i]);
			array[i] = GetMatchingAutoSlopeInfo(pos, BlockFacing.ALLFACES[i].Opposite.Code, CornerMatch.All, matchRidge: false);
			array2[i] = RidgeBackDownInfo(i);
			array3[i] = GetMatchingRidgeAutoSlopeInfo(pos, BlockFacing.ALLFACES[i].Code);
		}
		return new RidgeContext
		{
			BelowRidgeInfo = RidgeInfoBelow(),
			BackInfo = array,
			BackDownInfo = array2,
			MatchingRidgeConnect = array3,
			RidgeNeighbour = RidgeNeighbours(),
			ConnectsToRoofShapedRidge = ConnectsToRoofShapedRidge(),
			SideIndex = BlockFacing.FromCode(Owner.Block.Variant["side"]).Index,
			OwnInfo = Info
		};
	}

	protected AutoSlopeInfo? GetMatchingAutoSlopeInfo(BlockPos pos, CornerMatch cornerMatch = CornerMatch.All, bool matchRidge = true)
	{
		IAutoRoofEntity autoRoofEntity = Owner.Api?.World.BlockAccessor.GetBlockEntity(pos) as IAutoRoofEntity;
		if (autoRoofEntity != null && autoRoofEntity.RoofType == AutoRoofType.Standard)
		{
			if (autoRoofEntity?.Block.Variant["side"] == Owner.Block.Variant["side"] || autoRoofEntity?.CornerInfo?.Direction == Owner.Block.Variant["side"])
			{
				if (autoRoofEntity?.Block.Variant["side"] == Owner.Block.Variant["side"])
				{
					return autoRoofEntity.Info;
				}
				if (autoRoofEntity?.CornerInfo?.Direction == Owner.Block.Variant["side"])
				{
					if (cornerMatch == CornerMatch.All)
					{
						AutoSlopeCornerInfo value = autoRoofEntity.CornerInfo.Value;
						return new AutoSlopeInfo
						{
							Slope = value.Slope,
							Placement = value.Placement
						};
					}
					if ((cornerMatch & CornerMatch.Outer) == CornerMatch.Outer && autoRoofEntity.RoofCornerType == AutoSlopeCornerType.Outer)
					{
						AutoSlopeCornerInfo value2 = autoRoofEntity.CornerInfo.Value;
						return new AutoSlopeInfo
						{
							Slope = value2.Slope,
							Placement = value2.Placement
						};
					}
					if ((cornerMatch & CornerMatch.Inner) == CornerMatch.Inner && autoRoofEntity.RoofCornerType == AutoSlopeCornerType.Inner)
					{
						AutoSlopeCornerInfo value3 = autoRoofEntity.CornerInfo.Value;
						return new AutoSlopeInfo
						{
							Slope = value3.Slope,
							Placement = value3.Placement
						};
					}
					if ((cornerMatch & CornerMatch.InnerRidge) == CornerMatch.InnerRidge && autoRoofEntity.RoofCornerType == AutoSlopeCornerType.InnerRidge)
					{
						AutoSlopeCornerInfo value4 = autoRoofEntity.CornerInfo.Value;
						return new AutoSlopeInfo
						{
							Slope = value4.Slope,
							Placement = value4.Placement
						};
					}
				}
			}
		}
		else if (matchRidge && autoRoofEntity != null && autoRoofEntity.RoofType == AutoRoofType.Ridge)
		{
			return autoRoofEntity.RidgeInfo[BlockFacing.FromCode(Owner.Block.Variant["side"]).Opposite.Index];
		}
		return null;
	}

	protected AutoSlopeInfo? GetMatchingAutoSlopeInfo(BlockPos pos, string direction, CornerMatch cornerMatch = CornerMatch.All, bool matchRidge = true)
	{
		IAutoRoofEntity autoRoofEntity = Owner.Api?.World.BlockAccessor.GetBlockEntity(pos) as IAutoRoofEntity;
		if ((autoRoofEntity != null && autoRoofEntity.RoofType == AutoRoofType.Standard) || (autoRoofEntity != null && autoRoofEntity.RoofType == AutoRoofType.Eave))
		{
			if (autoRoofEntity?.Block.Variant["side"] == direction || autoRoofEntity?.CornerInfo?.Direction == direction)
			{
				if (autoRoofEntity?.Block.Variant["side"] == direction)
				{
					return autoRoofEntity.Info;
				}
				if (autoRoofEntity?.CornerInfo?.Direction == direction)
				{
					if (cornerMatch == CornerMatch.All)
					{
						AutoSlopeCornerInfo value = autoRoofEntity.CornerInfo.Value;
						return new AutoSlopeInfo
						{
							Slope = value.Slope,
							Placement = value.Placement
						};
					}
					if ((cornerMatch & CornerMatch.Outer) == CornerMatch.Outer && autoRoofEntity.RoofCornerType == AutoSlopeCornerType.Outer)
					{
						AutoSlopeCornerInfo value2 = autoRoofEntity.CornerInfo.Value;
						return new AutoSlopeInfo
						{
							Slope = value2.Slope,
							Placement = value2.Placement
						};
					}
					if ((cornerMatch & CornerMatch.Inner) == CornerMatch.Inner && autoRoofEntity.RoofCornerType == AutoSlopeCornerType.Inner)
					{
						AutoSlopeCornerInfo value3 = autoRoofEntity.CornerInfo.Value;
						return new AutoSlopeInfo
						{
							Slope = value3.Slope,
							Placement = value3.Placement
						};
					}
					if ((cornerMatch & CornerMatch.InnerRidge) == CornerMatch.InnerRidge && autoRoofEntity.RoofCornerType == AutoSlopeCornerType.InnerRidge)
					{
						AutoSlopeCornerInfo value4 = autoRoofEntity.CornerInfo.Value;
						return new AutoSlopeInfo
						{
							Slope = value4.Slope,
							Placement = value4.Placement
						};
					}
				}
			}
		}
		else if (matchRidge && autoRoofEntity != null && autoRoofEntity.RoofType == AutoRoofType.Ridge)
		{
			return autoRoofEntity.RidgeInfo[BlockFacing.FromCode(direction).Opposite.Index];
		}
		return null;
	}

	protected (AutoSlopeInfo?, string?) GetPerpendicularAutoSlopeInfo(BlockPos pos)
	{
		IAutoRoofEntity autoRoofEntity = Owner.Api?.World.BlockAccessor.GetBlockEntity(pos) as IAutoRoofEntity;
		if (autoRoofEntity?.Block.Variant["side"] == BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW().Code || autoRoofEntity?.Block.Variant["side"] == BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCW().Code)
		{
			return (autoRoofEntity?.Info, autoRoofEntity?.Block.Variant["side"]);
		}
		return (null, null);
	}

	protected (AutoSlopeInfo?, string?) GetPerpendicularAutoSlopeInfo(BlockPos pos, AutoRoofType type)
	{
		if (!(Owner.Api?.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity autoRoofEntity) || autoRoofEntity.RoofType != type)
		{
			return (null, null);
		}
		if (autoRoofEntity?.Block.Variant["side"] == BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW().Code || autoRoofEntity?.Block.Variant["side"] == BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCW().Code)
		{
			return (autoRoofEntity?.Info, autoRoofEntity?.Block.Variant["side"]);
		}
		return (null, null);
	}

	protected (AutoSlopeCornerType, (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)) GetAutoSlopeInnerCornerInfo(BlockPos pos)
	{
		if (!(Owner.Api?.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity { RoofCornerType: var roofCornerType } autoRoofEntity))
		{
			return (AutoSlopeCornerType.None, (null, null));
		}
		switch (roofCornerType)
		{
		case AutoSlopeCornerType.Outer:
		case AutoSlopeCornerType.Inner:
		{
			AutoSlopeCornerInfo? cornerInfo = autoRoofEntity.CornerInfo;
			return (roofCornerType, (cornerInfo, null));
		}
		case AutoSlopeCornerType.InnerRidge:
		{
			(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?) item = autoRoofEntity.RidgeCornerInfo ?? (null, null);
			return (roofCornerType, item);
		}
		default:
			return (roofCornerType, (null, null));
		}
	}

	protected bool[] RidgeNeighbours()
	{
		bool[] array = new bool[4];
		for (int i = 0; i < 4; i++)
		{
			BlockPos position = Owner.Pos.AddCopy(BlockFacing.ALLFACES[i]);
			int num = i;
			IAutoRoofEntity obj = Owner.Api?.World.BlockAccessor.GetBlockEntity(position) as IAutoRoofEntity;
			array[num] = obj != null && obj.RoofType == AutoRoofType.Ridge;
		}
		return array;
	}

	protected AutoSlopeInfo? RidgeBackDownInfo(int directionIndex)
	{
		BlockFacing blockFacing = BlockFacing.ALLFACES[directionIndex];
		string code = blockFacing.Opposite.Code;
		if (Owner.Api?.World.BlockAccessor.GetBlockEntity(Owner.Pos.AddCopy(BlockFacing.DOWN)) is IAutoRoofEntity { RoofType: AutoRoofType.Standard } autoRoofEntity && autoRoofEntity.Block.Variant["side"] == code)
		{
			return null;
		}
		return GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing).AddCopy(BlockFacing.DOWN), code, CornerMatch.All, matchRidge: false);
	}

	protected AutoSlopeInfo? RoofDerivedRidgeDirectionSlope(int directionIndex)
	{
		BlockFacing blockFacing = BlockFacing.ALLFACES[directionIndex];
		return AutoRoofSlopeResolver.ResolveRidgeDirectionSlope(GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(blockFacing), blockFacing.Opposite.Code, CornerMatch.All, matchRidge: false), RidgeBackDownInfo(directionIndex));
	}

	public AutoSlopeInfo?[] RoofDerivedRidgeInfo()
	{
		AutoSlopeInfo?[] array = RidgeInfoBelow();
		AutoSlopeInfo?[] array2 = new AutoSlopeInfo?[4];
		for (int i = 0; i < 4; i++)
		{
			ref AutoSlopeInfo? reference = ref array[i];
			if (reference.HasValue && reference.GetValueOrDefault().Slope == 5)
			{
				array2[i] = new AutoSlopeInfo
				{
					Slope = 5,
					Placement = AutoSlopePlacement.Middle
				};
			}
			else
			{
				array2[i] = RoofDerivedRidgeDirectionSlope(i);
			}
		}
		return array2;
	}

	protected bool ConnectsToRoofShapedRidge()
	{
		for (int i = 0; i < 4; i++)
		{
			BlockFacing blockFacing = BlockFacing.ALLFACES[i];
			if (Owner.Api?.World.BlockAccessor.GetBlockEntity(Owner.Pos.AddCopy(blockFacing)) is IAutoRoofEntity { RoofType: AutoRoofType.Ridge } autoRoofEntity)
			{
				AutoSlopeInfo?[] array = autoRoofEntity.RoofDerivedRidgeInfo();
				if (array[blockFacing.GetCW().Index].HasValue || array[blockFacing.GetCCW().Index].HasValue)
				{
					return true;
				}
			}
		}
		return false;
	}

	private AutoSlopeInfo LockedRidgeSlope()
	{
		return new AutoSlopeInfo
		{
			Slope = Info.Slope,
			Placement = ((Info.Slope == 3) ? AutoSlopePlacement.Middle : AutoSlopePlacement.Lower)
		};
	}

	private AutoSlopeInfo?[] LockRidgeInfo(AutoSlopeInfo?[] ridgeInfo)
	{
		AutoSlopeInfo?[] array = new AutoSlopeInfo?[4];
		for (int i = 0; i < 4; i++)
		{
			int num = i;
			AutoSlopeInfo? autoSlopeInfo = ridgeInfo[i];
			array[num] = (autoSlopeInfo.HasValue ? new AutoSlopeInfo?(LockedRidgeSlope()) : ((AutoSlopeInfo?)null));
		}
		return array;
	}

	public AutoSlopeInfo?[] CalculateRidgeInfo()
	{
		if (HardLocked)
		{
			return RidgeInfo;
		}
		AutoSlopeInfo?[] array = CalculateUnlockedRidgeInfo();
		if (!Locked)
		{
			return array;
		}
		return LockRidgeInfo(array);
	}

	private AutoSlopeInfo?[] CalculateUnlockedRidgeInfo()
	{
		AutoSlopeInfo?[] array = RoofDerivedRidgeInfo();
		if (!AutoRoofSlopeResolver.NoRoofDefinesTheShape(array) || ConnectsToRoofShapedRidge())
		{
			return array;
		}
		bool[] array2 = AutoRoofSlopeResolver.StandaloneRidgePanels(RidgeNeighbours(), BlockFacing.FromCode(Owner.Block.Variant["side"]).Index);
		AutoSlopeInfo?[] array3 = new AutoSlopeInfo?[4];
		for (int i = 0; i < 4; i++)
		{
			array3[i] = (array2[i] ? new AutoSlopeInfo?(Info) : ((AutoSlopeInfo?)null));
		}
		return array3;
	}

	protected (AutoSlopeCornerInfo?, AutoSlopeCornerInfo?) GetMatchingRidgeAutoSlopeInfo(BlockPos pos, string direction)
	{
		if (Owner.Api?.World.BlockAccessor.GetBlockEntity(pos) is IAutoRoofEntity { RoofType: AutoRoofType.Ridge } autoRoofEntity)
		{
			BlockFacing blockFacing = BlockFacing.FromCode(direction);
			AutoSlopeInfo?[] array = autoRoofEntity.CalculateRidgeInfo();
			AutoSlopeInfo? autoSlopeInfo = array[blockFacing.GetCW().Opposite.Index];
			AutoSlopeInfo? autoSlopeInfo2 = array[blockFacing.GetCCW().Opposite.Index];
			AutoSlopeCornerInfo? item = null;
			AutoSlopeCornerInfo? item2 = null;
			if (autoSlopeInfo.HasValue)
			{
				item = new AutoSlopeCornerInfo
				{
					Slope = autoSlopeInfo.Value.Slope,
					Placement = autoSlopeInfo.Value.Placement,
					Direction = blockFacing.GetCCW().Code
				};
			}
			if (autoSlopeInfo2.HasValue)
			{
				item2 = new AutoSlopeCornerInfo
				{
					Slope = autoSlopeInfo2.Value.Slope,
					Placement = autoSlopeInfo2.Value.Placement,
					Direction = blockFacing.GetCW().Code
				};
			}
			return (item, item2);
		}
		return (null, null);
	}

	protected AutoRoofInfo CalculateRoofInfo()
	{
		AutoRoofInfo result = new AutoRoofInfo
		{
			LeftBeam = true,
			RightBeam = false,
			TopBeam = false,
			CornerRightBeam = false,
			LeftEdge = false,
			RightEdge = false
		};
		BlockPos pos = Owner.Pos.AddCopy(BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW());
		BlockPos pos2 = Owner.Pos.AddCopy(BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCW());
		BlockPos pos3 = Owner.Pos.AddCopy(BlockFacing.FromCode(Owner.Block.Variant["side"]));
		BlockPos pos4 = Owner.Pos.AddCopy(BlockFacing.FromCode(Owner.Block.Variant["side"])).AddCopy(BlockFacing.UP);
		BlockPos pos5 = Owner.Pos.AddCopy(BlockFacing.UP);
		AutoSlopeInfo? matchingAutoSlopeInfo = GetMatchingAutoSlopeInfo(pos);
		AutoSlopeInfo? matchingAutoSlopeInfo2 = GetMatchingAutoSlopeInfo(pos2);
		AutoSlopeInfo? matchingAutoSlopeInfo3 = GetMatchingAutoSlopeInfo(pos4, CornerMatch.All, matchRidge: false);
		AutoSlopeInfo? matchingAutoSlopeInfo4 = GetMatchingAutoSlopeInfo(pos3);
		AutoSlopeInfo? matchingAutoSlopeInfo5 = GetMatchingAutoSlopeInfo(pos5);
		AutoSlopeInfo? matchingAutoSlopeInfo6 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(BlockFacing.FromCode(Owner.Block.Variant["side"])), BlockFacing.FromCode(Owner.Block.Variant["side"]).Opposite.Code, CornerMatch.All, matchRidge: false);
		AutoSlopeInfo? matchingAutoSlopeInfo7 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(BlockFacing.FromCode(Owner.Block.Variant["side"]).Opposite));
		AutoSlopeInfo? matchingAutoSlopeInfo8 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(BlockFacing.DOWN));
		if (SideEaveVariant == EaveVariant.Right)
		{
			result.LeftBeam = false;
		}
		if (matchingAutoSlopeInfo?.Slope != Info.Slope || matchingAutoSlopeInfo?.Placement != Info.Placement)
		{
			result.LeftBeam = SideEaveVariant != EaveVariant.Right;
		}
		if (matchingAutoSlopeInfo2?.Slope != Info.Slope || matchingAutoSlopeInfo2?.Placement != Info.Placement)
		{
			result.RightBeam = SideEaveVariant != EaveVariant.Left;
		}
		if (!matchingAutoSlopeInfo4.HasValue && !matchingAutoSlopeInfo3.HasValue && !matchingAutoSlopeInfo6.HasValue && !matchingAutoSlopeInfo5.HasValue)
		{
			result.TopBeam = true;
		}
		if (matchingAutoSlopeInfo6.HasValue && !matchingAutoSlopeInfo3.HasValue && !matchingAutoSlopeInfo5.HasValue && (Owner.Block.Variant["side"] == "north" || Owner.Block.Variant["side"] == "east"))
		{
			result.TopBeam = true;
		}
		if (!matchingAutoSlopeInfo8.HasValue && !matchingAutoSlopeInfo7.HasValue)
		{
			result.BottomBeam = true;
		}
		else
		{
			result.BottomBeam = false;
		}
		result.LeftEdge = !matchingAutoSlopeInfo.HasValue;
		result.RightEdge = !matchingAutoSlopeInfo2.HasValue;
		if (RoofCornerType == AutoSlopeCornerType.Outer)
		{
			result.CornerRightBeam = !matchingAutoSlopeInfo2.HasValue;
		}
		return result;
	}

	protected EaveVariant[] CalculateRidgeRoofInfo()
	{
		EaveVariant[] array = new EaveVariant[4];
		if (Owner.Api?.World.BlockAccessor.GetBlockEntity(Owner.Pos.AddCopy(BlockFacing.DOWN)) is IAutoRoofEntity { RoofType: AutoRoofType.Ridge } autoRoofEntity)
		{
			for (int i = 0; i < array.Length; i++)
			{
				int num = i;
				EaveVariant? eaveVariant;
				if (autoRoofEntity == null)
				{
					eaveVariant = null;
				}
				else
				{
					EaveVariant[]? ridgeRoofInfo = autoRoofEntity.RidgeRoofInfo;
					eaveVariant = ((ridgeRoofInfo != null) ? new EaveVariant?(ridgeRoofInfo[i]) : ((EaveVariant?)null));
				}
				EaveVariant? eaveVariant2 = eaveVariant;
				array[num] = eaveVariant2.GetValueOrDefault();
			}
			return array;
		}
		for (int j = 0; j < 4; j++)
		{
			AutoSlopeInfo? matchingAutoSlopeInfo = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(BlockFacing.ALLFACES[j]), BlockFacing.ALLFACES[j].Opposite.Code, CornerMatch.All, matchRidge: false);
			AutoSlopeInfo? matchingAutoSlopeInfo2 = GetMatchingAutoSlopeInfo(Owner.Pos.AddCopy(BlockFacing.ALLFACES[j]).AddCopy(BlockFacing.DOWN), BlockFacing.ALLFACES[j].Opposite.Code, CornerMatch.All, matchRidge: false);
			if (matchingAutoSlopeInfo.HasValue)
			{
				IAutoRoofEntity autoRoofEntity2 = Owner.Api?.World.BlockAccessor.GetBlockEntity(Owner.Pos.AddCopy(BlockFacing.ALLFACES[j])) as IAutoRoofEntity;
				array[j] = autoRoofEntity2.SideEaveVariant;
			}
			else if (matchingAutoSlopeInfo2.HasValue)
			{
				IAutoRoofEntity autoRoofEntity3 = Owner.Api?.World.BlockAccessor.GetBlockEntity(Owner.Pos.AddCopy(BlockFacing.ALLFACES[j]).AddCopy(BlockFacing.DOWN)) as IAutoRoofEntity;
				array[j] = autoRoofEntity3.SideEaveVariant;
			}
		}
		return array;
	}

	public void AddRoofMeshes(ITerrainMeshPool mesher, ITesselatorAPI tesselator)
	{
		lock (this)
		{
			if (RoofMesh == null)
			{
				RoofMesh = GenerateRoofMesh(tesselator);
			}
			if (FenceConnectMesh == null)
			{
				FenceConnectMesh = GenerateFenceConnectMesh(tesselator);
			}
			if (PlantMesh == null)
			{
				PlantMesh = GeneratePlantMesh(tesselator);
			}
			ColorMapData? colorMapData = (Owner.Api?.World as IClientWorldAccessor)?.GetColorMapData(Owner.Block, Owner.Pos.X, Owner.Pos.Y, Owner.Pos.Z);
			if (colorMapData.HasValue)
			{
				mesher.AddMeshData(RoofMesh, colorMapData.Value);
			}
			else
			{
				mesher.AddMeshData(RoofMesh);
			}
			if (FenceConnectMesh != null)
			{
				mesher.AddMeshData(FenceConnectMesh);
			}
			if (PlantMesh != null)
			{
				mesher.AddMeshData(PlantMesh);
			}
		}
	}

	public MeshData GenerateRoofMesh(ITesselatorAPI tesselator)
	{
		MeshData meshData = GenerateFrameMeshData(tesselator);
		MeshData meshData2 = GenerateMainMeshData(tesselator);
		if (meshData2 != null)
		{
			Vec3f shapeTranslation = RoofBlock.GetShapeTranslation(Owner.Block.Variant["side"]);
			if (shapeTranslation != null)
			{
				meshData2.Translate(shapeTranslation);
			}
			if (meshData != null)
			{
				meshData.AddMeshData(meshData2);
				meshData2.Dispose();
			}
			else
			{
				meshData = meshData2;
			}
		}
		return meshData;
	}

	public MeshData GenerateFenceConnectMesh(ITesselatorAPI tesselator)
	{
		if (IsAboveFence() && ShouldBuildFenceConnect())
		{
			MeshData meshData = GenerateFenceConnectRoofMeshData(tesselator);
			MeshData meshData2 = GenerateFenceConnectMeshData(tesselator);
			if (meshData != null && meshData2 != null)
			{
				meshData.AddMeshData(meshData2);
				return meshData;
			}
			if (meshData != null)
			{
				return meshData;
			}
			if (meshData2 != null)
			{
				return meshData2;
			}
		}
		return null;
	}

	public MeshData GeneratePlantMesh(ITesselatorAPI tesselator)
	{
		MeshData modeldata = null;
		if (Plant != null)
		{
			tesselator.TesselateBlock(Plant.Block, out modeldata);
			if (Plant.Block is BlockMushroom)
			{
				float radZ = TILT_LOOKUP[Info.Slope - 1] * ((float)Math.PI / 180f);
				modeldata.Rotate(new Vec3f(0.5f, 0f, 0.5f), 0f, 0f, radZ);
				float num = ((Info.Slope < 3) ? 0f : (-0.0625f));
				modeldata.Translate(new Vec3f(num, SodSurfaceHeightAt(0.5f + num) + FLAT_FACE_LIFT[Info.Slope - 1], 0f));
			}
			else
			{
				float num2 = ((Info.Slope < 3) ? 0f : (-0.0625f));
				float num3 = SodSurfaceHeightAt(0.5f + num2);
				modeldata.Translate(new Vec3f(num2, num3, 0f));
				ClipPlantMeshToSlope(modeldata, num3);
			}
			modeldata.Rotate(0f, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]) * ((float)Math.PI / 180f), 0f);
		}
		return modeldata;
	}

	private float SodSurfaceHeightAt(float x)
	{
		float num = 1f / Math.Max(4f - (float)Info.Slope, 1f);
		float num2 = 1f / Math.Max((float)Info.Slope - 2f, 1f);
		float num3 = ((Info.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[Info.Slope - 1, (int)Info.Placement]) : 0f);
		float num4 = ((Info.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - Info.Slope, (int)Info.Placement]) : 0f);
		float num5 = num2 * num4;
		float num6 = num3 * num + SOD_SURFACE_HEIGHT_ABOVE_BEAM[Info.Slope - 1];
		float num7 = num / num2;
		return num6 + (x - num5) * num7;
	}

	private void ClipPlantMeshToSlope(MeshData mesh, float plantBaseHeight)
	{
		if (RoofType != AutoRoofType.Standard || RoofCornerType != AutoSlopeCornerType.None)
		{
			return;
		}
		int verticesPerFace = mesh.VerticesPerFace;
		int num = mesh.VerticesCount / verticesPerFace;
		float[] array = new float[verticesPerFace];
		float[] array2 = new float[verticesPerFace * 3];
		float[] array3 = new float[verticesPerFace * 2];
		bool flag = HasRaisedFlatFace(mesh, verticesPerFace, num, plantBaseHeight);
		for (int i = 0; i < num; i++)
		{
			int num2 = i * verticesPerFace;
			if (IsFaceFlat(mesh, num2) && IsFaceNearGround(mesh, num2, verticesPerFace, plantBaseHeight))
			{
				DrapeFaceOnSlope(mesh, num2, verticesPerFace, plantBaseHeight);
				continue;
			}
			float x = FaceCentreX(mesh, num2, verticesPerFace);
			float num3 = SodSurfaceHeightAt(x);
			int num4 = 0;
			for (int j = 0; j < verticesPerFace; j++)
			{
				float num5 = mesh.xyz[(num2 + j) * 3 + 1];
				array[j] = num5 - num3;
				if (array[j] < 0f)
				{
					num4++;
				}
			}
			if (num4 == verticesPerFace)
			{
				CollapseFace(mesh, num2, verticesPerFace);
				continue;
			}
			if (num4 > 0)
			{
				Array.Copy(mesh.xyz, num2 * 3, array2, 0, verticesPerFace * 3);
				Array.Copy(mesh.Uv, num2 * 2, array3, 0, verticesPerFace * 2);
				ClipFaceAlongEdges(mesh, num2, verticesPerFace, array, array2, array3);
			}
			if (!flag)
			{
				ShearFaceTowardSlope(mesh, num2, verticesPerFace, num3);
			}
		}
	}

	private static bool HasRaisedFlatFace(MeshData mesh, int verticesPerFace, int faceCount, float plantBaseHeight)
	{
		for (int i = 0; i < faceCount; i++)
		{
			int firstVertex = i * verticesPerFace;
			if (IsFaceFlat(mesh, firstVertex) && !IsFaceNearGround(mesh, firstVertex, verticesPerFace, plantBaseHeight))
			{
				return true;
			}
		}
		return false;
	}

	private void ShearFaceTowardSlope(MeshData mesh, int firstVertex, int verticesPerFace, float faceSurfaceHeight)
	{
		for (int i = 0; i < verticesPerFace; i++)
		{
			int num = firstVertex + i;
			float x = mesh.xyz[num * 3];
			mesh.xyz[num * 3 + 1] += (SodSurfaceHeightAt(x) - faceSurfaceHeight) * 0.5f;
		}
	}

	private static bool IsFaceFlat(MeshData mesh, int firstVertex)
	{
		float[] xyz = mesh.xyz;
		int num = firstVertex * 3;
		int num2 = num + 3;
		int num3 = num + 6;
		float num4 = xyz[num2] - xyz[num];
		float num5 = xyz[num2 + 1] - xyz[num + 1];
		float num6 = xyz[num2 + 2] - xyz[num + 2];
		float num7 = xyz[num3] - xyz[num];
		float num8 = xyz[num3 + 1] - xyz[num + 1];
		float num9 = xyz[num3 + 2] - xyz[num + 2];
		float num10 = num5 * num9 - num6 * num8;
		float num11 = num6 * num7 - num4 * num9;
		float num12 = num4 * num8 - num5 * num7;
		float num13 = num10 * num10 + num11 * num11 + num12 * num12;
		if (num13 <= 0f)
		{
			return false;
		}
		return num11 * num11 > 0.5f * num13;
	}

	private static float FaceCentreX(MeshData mesh, int firstVertex, int verticesPerFace)
	{
		float num = 0f;
		for (int i = 0; i < verticesPerFace; i++)
		{
			num += mesh.xyz[(firstVertex + i) * 3];
		}
		return num / (float)verticesPerFace;
	}

	private static bool IsFaceNearGround(MeshData mesh, int firstVertex, int verticesPerFace, float plantBaseHeight)
	{
		float num = float.MaxValue;
		for (int i = 0; i < verticesPerFace; i++)
		{
			num = Math.Min(num, mesh.xyz[(firstVertex + i) * 3 + 1]);
		}
		return num - plantBaseHeight < 0.25f;
	}

	private void DrapeFaceOnSlope(MeshData mesh, int firstVertex, int verticesPerFace, float plantBaseHeight)
	{
		float num = FLAT_FACE_LIFT[Info.Slope - 1];
		for (int i = 0; i < verticesPerFace; i++)
		{
			int num2 = firstVertex + i;
			float x = mesh.xyz[num2 * 3];
			mesh.xyz[num2 * 3 + 1] += SodSurfaceHeightAt(x) - plantBaseHeight + num;
		}
	}

	private static void ClipFaceAlongEdges(MeshData mesh, int firstVertex, int verticesPerFace, float[] heightsAboveSurface, float[] originalXyz, float[] originalUv)
	{
		for (int i = 0; i < verticesPerFace; i++)
		{
			if (heightsAboveSurface[i] >= 0f)
			{
				continue;
			}
			int num = (i + 1) % verticesPerFace;
			int num2 = (i + verticesPerFace - 1) % verticesPerFace;
			int num3 = ((heightsAboveSurface[num] > heightsAboveSurface[num2]) ? num : num2);
			if (!(heightsAboveSurface[num3] < 0f))
			{
				float num4 = heightsAboveSurface[i] / (heightsAboveSurface[i] - heightsAboveSurface[num3]);
				int num5 = firstVertex + i;
				for (int j = 0; j < 3; j++)
				{
					float num6 = originalXyz[i * 3 + j];
					float num7 = originalXyz[num3 * 3 + j];
					mesh.xyz[num5 * 3 + j] = num6 + (num7 - num6) * num4;
				}
				for (int k = 0; k < 2; k++)
				{
					float num8 = originalUv[i * 2 + k];
					float num9 = originalUv[num3 * 2 + k];
					mesh.Uv[num5 * 2 + k] = num8 + (num9 - num8) * num4;
				}
			}
		}
		for (int l = 0; l < verticesPerFace; l++)
		{
			int num10 = (l + 1) % verticesPerFace;
			int num11 = (l + verticesPerFace - 1) % verticesPerFace;
			bool flag = heightsAboveSurface[num10] >= 0f || heightsAboveSurface[num11] >= 0f;
			if (!((heightsAboveSurface[l] >= 0f) | flag))
			{
				int num12 = firstVertex + l;
				int num13 = firstVertex + num10;
				for (int m = 0; m < 3; m++)
				{
					mesh.xyz[num12 * 3 + m] = mesh.xyz[num13 * 3 + m];
				}
				for (int n = 0; n < 2; n++)
				{
					mesh.Uv[num12 * 2 + n] = mesh.Uv[num13 * 2 + n];
				}
			}
		}
	}

	private static void CollapseFace(MeshData mesh, int firstVertex, int verticesPerFace)
	{
		float num = mesh.xyz[firstVertex * 3];
		float num2 = mesh.xyz[firstVertex * 3 + 1];
		float num3 = mesh.xyz[firstVertex * 3 + 2];
		for (int i = 1; i < verticesPerFace; i++)
		{
			int num4 = firstVertex + i;
			mesh.xyz[num4 * 3] = num;
			mesh.xyz[num4 * 3 + 1] = num2;
			mesh.xyz[num4 * 3 + 2] = num3;
		}
	}

	private MeshData GenerateFrameMeshData(ITesselatorAPI tesselator)
	{
		MeshData meshData = null;
		Dictionary<string, Beam[]> dictionary = GenerateBeams();
		int snowCovered = SnowCovered;
		foreach (var (beamType, array2) in dictionary)
		{
			for (int i = 0; i < array2.Length; i++)
			{
				if (!IsBeamHidden(array2[i]))
				{
					MeshData meshData2 = GenerateBeamMesh(tesselator, _frameVariant, beamType, array2[i], i, snowCovered);
					if (meshData == null)
					{
						meshData = meshData2;
					}
					else
					{
						meshData.AddMeshData(meshData2);
					}
				}
			}
		}
		return meshData;
	}

	private MeshData GenerateFenceConnectRoofMeshData(ITesselatorAPI tesselator)
	{
		MeshData meshData = null;
		Beam[] array = GenerateFenceRoofBeams();
		for (int i = 0; i < array.Length; i++)
		{
			MeshData meshData2 = GenerateBeamMesh(tesselator, _frameVariant, "primary", array[i], i, 0);
			if (meshData == null)
			{
				meshData = meshData2;
			}
			else
			{
				meshData.AddMeshData(meshData2);
			}
		}
		return meshData;
	}

	private MeshData GenerateFenceConnectMeshData(ITesselatorAPI tesselator)
	{
		float num = 0f;
		if (RoofType == AutoRoofType.Standard)
		{
			float num2 = ((Info.Slope < 3) ? (1f / (float)(4 - Info.Slope)) : 0f);
			float num3 = ((Info.Slope < 3) ? HEIGHT_DEPTH_OFFSET[Info.Slope - 1, (int)Info.Placement] : 0);
			num = ROOF_CONNECT_HEIGHT_OFFSET[Info.Slope - 1];
			num += num2 * num3;
		}
		else
		{
			int num4 = MaximumSlope();
			if (num4 < 1)
			{
				num4 = 3;
			}
			num = RIDGE_ROOF_CONNECT_HEIGHT_OFFSET[num4 - 1];
		}
		Beam beam = new Beam
		{
			Start = new Vec3f(0.5f, 0f, 0.5f),
			End = new Vec3f(0.5f, num, 0.5f)
		};
		Block fenceBlock = GetFenceBlock();
		if (fenceBlock == null)
		{
			return null;
		}
		string text = fenceBlock.FirstCodePart();
		if (!RoofBlock.Fences.TryGetValue(text, out var value))
		{
			return null;
		}
		MeshData[] orCreateFenceMesh = (Owner.Block as RoofBlock).GetOrCreateFenceMesh(tesselator, text, fenceBlock);
		return generateMesh(beam.Start, beam.End, BlockFacing.ALLFACES[0], orCreateFenceMesh, value.offset, value.rotation);
	}

	private static bool IsSlope5SecondPiece(AutoSlopeInfo ridgeSlope)
	{
		if (ridgeSlope.Slope == 5)
		{
			return ridgeSlope.Placement == AutoSlopePlacement.Middle;
		}
		return false;
	}

	private static bool HasRidgeBeam(AutoSlopeInfo ridgeSlope)
	{
		if (ridgeSlope.Slope == 5)
		{
			return ridgeSlope.Placement != AutoSlopePlacement.Lower;
		}
		return true;
	}

	private Dictionary<string, Beam[]> GenerateBeams()
	{
		List<Beam> list = new List<Beam>();
		List<Beam> list2 = new List<Beam>();
		float num20;
		float num17;
		float num19;
		float num18;
		AutoSlopeCornerInfo value5;
		float num33;
		float num34;
		float num35;
		float num36;
		bool flag6;
		Vec3f item;
		Vec3f item2;
		bool flag7;
		Beam beam5;
		Beam beam27;
		switch (RoofType)
		{
		case AutoRoofType.Standard:
		{
			num20 = 1f / Math.Max(4f - (float)Info.Slope, 1f);
			num17 = 1f / Math.Max((float)Info.Slope - 2f, 1f);
			num19 = ((Info.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[Info.Slope - 1, (int)Info.Placement]) : 0f);
			num18 = ((Info.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - Info.Slope, (int)Info.Placement]) : 0f);
			float z9 = 0f;
			float z10 = 1f;
			if (RoofCornerType == AutoSlopeCornerType.None || HasEaveInnerCorner)
			{
				if (RoofInfo.LeftBeam)
				{
					Beam beam10 = new Beam();
					beam10.Start = new Vec3f(num17 * num18, num19 * num20, z9);
					beam10.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, z9);
					beam10.Start = Utils.RotateAboutCenter(beam10.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam10.End = Utils.RotateAboutCenter(beam10.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam10);
				}
				if (RoofInfo.RightBeam)
				{
					Beam beam11 = new Beam();
					beam11.Start = new Vec3f(num17 * num18, num19 * num20, z10);
					beam11.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, z10);
					beam11.Start = Utils.RotateAboutCenter(beam11.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam11.End = Utils.RotateAboutCenter(beam11.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam11);
				}
				float z11;
				if (SideEaveVariant != EaveVariant.None)
				{
					z11 = ((SideEaveVariant == EaveVariant.Left) ? 0f : 1f);
				}
				else
				{
					z11 = 0f;
				}
				float z12 = ((SideEaveVariant == EaveVariant.None) ? 1f : 0.5f);
				if (RoofInfo.BottomBeam)
				{
					Beam beam12 = new Beam();
					beam12.Start = new Vec3f(num17 * num18, num19 * num20, z11);
					beam12.End = new Vec3f(num17 * num18, num19 * num20, z12);
					beam12.Start = Utils.RotateAboutCenter(beam12.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam12.End = Utils.RotateAboutCenter(beam12.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam12);
				}
				if (RoofInfo.TopBeam)
				{
					Beam beam13 = new Beam();
					beam13.Start = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, z11);
					beam13.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, z12);
					beam13.Start = Utils.RotateAboutCenter(beam13.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam13.End = Utils.RotateAboutCenter(beam13.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list2.Add(beam13);
				}
				break;
			}
			if (RoofCornerType == AutoSlopeCornerType.Outer)
			{
				bool flag5 = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW() == BlockFacing.FromCode(CornerInfo?.Direction);
				float num29 = num17 * num18;
				float num30 = num17 * num18 + num17;
				float y3 = num19 * num20;
				float y4 = num19 * num20 + num20;
				float num31 = num29;
				float num32 = num30;
				if (flag5)
				{
					num31 = 1f - num31;
					num32 = 1f - num32;
				}
				Beam beam14 = new Beam
				{
					Start = new Vec3f(num29, y3, num31),
					End = new Vec3f(num30, y4, num32)
				};
				beam14.Start = Utils.RotateAboutCenter(beam14.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam14.End = Utils.RotateAboutCenter(beam14.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam14);
				beam14 = new Beam
				{
					Start = new Vec3f(num17 * num18, num19 * num20, z9),
					End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, z9)
				};
				string side = (flag5 ? Owner.Block.Variant["side"] : CornerInfo?.Direction);
				beam14.Start = Utils.RotateAboutCenter(beam14.Start, RoofBlock.GetBaseRotation(side));
				beam14.End = Utils.RotateAboutCenter(beam14.End, RoofBlock.GetBaseRotation(side));
				list.Add(beam14);
				if (!flag5 && RoofInfo.CornerRightBeam)
				{
					beam14 = new Beam
					{
						Start = new Vec3f(num17 * num18, num19 * num20, z10),
						End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, z10)
					};
					beam14.Start = Utils.RotateAboutCenter(beam14.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam14.End = Utils.RotateAboutCenter(beam14.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam14);
				}
				if (RoofInfo.BottomBeam)
				{
					if (!flag5)
					{
						num29 = (num30 = num17 * num18);
						num31 = 1f;
						num32 = num17 * num18;
					}
					else
					{
						num29 = (num30 = num17 * num18);
						num31 = 0f;
						num32 = 1f - num17 * num18;
					}
					beam14 = new Beam();
					beam14.Start = new Vec3f(num29, num19 * num20, num31);
					beam14.End = new Vec3f(num30, num19 * num20, num32);
					beam14.Start = Utils.RotateAboutCenter(beam14.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam14.End = Utils.RotateAboutCenter(beam14.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam14);
					if (!flag5)
					{
						num29 = (num30 = num17 * num18);
						num31 = 0f;
						num32 = 1f - num17 * num18;
					}
					else
					{
						num29 = (num30 = num17 * num18);
						num31 = 1f;
						num32 = num17 * num18;
					}
					beam14 = new Beam();
					beam14.Start = new Vec3f(num29, num19 * num20, num31);
					beam14.End = new Vec3f(num30, num19 * num20, num32);
					beam14.Start = Utils.RotateAboutCenter(beam14.Start, RoofBlock.GetBaseRotation(CornerInfo?.Direction));
					beam14.End = Utils.RotateAboutCenter(beam14.End, RoofBlock.GetBaseRotation(CornerInfo?.Direction));
					list.Add(beam14);
				}
				break;
			}
			if (RoofCornerType == AutoSlopeCornerType.Inner)
			{
				value5 = CornerInfo.Value;
				num33 = 1f / Math.Max(4f - (float)value5.Slope, 1f);
				num34 = 1f / Math.Max((float)value5.Slope - 2f, 1f);
				num35 = ((value5.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[value5.Slope - 1, (int)value5.Placement]) : 0f);
				num36 = ((value5.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - value5.Slope, (int)value5.Placement]) : 0f);
				flag6 = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW() == BlockFacing.FromCode(value5.Direction);
				(Vec3f Start, Vec3f End) tuple2 = Utils.CreateInnerCornerBeam(Info, (AutoSlopeInfo)value5, flag6);
				item = tuple2.Start;
				item2 = tuple2.End;
				flag7 = item != null && item2 != null;
				if (flag7)
				{
					Beam beam15 = new Beam();
					beam15.Start = item.Clone();
					beam15.End = item2.Clone();
					beam15.Start = Utils.RotateAboutCenter(beam15.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam15.End = Utils.RotateAboutCenter(beam15.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam15);
				}
				if (flag6)
				{
					if (value5.Slope < 3 && value5.Placement < AutoSlopePlacement.Upper)
					{
						if (flag7)
						{
							Beam beam16 = new Beam();
							beam16.Start = Utils.SolveVectorAtZValue(item, item2, 0f);
							beam16.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 0f);
							if (beam16.Start.X < beam16.End.X)
							{
								beam16.Start = Utils.RotateAboutCenter(beam16.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
								beam16.End = Utils.RotateAboutCenter(beam16.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
								list.Add(beam16);
							}
						}
						else if (Info.Placement == AutoSlopePlacement.Upper || (Info.Placement == AutoSlopePlacement.Middle && value5.Placement == AutoSlopePlacement.Lower))
						{
							Beam beam17 = new Beam();
							beam17.Start = new Vec3f(num17 * num18, num19 * num20, 0f);
							beam17.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 0f);
							beam17.Start = Utils.RotateAboutCenter(beam17.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
							beam17.End = Utils.RotateAboutCenter(beam17.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
							list.Add(beam17);
						}
					}
					if (flag7)
					{
						Beam beam18 = new Beam();
						beam18.Start = Utils.SolveVectorAtXValue(item, item2, num17 * num18);
						beam18.Start.X = 0f;
						beam18.End = new Vec3f(0f, num35 * num33 + num33, 1f - (num34 * num36 + num34));
						beam18.Start = Utils.RotateAboutCenter(beam18.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						beam18.End = Utils.RotateAboutCenter(beam18.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						list.Add(beam18);
					}
					else
					{
						AutoSlopeCornerInfo? cornerInfo = CornerInfo;
						if (!cornerInfo.HasValue || cornerInfo.GetValueOrDefault().Placement != AutoSlopePlacement.Upper)
						{
							cornerInfo = CornerInfo;
							if (!cornerInfo.HasValue || cornerInfo.GetValueOrDefault().Placement != AutoSlopePlacement.Middle || Info.Placement != AutoSlopePlacement.Lower)
							{
								goto IL_11a2;
							}
						}
						Beam beam19 = new Beam();
						beam19.Start = new Vec3f(0f, num35 * num33, 1f - num34 * num36);
						beam19.End = new Vec3f(0f, num35 * num33 + num33, 1f - (num34 * num36 + num34));
						beam19.Start = Utils.RotateAboutCenter(beam19.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						beam19.End = Utils.RotateAboutCenter(beam19.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						list.Add(beam19);
					}
					goto IL_11a2;
				}
				beam5 = new Beam();
				if (flag7)
				{
					beam5.Start = Utils.SolveVectorAtZValue(item2, item, 0f);
					beam5.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 0f);
					beam5.Start = Utils.RotateAboutCenter(beam5.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam5.End = Utils.RotateAboutCenter(beam5.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam5);
				}
				else
				{
					if (Info.Placement == AutoSlopePlacement.Upper)
					{
						goto IL_0ef4;
					}
					if (Info.Placement == AutoSlopePlacement.Middle)
					{
						AutoSlopeCornerInfo? cornerInfo = CornerInfo;
						if (cornerInfo.HasValue && cornerInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Lower)
						{
							goto IL_0ef4;
						}
					}
				}
				goto IL_0f99;
			}
			if (RoofCornerType != AutoSlopeCornerType.InnerRidge)
			{
				break;
			}
			(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?) value6 = RidgeCornerInfo.Value;
			bool flag8 = false;
			if (value6.Item1.HasValue)
			{
				AutoSlopeInfo autoSlopeInfo5 = (AutoSlopeInfo)value6.Item1.Value;
				float num37 = 1f / Math.Max(4f - (float)autoSlopeInfo5.Slope, 1f);
				float num38 = 1f / Math.Max((float)autoSlopeInfo5.Slope - 2f, 1f);
				float num39 = ((autoSlopeInfo5.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[autoSlopeInfo5.Slope - 1, (int)autoSlopeInfo5.Placement]) : 0f);
				float num40 = ((autoSlopeInfo5.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - autoSlopeInfo5.Slope, (int)autoSlopeInfo5.Placement]) : 0f);
				float num41 = ((autoSlopeInfo5.Slope > 3) ? num38 : (num38 / 2f));
				float num42 = ((autoSlopeInfo5.Slope > 3 && !IsSlope5SecondPiece(autoSlopeInfo5)) ? num37 : (num37 / 2f));
				var (vec3f3, vec3f4) = Utils.CreateInnerCornerBeam(Info, autoSlopeInfo5, isCCW: false, new Cuboidf(0f, 0f, 0f, 1f, 1f, 0.5f));
				if (vec3f3 != null && vec3f4 != null)
				{
					Beam beam20 = new Beam();
					beam20.Start = vec3f3.Clone();
					beam20.End = vec3f4.Clone();
					beam20.Start = Utils.RotateAboutCenter(beam20.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam20.End = Utils.RotateAboutCenter(beam20.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam20);
					if (HasRidgeBeam(autoSlopeInfo5))
					{
						beam20 = new Beam();
						beam20.Start = Utils.SolveVectorAtZValue(vec3f3, vec3f4, 0.5f);
						beam20.Start.X = ((beam20.Start.X > 1f) ? 1f : beam20.Start.X);
						beam20.End = beam20.Start.Clone();
						beam20.End.X = 0f;
						beam20.Start.Y = (beam20.End.Y = num39 * num37 + num42);
						beam20.Start = Utils.RotateAboutCenter(beam20.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						beam20.End = Utils.RotateAboutCenter(beam20.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						list.Add(beam20);
						flag8 = true;
					}
					beam20 = new Beam();
					beam20.Start = Utils.SolveVectorAtZValue(vec3f3, vec3f4, 0f);
					beam20.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 0f);
					beam20.Start = Utils.RotateAboutCenter(beam20.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam20.End = Utils.RotateAboutCenter(beam20.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam20);
				}
				else
				{
					if (Info.Placement == AutoSlopePlacement.Upper || (Info.Placement == AutoSlopePlacement.Middle && autoSlopeInfo5.Placement == AutoSlopePlacement.Lower))
					{
						Beam beam21 = new Beam();
						beam21.Start = new Vec3f(num17 * num18, num19 * num20, 0f);
						beam21.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 0f);
						beam21.Start = Utils.RotateAboutCenter(beam21.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						beam21.End = Utils.RotateAboutCenter(beam21.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						list.Add(beam21);
					}
					if (Info.Slope < 3 && autoSlopeInfo5.Slope < 3 && Info.Placement >= AutoSlopePlacement.Lower && autoSlopeInfo5.Placement == AutoSlopePlacement.Upper)
					{
						Beam beam22 = new Beam();
						beam22.Start = new Vec3f(1f, num39 * num37, num40 * num38);
						beam22.End = new Vec3f(1f, num39 * num37 + num42, num40 * num38 + num41);
						beam22.Start = Utils.RotateAboutCenter(beam22.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						beam22.End = Utils.RotateAboutCenter(beam22.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						list.Add(beam22);
					}
				}
			}
			if (value6.Item2.HasValue)
			{
				AutoSlopeInfo autoSlopeInfo6 = (AutoSlopeInfo)value6.Item2.Value;
				float num43 = 1f / Math.Max(4f - (float)autoSlopeInfo6.Slope, 1f);
				float num44 = 1f / Math.Max((float)autoSlopeInfo6.Slope - 2f, 1f);
				float num45 = ((autoSlopeInfo6.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[autoSlopeInfo6.Slope - 1, (int)autoSlopeInfo6.Placement]) : 0f);
				float num46 = ((autoSlopeInfo6.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - autoSlopeInfo6.Slope, (int)autoSlopeInfo6.Placement]) : 0f);
				float num47 = ((autoSlopeInfo6.Slope > 3) ? num44 : (num44 / 2f));
				float num48 = ((autoSlopeInfo6.Slope > 3 && !IsSlope5SecondPiece(autoSlopeInfo6)) ? num43 : (num43 / 2f));
				var (vec3f5, vec3f6) = Utils.CreateInnerCornerBeam(Info, autoSlopeInfo6, isCCW: true, new Cuboidf(0f, 0f, 0.5f, 1f, 1f, 1f));
				if (vec3f5 != null && vec3f6 != null)
				{
					Beam beam23 = new Beam();
					beam23.Start = vec3f5.Clone();
					beam23.End = vec3f6.Clone();
					beam23.Start = Utils.RotateAboutCenter(beam23.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam23.End = Utils.RotateAboutCenter(beam23.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam23);
					if (!flag8 && HasRidgeBeam(autoSlopeInfo6))
					{
						beam23 = new Beam();
						beam23.Start = Utils.SolveVectorAtZValue(vec3f5, vec3f6, 0.5f);
						beam23.Start.X = ((beam23.Start.X > 1f) ? 1f : beam23.Start.X);
						beam23.End = beam23.Start.Clone();
						beam23.End.X = 0f;
						beam23.Start.Y = (beam23.End.Y = num45 * num43 + num48);
						beam23.Start = Utils.RotateAboutCenter(beam23.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						beam23.End = Utils.RotateAboutCenter(beam23.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
						list.Add(beam23);
						flag8 = true;
					}
				}
				else if (Info.Slope < 3 && autoSlopeInfo6.Slope < 3 && Info.Placement >= AutoSlopePlacement.Lower && autoSlopeInfo6.Placement == AutoSlopePlacement.Upper)
				{
					Beam beam24 = new Beam();
					beam24.Start = new Vec3f(1f, num45 * num43, 1f - num46 * num44);
					beam24.End = new Vec3f(1f, num45 * num43 + num48, num46 * num44 + num47);
					beam24.Start = Utils.RotateAboutCenter(beam24.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam24.End = Utils.RotateAboutCenter(beam24.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam24);
				}
			}
			if (!flag8 && Info.Slope < 3 && Info.Placement < AutoSlopePlacement.Upper)
			{
				AutoSlopeCornerInfo? cornerInfo = value6.Item2;
				if (cornerInfo.HasValue && ((AutoSlopeInfo)value6.Item2.Value).Placement > AutoSlopePlacement.Lower)
				{
					AutoSlopeInfo autoSlopeInfo7 = (AutoSlopeInfo)value6.Item2.Value;
					float num49 = 1f / Math.Max(4f - (float)autoSlopeInfo7.Slope, 1f);
					float num50 = 1f / Math.Max((float)autoSlopeInfo7.Slope - 2f, 1f);
					float num51 = ((autoSlopeInfo7.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[autoSlopeInfo7.Slope - 1, (int)autoSlopeInfo7.Placement]) : 0f);
					if (autoSlopeInfo7.Slope > 3)
					{
						_ = HEIGHT_DEPTH_OFFSET[5 - autoSlopeInfo7.Slope, (int)autoSlopeInfo7.Placement];
					}
					if (autoSlopeInfo7.Slope <= 3)
					{
						_ = num50 / 2f;
					}
					float num52 = ((autoSlopeInfo7.Slope > 3) ? num49 : (num49 / 2f));
					Beam beam25 = new Beam();
					beam25.Start = new Vec3f(num17 * num18, num51 * num49 + num52, 0.5f);
					beam25.End = new Vec3f(num17 * num18 + num17, num51 * num49 + num52, 0.5f);
					beam25.Start = Utils.RotateAboutCenter(beam25.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam25.End = Utils.RotateAboutCenter(beam25.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam25);
					goto IL_214c;
				}
			}
			if (!flag8 && Info.Slope < 3 && Info.Placement < AutoSlopePlacement.Upper)
			{
				var (cornerInfo, _) = value6;
				if (cornerInfo.HasValue && ((AutoSlopeInfo)value6.Item1.Value).Placement > AutoSlopePlacement.Lower)
				{
					AutoSlopeInfo autoSlopeInfo8 = (AutoSlopeInfo)value6.Item1.Value;
					float num53 = 1f / Math.Max(4f - (float)autoSlopeInfo8.Slope, 1f);
					float num54 = 1f / Math.Max((float)autoSlopeInfo8.Slope - 2f, 1f);
					float num55 = ((autoSlopeInfo8.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[autoSlopeInfo8.Slope - 1, (int)autoSlopeInfo8.Placement]) : 0f);
					if (autoSlopeInfo8.Slope > 3)
					{
						_ = HEIGHT_DEPTH_OFFSET[5 - autoSlopeInfo8.Slope, (int)autoSlopeInfo8.Placement];
					}
					if (autoSlopeInfo8.Slope <= 3)
					{
						_ = num54 / 2f;
					}
					float num56 = ((autoSlopeInfo8.Slope > 3) ? num53 : (num53 / 2f));
					Beam beam26 = new Beam();
					beam26.Start = new Vec3f(num17 * num18, num55 * num53 + num56, 0.5f);
					beam26.End = new Vec3f(num17 * num18 + num17, num55 * num53 + num56, 0.5f);
					beam26.Start = Utils.RotateAboutCenter(beam26.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam26.End = Utils.RotateAboutCenter(beam26.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam26);
				}
			}
			goto IL_214c;
		}
		case AutoRoofType.Eave:
		{
			float num21 = 1f / Math.Max(4f - (float)Info.Slope, 1f);
			float num22 = 1f / Math.Max((float)Info.Slope - 2f, 1f);
			float num23 = ((Info.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[Info.Slope - 1, (int)Info.Placement]) : 0f);
			float num24 = ((Info.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - Info.Slope, (int)Info.Placement]) : 0f);
			if (RoofCornerType == AutoSlopeCornerType.None)
			{
				float z5 = 0f;
				float z6 = 1f;
				if (RoofInfo.LeftBeam)
				{
					Beam beam6 = new Beam();
					beam6.Start = new Vec3f(num22 * num24 + num22 / 2f, num23 * num21 + num21 / 2f, z5);
					beam6.End = new Vec3f(num22 * num24 + num22, num23 * num21 + num21, z5);
					beam6.Start = Utils.RotateAboutCenter(beam6.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam6.End = Utils.RotateAboutCenter(beam6.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam6);
				}
				if (RoofInfo.RightBeam)
				{
					Beam beam7 = new Beam();
					beam7.Start = new Vec3f(num22 * num24 + num22 / 2f, num23 * num21 + num21 / 2f, z6);
					beam7.End = new Vec3f(num22 * num24 + num22, num23 * num21 + num21, z6);
					beam7.Start = Utils.RotateAboutCenter(beam7.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam7.End = Utils.RotateAboutCenter(beam7.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam7);
				}
			}
			else if (RoofCornerType == AutoSlopeCornerType.Outer)
			{
				bool flag3 = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW() == BlockFacing.FromCode(CornerInfo?.Direction);
				float num25 = num22 * num24 + num22 / 2f;
				float num26 = num22 * num24 + num22;
				float y = num23 * num21 + num21 / 2f;
				float y2 = num23 * num21 + num21;
				float num27 = num25;
				float num28 = num26;
				if (flag3)
				{
					num27 = 1f - num27;
					num28 = 1f - num28;
				}
				Beam beam8 = new Beam
				{
					Start = new Vec3f(num25, y, num27),
					End = new Vec3f(num26, y2, num28)
				};
				beam8.Start = Utils.RotateAboutCenter(beam8.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam8.End = Utils.RotateAboutCenter(beam8.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam8);
			}
			else if (RoofCornerType == AutoSlopeCornerType.Inner)
			{
				AutoSlopeCornerInfo value4 = CornerInfo.Value;
				bool flag4 = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW() == BlockFacing.FromCode(value4.Direction);
				float z7 = (flag4 ? 0f : 0.5f);
				float z8 = (flag4 ? 0.5f : 1f);
				Cuboidf boundingBox = new Cuboidf(0.5f, 0.5f, z7, 1f, 1f, z8);
				var (vec3f, vec3f2) = Utils.CreateInnerCornerBeam(Info, (AutoSlopeInfo)value4, flag4, boundingBox);
				if (vec3f != null && vec3f2 != null)
				{
					Beam beam9 = new Beam();
					beam9.Start = vec3f.Clone();
					beam9.End = vec3f2.Clone();
					beam9.Start = Utils.RotateAboutCenter(beam9.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam9.End = Utils.RotateAboutCenter(beam9.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam9);
				}
			}
			break;
		}
		case AutoRoofType.Ridge:
			{
				for (int i = 0; i < 4; i++)
				{
					AutoSlopeInfo? autoSlopeInfo = RidgeInfo[i];
					AutoSlopeInfo? autoSlopeInfo2 = RidgeInfo[BlockFacing.ALLFACES[i].GetCCW().Index];
					AutoSlopeInfo? autoSlopeInfo3 = RidgeInfo[BlockFacing.ALLFACES[i].GetCW().Index];
					if (autoSlopeInfo.HasValue)
					{
						AutoSlopeInfo value = autoSlopeInfo.Value;
						float num = 1f / Math.Max(4f - (float)value.Slope, 1f);
						float num2 = 1f / Math.Max((float)value.Slope - 2f, 1f);
						float num3 = ((value.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[value.Slope - 1, (int)value.Placement]) : 0f);
						float num4 = ((value.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - value.Slope, (int)value.Placement]) : 0f);
						if (value.Slope == 5 && value.Placement == AutoSlopePlacement.Middle)
						{
							num /= 2f;
							num2 /= 2f;
							num4 *= 2f;
						}
						float num5 = ((value.Slope > 3) ? num2 : (num2 / 2f));
						float num6 = ((value.Slope > 3) ? num : (num / 2f));
						float num7 = ((value.Slope > 4) ? (1f / 3f) : 0.5f);
						float z = 0f;
						if (value.Slope == 5 && value.Placement == AutoSlopePlacement.Middle && autoSlopeInfo3.HasValue)
						{
							z = 1f / 3f;
							num7 = 0.5f;
						}
						float z2 = ((!autoSlopeInfo3.HasValue) ? 0f : num7);
						if (RidgeRoofInfo[i] == EaveVariant.None || RidgeRoofInfo[i] == EaveVariant.Left)
						{
							Beam beam = new Beam();
							beam.Start = new Vec3f(num2 * num4, num3 * num, z);
							beam.End = new Vec3f(num2 * num4 + num5, num3 * num + num6, z2);
							beam.Start = Utils.RotateAboutCenter(beam.Start, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Opposite.Code));
							beam.End = Utils.RotateAboutCenter(beam.End, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Opposite.Code));
							list.Add(beam);
						}
						if (RidgeRoofInfo[i] == EaveVariant.None || RidgeRoofInfo[i] == EaveVariant.Right)
						{
							Beam beam2 = new Beam();
							if (!autoSlopeInfo2.HasValue && (!RidgeConnectInfo[BlockFacing.ALLFACES[i].GetCCW().Index].Item2.HasValue || RidgeConnectInfo[BlockFacing.ALLFACES[i].GetCCW().Index].Item2?.Slope != value.Slope))
							{
								beam2 = new Beam();
								beam2.Start = new Vec3f(num2 * num4, num3 * num, 1f);
								beam2.End = new Vec3f(num2 * num4 + num5, num3 * num + num6, 1f);
								beam2.Start = Utils.RotateAboutCenter(beam2.Start, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Opposite.Code));
								beam2.End = Utils.RotateAboutCenter(beam2.End, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Opposite.Code));
								list.Add(beam2);
							}
						}
						continue;
					}
					if (!autoSlopeInfo.HasValue && !autoSlopeInfo3.HasValue && RidgeConnectInfo[i].Item1.HasValue && RidgeConnectInfo[i].Item2.HasValue)
					{
						AutoSlopeCornerInfo value2 = RidgeConnectInfo[i].Item1.Value;
						float num8 = 1f / Math.Max(4f - (float)value2.Slope, 1f);
						float num9 = 1f / Math.Max((float)value2.Slope - 2f, 1f);
						float num10 = ((value2.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[value2.Slope - 1, (int)value2.Placement]) : 0f);
						float num11 = ((value2.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - value2.Slope, (int)value2.Placement]) : 0f);
						bool flag = value2.Slope == 5 && value2.Placement == AutoSlopePlacement.Middle;
						if (flag)
						{
							num8 /= 2f;
							num9 /= 2f;
							num11 *= 2f;
						}
						float num12 = ((value2.Slope > 3) ? num9 : (num9 / 2f));
						float num13 = ((value2.Slope > 3) ? num8 : (num8 / 2f));
						float z3 = (flag ? (1f / 3f) : 0f);
						float z4 = ((value2.Slope > 4 && !flag) ? (1f / 3f) : 0.5f);
						Beam beam3 = new Beam();
						beam3.Start = new Vec3f(num9 * num11, num10 * num8, z3);
						beam3.End = new Vec3f(num9 * num11 + num12, num10 * num8 + num13, z4);
						beam3.Start = Utils.RotateAboutCenter(beam3.Start, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Opposite.Code));
						beam3.End = Utils.RotateAboutCenter(beam3.End, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Opposite.Code));
						list.Add(beam3);
					}
					AutoSlopeInfo? autoSlopeInfo4 = autoSlopeInfo2 ?? autoSlopeInfo3 ?? ((AutoSlopeInfo?)RidgeConnectInfo[i].Item1) ?? ((AutoSlopeInfo?)RidgeConnectInfo[i].Item2);
					bool flag2 = false;
					if (autoSlopeInfo3.HasValue)
					{
						flag2 = RidgeRoofInfo[BlockFacing.ALLFACES[i].GetCW().Index] == EaveVariant.Left;
					}
					else if (autoSlopeInfo2.HasValue)
					{
						flag2 = RidgeRoofInfo[BlockFacing.ALLFACES[i].GetCCW().Index] == EaveVariant.Right;
					}
					if (autoSlopeInfo4.HasValue && ((autoSlopeInfo4.HasValue && autoSlopeInfo4.GetValueOrDefault().Slope < 5) || (autoSlopeInfo4.HasValue && autoSlopeInfo4.GetValueOrDefault().Slope == 5 && autoSlopeInfo4.HasValue && autoSlopeInfo4.GetValueOrDefault().Placement == AutoSlopePlacement.Middle)) && !flag2)
					{
						AutoSlopeInfo value3 = autoSlopeInfo4.Value;
						float num14 = ((autoSlopeInfo4.HasValue && autoSlopeInfo4.GetValueOrDefault().Slope == 5 && autoSlopeInfo4.HasValue && autoSlopeInfo4.GetValueOrDefault().Placement == AutoSlopePlacement.Middle) ? 0.5f : (1f / Math.Max(4f - (float)value3.Slope, 1f)));
						_ = 1f / Math.Max((float)value3.Slope - 2f, 1f);
						float num15 = ((value3.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[value3.Slope - 1, (int)value3.Placement]) : 0f);
						float num16 = ((value3.Slope > 3) ? num14 : (num14 / 2f));
						Beam beam4 = new Beam();
						beam4.Start = new Vec3f(0.5f, num15 * num14 + num16, 0.5f);
						beam4.End = new Vec3f(1f, num15 * num14 + num16, 0.5f);
						beam4.Start = Utils.RotateAboutCenter(beam4.Start, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Code));
						beam4.End = Utils.RotateAboutCenter(beam4.End, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Code));
						list.Add(beam4);
					}
				}
				break;
			}
			IL_0ef4:
			beam5.Start = new Vec3f(num17 * num18, num19 * num20, 0f);
			beam5.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 0f);
			beam5.Start = Utils.RotateAboutCenter(beam5.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
			beam5.End = Utils.RotateAboutCenter(beam5.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
			list.Add(beam5);
			goto IL_0f99;
			IL_0f99:
			beam27 = new Beam();
			if (flag7 && Info.Slope < 3)
			{
				beam27.Start = Utils.SolveVectorAtXValue(item, item2, 0f);
				beam27.End = new Vec3f(0f, num35 * num33 + num33, num34 * num36 + num34);
				beam27.Start = Utils.RotateAboutCenter(beam27.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam27.End = Utils.RotateAboutCenter(beam27.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam27);
			}
			else if (Info.Slope == 1 && Info.Slope == CornerInfo?.Slope)
			{
				AutoSlopeCornerInfo? cornerInfo = CornerInfo;
				if (cornerInfo.HasValue && cornerInfo.GetValueOrDefault().Placement == AutoSlopePlacement.Upper && Info.Placement == AutoSlopePlacement.Middle)
				{
					beam27.Start = new Vec3f(0f, num35 * num33, num34 * num36);
					beam27.End = new Vec3f(0f, num35 * num33 + num33, num34 * num36 + num34);
					beam27.Start = Utils.RotateAboutCenter(beam27.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					beam27.End = Utils.RotateAboutCenter(beam27.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
					list.Add(beam27);
				}
			}
			goto IL_11a2;
			IL_11a2:
			if (flag6 && RoofInfo.RightBeam)
			{
				Beam beam28 = new Beam();
				beam28.Start = new Vec3f(num17 * num18, num19 * num20, 1f);
				beam28.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 1f);
				beam28.Start = Utils.RotateAboutCenter(beam28.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam28.End = Utils.RotateAboutCenter(beam28.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam28);
			}
			if (RoofInfo.TopBeam)
			{
				Beam beam29 = new Beam();
				beam29.Start = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 0f);
				beam29.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 1f);
				beam29.Start = Utils.RotateAboutCenter(beam29.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam29.End = Utils.RotateAboutCenter(beam29.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam29);
			}
			if (value5.Slope == 3 || value5.Placement == AutoSlopePlacement.Upper)
			{
				float z13 = (flag6 ? 0f : 1f);
				float z14 = (flag6 ? 0f : 1f);
				float x = 0f;
				float x2 = num17 * num18 + num17;
				Beam beam30 = new Beam();
				beam30.Start = new Vec3f(x, num35 * num33 + num33, z13);
				beam30.End = new Vec3f(x2, num35 * num33 + num33, z14);
				beam30.Start = Utils.RotateAboutCenter(beam30.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam30.End = Utils.RotateAboutCenter(beam30.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam30);
			}
			break;
			IL_214c:
			if (RoofInfo.TopBeam)
			{
				Beam beam31 = new Beam();
				beam31.Start = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 0f);
				beam31.End = new Vec3f(num17 * num18 + num17, num19 * num20 + num20, 1f);
				beam31.Start = Utils.RotateAboutCenter(beam31.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam31.End = Utils.RotateAboutCenter(beam31.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam31);
			}
			break;
		}
		return new Dictionary<string, Beam[]>
		{
			{
				"primary",
				list.ToArray()
			},
			{
				"secondary",
				list2.ToArray()
			}
		};
	}

	private Beam[] GenerateFenceRoofBeams()
	{
		List<Beam> list = new List<Beam>();
		switch (RoofType)
		{
		case AutoRoofType.Standard:
		{
			float num = ((Info.Slope < 3) ? (1f / (float)(4 - Info.Slope)) : 0f);
			float num2 = ((Info.Slope < 3) ? HEIGHT_DEPTH_OFFSET[Info.Slope - 1, (int)Info.Placement] : 0);
			float num3 = ROOF_CONNECT_HEIGHT_OFFSET[Info.Slope - 1];
			num3 += num * num2;
			if (RoofCornerType == AutoSlopeCornerType.None || HasEaveInnerCorner)
			{
				float z = 0f;
				float z2 = 1f;
				if (SideEaveVariant == EaveVariant.Left)
				{
					z2 = 0.5f;
				}
				else if (SideEaveVariant == EaveVariant.Right)
				{
					z = 0.5f;
				}
				Beam beam = new Beam
				{
					Start = new Vec3f(0.5f, num3, z),
					End = new Vec3f(0.5f, num3, z2)
				};
				beam.Start = Utils.RotateAboutCenter(beam.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam.End = Utils.RotateAboutCenter(beam.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam);
			}
			else if (RoofCornerType == AutoSlopeCornerType.Outer)
			{
				bool flag = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW() == BlockFacing.FromCode(CornerInfo?.Direction);
				Beam beam2 = new Beam
				{
					Start = new Vec3f(0.5f, num3, flag ? 0f : 0.5f),
					End = new Vec3f(0.5f, num3, flag ? 0.5f : 1f)
				};
				beam2.Start = Utils.RotateAboutCenter(beam2.Start, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				beam2.End = Utils.RotateAboutCenter(beam2.End, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]));
				list.Add(beam2);
				beam2 = new Beam
				{
					Start = new Vec3f(0.5f, num3, (!flag) ? 0f : 0.5f),
					End = new Vec3f(0.5f, num3, (!flag) ? 0.5f : 1f)
				};
				beam2.Start = Utils.RotateAboutCenter(beam2.Start, RoofBlock.GetBaseRotation(CornerInfo?.Direction));
				beam2.End = Utils.RotateAboutCenter(beam2.End, RoofBlock.GetBaseRotation(CornerInfo?.Direction));
				list.Add(beam2);
			}
			else
			{
				_ = RoofCornerType;
				_ = 2;
			}
			break;
		}
		}
		return list.ToArray();
	}

	private MeshData GenerateBeamMesh(ITesselatorAPI tesselator, string type, string beamType, Beam beam, int i, int snowCovered)
	{
		MeshData[] orCreateBeamMesh = (Owner.Block as RoofBlock).GetOrCreateBeamMesh(tesselator, type, beamType, Frame, snowCovered);
		return BuildBeamMesh(orCreateBeamMesh, beam, i);
	}

	private MeshData BuildBeamMesh(MeshData[] meshDatas, Beam beam, int i)
	{
		float yOffset = -0.125f;
		MeshData meshData = generateMesh(beam.Start, beam.End, BlockFacing.ALLFACES[0], meshDatas, yOffset);
		float x = (float)GameMath.MurmurHash3Mod(-Owner.Pos.X * 100, (Owner.Pos.Y + i) * 100, Owner.Pos.Z * 100, 500) / 500000f;
		float y = (float)GameMath.MurmurHash3Mod((Owner.Pos.Y - i) * 100, -Owner.Pos.Y * 100, Owner.Pos.Z * 100, 500) / 500000f;
		float z = (float)GameMath.MurmurHash3Mod(Owner.Pos.X * 100, (Owner.Pos.Y + i) * 100, -Owner.Pos.Z * 100, 500) / 500000f;
		meshData.Translate(x, y, z);
		return meshData;
	}

	private MeshData GenerateMainMeshData(ITesselatorAPI tesselator)
	{
		AutoRoofType roofType = RoofType;
		if ((uint)roofType <= 1u || roofType != AutoRoofType.Ridge)
		{
			return GenerateStandardMainMeshData(tesselator);
		}
		return GenerateRidgeMainMeshData(tesselator);
	}

	private MeshData TesselateRoofShape(ITesselatorAPI tesselator, ITexPositionSource texSource, Shape shape, string direction, string[] selectiveElements, AutoRoofVariant variant, bool applyShapeTranslation)
	{
		tesselator.TesselateShape("vsroofing", shape, out var modeldata, texSource, new Vec3f(0f, RoofBlock.GetBaseRotation(direction), 0f), GetGlowLevel(), 0, 0, null, selectiveElements);
		if (applyShapeTranslation)
		{
			Vec3f shapeTranslation = RoofBlock.GetShapeTranslation(direction);
			if (shapeTranslation != null)
			{
				modeldata.Translate(shapeTranslation);
			}
		}
		if (variant.Shape.Offset.Length() != 0f)
		{
			Vec3f offset = variant.Shape.Offset.RotatedCopy(RoofBlock.GetBaseRotation(direction));
			modeldata.Translate(offset);
		}
		return modeldata;
	}

	private static void AddPiece(ref MeshData accumulated, MeshData piece)
	{
		if (accumulated == null)
		{
			accumulated = piece;
			return;
		}
		accumulated.AddMeshData(piece);
		piece.Dispose();
	}

	private MeshData GenerateStandardMainMeshData(ITesselatorAPI tesselator)
	{
		List<AutoRoofMaterialCollection> list = MaterialsReadOnly.ToList();
		if (Enumerable.Count(list) > 0 && RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value) && HasSlopeSupport(_roofVariant))
		{
			ICoreClientAPI capi = Owner.Api as ICoreClientAPI;
			ITexPositionSource texSource = new MaterialsTextureSource(capi, list, value, Owner.Pos, SnowCovered);
			bool splitSections = RoofCornerType != AutoSlopeCornerType.None || SideEaveVariant != EaveVariant.None;
			Shape orCreateRoofShape = GetOrCreateRoofShape(capi, value, Info, splitSections, SnowCovered);
			MeshData meshData = TesselateRoofShape(tesselator, texSource, orCreateRoofShape, Owner.Block.Variant["side"], (RoofType == AutoRoofType.Standard) ? GenerateStandardSelectiveElements() : GenerateEaveSelectiveElements(), value, applyShapeTranslation: false);
			if (RoofCornerType == AutoSlopeCornerType.Outer || RoofCornerType == AutoSlopeCornerType.Inner)
			{
				AutoSlopeCornerInfo value2 = CornerInfo.Value;
				Shape shape = ((RoofCornerType == AutoSlopeCornerType.Inner) ? GetOrCreateRoofShape(capi, value, (AutoSlopeInfo)value2, splitSections: true, SnowCovered) : orCreateRoofShape);
				MeshData meshData2 = TesselateRoofShape(tesselator, texSource, shape, value2.Direction, (RoofType == AutoRoofType.Standard) ? GenerateCornerSelectiveElements() : GenerateEaveCornerSelectiveElements(), value, applyShapeTranslation: false);
				meshData.AddMeshData(meshData2);
				meshData2.Dispose();
			}
			else if (RoofCornerType == AutoSlopeCornerType.InnerRidge)
			{
				for (int i = 0; i < 2; i++)
				{
					AutoSlopeCornerInfo? autoSlopeCornerInfo = ((i != 0) ? RidgeCornerInfo?.ccw : RidgeCornerInfo?.cw);
					if (autoSlopeCornerInfo.HasValue)
					{
						AutoSlopeCornerInfo value3 = autoSlopeCornerInfo.Value;
						Shape orCreateRoofShape2 = GetOrCreateRoofShape(capi, value, (AutoSlopeInfo)value3, splitSections: true, SnowCovered);
						BlockFacing blockFacing = BlockFacing.FromCode(Owner.Block.Variant["side"]);
						string direction = ((i == 0) ? blockFacing.GetCW().Code : blockFacing.GetCCW().Code);
						MeshData meshData3 = TesselateRoofShape(tesselator, texSource, orCreateRoofShape2, direction, GenerateCornerInnerRidgeSelectiveElements(value3), value, applyShapeTranslation: true);
						meshData.AddMeshData(meshData3);
						meshData3.Dispose();
					}
				}
			}
			return meshData;
		}
		return null;
	}

	private MeshData GenerateRidgeMainMeshData(ITesselatorAPI tesselator)
	{
		List<AutoRoofMaterialCollection> list = MaterialsReadOnly.ToList();
		if (list.Count > 0 && RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value) && HasSlopeSupport(_roofVariant))
		{
			MeshData accumulated = null;
			ICoreClientAPI capi = Owner.Api as ICoreClientAPI;
			ITexPositionSource texSource = new MaterialsTextureSource(capi, list, value, Owner.Pos, SnowCovered);
			for (int i = 0; i < 4; i++)
			{
				AutoSlopeInfo? autoSlopeInfo = RidgeInfo[BlockFacing.ALLFACES[i].Index];
				if (autoSlopeInfo.HasValue)
				{
					AutoSlopeInfo value2 = RidgeInfo[BlockFacing.ALLFACES[i].Index].Value;
					AutoSlopeInfo? cw = RidgeInfo[BlockFacing.ALLFACES[i].GetCCW().Index];
					AutoSlopeInfo? ccw = RidgeInfo[BlockFacing.ALLFACES[i].GetCW().Index];
					bool splitSections = cw.HasValue || ccw.HasValue || (RidgeRoofInfo[i] > EaveVariant.None && RidgeRoofInfo[i] < EaveVariant.Count);
					Shape orCreateRoofShape = GetOrCreateRoofShape(capi, value, value2, splitSections, SnowCovered);
					string code = BlockFacing.ALLFACES[i].Opposite.Code;
					MeshData piece = TesselateRoofShape(tesselator, texSource, orCreateRoofShape, code, GenerateRidgeSelectiveElements(value2, cw, ccw, RidgeRoofInfo[i]), value, applyShapeTranslation: true);
					AddPiece(ref accumulated, piece);
					continue;
				}
				var (autoSlopeCornerInfo, autoSlopeCornerInfo2) = RidgeConnectInfo[i];
				if (autoSlopeCornerInfo.HasValue)
				{
					AutoSlopeInfo? autoSlopeInfo2 = RidgeInfo[BlockFacing.FromCode(autoSlopeCornerInfo?.Direction).Index];
					if (!autoSlopeInfo2.HasValue)
					{
						AutoSlopeCornerInfo? item = RidgeConnectInfo[BlockFacing.FromCode(autoSlopeCornerInfo?.Direction).Index].Item2;
						string code2 = BlockFacing.FromCode(autoSlopeCornerInfo?.Direction).Opposite.Code;
						Shape orCreateRoofShape2 = GetOrCreateRoofShape(capi, value, (AutoSlopeInfo)autoSlopeCornerInfo.Value, splitSections: true, SnowCovered);
						MeshData piece2 = TesselateRoofShape(tesselator, texSource, orCreateRoofShape2, code2, GenerateRidgeInnerSelectiveElements((AutoSlopeInfo)autoSlopeCornerInfo.Value, (AutoSlopeInfo?)item, alternate: false), value, applyShapeTranslation: true);
						AddPiece(ref accumulated, piece2);
					}
				}
				if (autoSlopeCornerInfo2.HasValue)
				{
					AutoSlopeInfo? autoSlopeInfo3 = RidgeInfo[BlockFacing.FromCode(autoSlopeCornerInfo2?.Direction).Index];
					if (!autoSlopeInfo3.HasValue)
					{
						AutoSlopeCornerInfo? item2 = RidgeConnectInfo[BlockFacing.FromCode(autoSlopeCornerInfo2?.Direction).Index].Item1;
						string code3 = BlockFacing.FromCode(autoSlopeCornerInfo2?.Direction).Opposite.Code;
						Shape orCreateRoofShape3 = GetOrCreateRoofShape(capi, value, (AutoSlopeInfo)autoSlopeCornerInfo2.Value, splitSections: true, SnowCovered);
						MeshData piece3 = TesselateRoofShape(tesselator, texSource, orCreateRoofShape3, code3, GenerateRidgeInnerSelectiveElements((AutoSlopeInfo)autoSlopeCornerInfo2.Value, (AutoSlopeInfo?)item2, alternate: true), value, applyShapeTranslation: true);
						AddPiece(ref accumulated, piece3);
					}
				}
			}
			return accumulated;
		}
		return null;
	}

	private static (float effectiveRows, float effectiveStepSize, float rowOffset, float columnOffset) CalculateCornerBounds(AutoSlopeInfo rowSide, AutoSlopeInfo columnSide, int blockRows, int blockCols)
	{
		float num = (float)blockRows * Math.Max(4f - (float)rowSide.Slope, 1f);
		float item = ((columnSide.Slope > 3) ? ((float)blockCols / (float)(columnSide.Slope - 2)) : ((float)blockCols * (4f - (float)columnSide.Slope))) / num;
		float item2 = 0f;
		if (rowSide.Slope == 1)
		{
			item2 = (float)blockRows * (float)(2 - rowSide.Placement);
		}
		else if (rowSide.Slope == 2)
		{
			item2 = ((rowSide.Placement == AutoSlopePlacement.Upper) ? 0f : ((float)blockRows));
		}
		return (effectiveRows: num, effectiveStepSize: item, rowOffset: item2, columnOffset: columnSide.Slope switch
		{
			1 => (float)columnSide.Placement * (float)blockCols, 
			2 => (columnSide.Placement == AutoSlopePlacement.Lower) ? 0f : ((float)blockCols), 
			4 => (columnSide.Placement == AutoSlopePlacement.Lower) ? 0f : ((0f - (float)blockCols) / 2f), 
			5 => (0f - (float)columnSide.Placement) * (float)blockCols / 3f, 
			_ => 0f, 
		});
	}

	private static int EaveRowCount(int rows)
	{
		if (rows <= 5)
		{
			return rows / 2;
		}
		return rows / 2 + 1;
	}

	private void AddFullStandardSelectiveElements(List<string> elements, AutoRoofVariant roofVariant)
	{
		if (SideEaveVariant == EaveVariant.None)
		{
			elements.Add("main/" + Info.Placement.ToString().ToLower() + "/*");
			return;
		}
		int num = roofVariant.Shape.Rows[Info.Slope - 1];
		int columns = roofVariant.Shape.Columns;
		int num2 = columns / 2;
		int num3 = ((SideEaveVariant != EaveVariant.Left) ? num2 : 0);
		int num4 = ((SideEaveVariant == EaveVariant.Left) ? num2 : columns);
		for (int i = 0; i < num; i++)
		{
			for (int j = num3; j < num4; j++)
			{
				elements.Add($"main/{Info.Placement.ToString().ToLower()}/{i}/{j}/*");
			}
		}
	}

	private string[] GenerateStandardSelectiveElements()
	{
		List<string> list = new List<string>();
		MaterialsReadOnly.ToList();
		if (!RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return list.ToArray();
		}
		switch (RoofCornerType)
		{
		case AutoSlopeCornerType.None:
			AddFullStandardSelectiveElements(list, value);
			break;
		case AutoSlopeCornerType.Outer:
		{
			int num3 = value.Shape.Rows[Info.Slope - 1];
			int columns2 = value.Shape.Columns;
			bool flag2 = BlockFacing.FromCode(CornerInfo?.Direction).GetCW() == BlockFacing.FromCode(Owner.Block.Variant["side"]);
			if (Info.Slope <= 3)
			{
				float num4 = (float)columns2 / (float)num3;
				for (int m = 0; m < num3; m++)
				{
					int num5 = (int)Math.Round((float)(m + 1) * num4);
					if (flag2)
					{
						for (int n = 0; n <= num5; n++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{m}/{n}/*");
						}
					}
					else
					{
						for (int num6 = Math.Max(columns2 - num5 - 1, 0); num6 < columns2; num6++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{m}/{num6}/*");
						}
					}
				}
				break;
			}
			float num7 = (float)columns2 / ((float)num3 * (float)(Info.Slope - 2));
			for (int num8 = 0; num8 < num3; num8++)
			{
				int num9 = (int)Math.Round((float)(num8 + 1) * num7 + (float)(2 - Info.Placement) * (float)columns2 / (float)(8 - Info.Slope));
				if (flag2)
				{
					for (int num10 = 0; num10 <= num9; num10++)
					{
						list.Add($"main/{Info.Placement.ToString().ToLower()}/{num8}/{num10}/*");
					}
				}
				else
				{
					for (int num11 = Math.Max(columns2 - num9 - 1, 0); num11 < columns2; num11++)
					{
						list.Add($"main/{Info.Placement.ToString().ToLower()}/{num8}/{num11}/*");
					}
				}
			}
			break;
		}
		case AutoSlopeCornerType.Inner:
		{
			if (HasEaveInnerCorner)
			{
				AddFullStandardSelectiveElements(list, value);
				break;
			}
			AutoSlopeCornerInfo value3 = CornerInfo.Value;
			int num12 = value.Shape.Rows[Info.Slope - 1];
			int columns3 = value.Shape.Columns;
			bool flag3 = BlockFacing.FromCode(value3.Direction).GetCW() == BlockFacing.FromCode(Owner.Block.Variant["side"]);
			(float effectiveRows, float effectiveStepSize, float rowOffset, float columnOffset) tuple2 = CalculateCornerBounds(Info, (AutoSlopeInfo)value3, num12, columns3);
			float item7 = tuple2.effectiveRows;
			float item8 = tuple2.effectiveStepSize;
			float item9 = tuple2.rowOffset;
			float item10 = tuple2.columnOffset;
			for (int num13 = 0; num13 < num12; num13++)
			{
				int num14 = Math.Clamp((int)Math.Round(item8 * (item7 - (float)num13 - item9) - item10, 0), 0, columns3);
				int num15 = (flag3 ? (columns3 - num14) : 0);
				for (int num16 = num15; num16 < num15 + num14; num16++)
				{
					list.Add($"main/{Info.Placement.ToString().ToLower()}/{num13}/{num16}/*");
				}
			}
			break;
		}
		case AutoSlopeCornerType.InnerRidge:
		{
			for (int i = 0; i < 2; i++)
			{
				AutoSlopeCornerInfo? autoSlopeCornerInfo = ((i != 0) ? RidgeCornerInfo?.ccw : RidgeCornerInfo?.cw);
				if (!autoSlopeCornerInfo.HasValue)
				{
					continue;
				}
				AutoSlopeCornerInfo value2 = autoSlopeCornerInfo.Value;
				int num = value.Shape.Rows[Info.Slope - 1];
				int columns = value.Shape.Columns;
				bool flag = i == 1;
				(float effectiveRows, float effectiveStepSize, float rowOffset, float columnOffset) tuple = CalculateCornerBounds(Info, (AutoSlopeInfo)value2, num, columns);
				float item = tuple.effectiveRows;
				float item2 = tuple.effectiveStepSize;
				float item3 = tuple.rowOffset;
				float item4 = tuple.columnOffset;
				for (int j = 0; j < num; j++)
				{
					int num2 = (int)Math.Round(item2 * (item - (float)j - item3) - item4, 0);
					if (flag)
					{
						for (int k = columns - num2; k < columns; k++)
						{
							string item5 = $"main/{Info.Placement.ToString().ToLower()}/{j}/{k}/*";
							if (!list.Contains(item5))
							{
								list.Add(item5);
							}
						}
						continue;
					}
					for (int l = 0; l < num2; l++)
					{
						string item6 = $"main/{Info.Placement.ToString().ToLower()}/{j}/{l}/*";
						if (!list.Contains(item6))
						{
							list.Add(item6);
						}
					}
				}
			}
			break;
		}
		}
		return list.ToArray();
	}

	private string[] GenerateEaveSelectiveElements()
	{
		List<string> list = new List<string>();
		MaterialsReadOnly.ToList();
		if (!RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return list.ToArray();
		}
		int num = value.Shape.Rows[Info.Slope - 1];
		int columns = value.Shape.Columns;
		int num2 = ((num > 5) ? (num / 2 + 1) : (num / 2));
		switch (RoofCornerType)
		{
		case AutoSlopeCornerType.None:
		{
			for (int num13 = 0; num13 < num2; num13++)
			{
				if (SideEaveVariant == EaveVariant.None)
				{
					list.Add($"main/{Info.Placement.ToString().ToLower()}/{num13}/*");
					continue;
				}
				int num14 = columns / 2;
				int num15 = ((SideEaveVariant != EaveVariant.Left) ? num14 : 0);
				int num16 = ((SideEaveVariant == EaveVariant.Left) ? num14 : columns);
				for (int num17 = num15; num17 < num16; num17++)
				{
					list.Add($"main/{Info.Placement.ToString().ToLower()}/{num13}/{num17}/*");
				}
			}
			break;
		}
		case AutoSlopeCornerType.Outer:
		{
			bool flag2 = BlockFacing.FromCode(CornerInfo?.Direction).GetCW() == BlockFacing.FromCode(Owner.Block.Variant["side"]);
			if (Info.Slope <= 3)
			{
				float num7 = columns / num2;
				for (int k = 0; k < num2; k++)
				{
					int num8 = (int)Math.Round((float)(k + 1) * num7 / 2f);
					if (flag2)
					{
						for (int l = 0; l <= num8; l++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{k}/{l}/*");
						}
					}
					else
					{
						for (int m = Math.Max(columns - num8 - 1, 0); m < columns; m++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{k}/{m}/*");
						}
					}
				}
				break;
			}
			float num9 = (float)columns / ((float)num2 * (float)(Info.Slope - 2));
			for (int n = 0; n < num2; n++)
			{
				int num10 = (int)Math.Round((float)(n + 1) * num9 / ((float)Info.Slope - 2f));
				if (flag2)
				{
					for (int num11 = 0; num11 <= num10; num11++)
					{
						list.Add($"main/{Info.Placement.ToString().ToLower()}/{n}/{num11}/*");
					}
				}
				else
				{
					for (int num12 = Math.Max(columns - num10 - 1, 0); num12 < columns; num12++)
					{
						list.Add($"main/{Info.Placement.ToString().ToLower()}/{n}/{num12}/*");
					}
				}
			}
			break;
		}
		case AutoSlopeCornerType.Inner:
		{
			AutoSlopeCornerInfo value2 = CornerInfo.Value;
			bool flag = BlockFacing.FromCode(value2.Direction).GetCW() == BlockFacing.FromCode(Owner.Block.Variant["side"]);
			(float effectiveRows, float effectiveStepSize, float rowOffset, float columnOffset) tuple = CalculateCornerBounds(Info, (AutoSlopeInfo)value2, num, columns);
			float item = tuple.effectiveRows;
			float item2 = tuple.effectiveStepSize;
			float item3 = tuple.rowOffset;
			float item4 = tuple.columnOffset;
			int num3 = columns / 2;
			int num4;
			int num5;
			switch (SideEaveVariant)
			{
			default:
				num4 = 0;
				num5 = columns;
				break;
			case EaveVariant.Left:
				num4 = 0;
				num5 = num3;
				break;
			case EaveVariant.Right:
				num4 = num3;
				num5 = columns;
				break;
			}
			for (int i = 0; i < num2; i++)
			{
				float num6 = item2 * (item - (float)i - item3);
				for (int j = num4; j < num5; j++)
				{
					if (flag)
					{
						if ((float)j >= (float)columns - num6 + item4)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{i}/{j}/*");
						}
					}
					else if ((float)j < num6 - item4)
					{
						list.Add($"main/{Info.Placement.ToString().ToLower()}/{i}/{j}/*");
					}
				}
			}
			break;
		}
		}
		return list.ToArray();
	}

	private string[] GenerateCornerSelectiveElements()
	{
		return RoofType switch
		{
			AutoRoofType.Eave => GenerateEaveCornerSelectiveElements(), 
			AutoRoofType.Ridge => Array.Empty<string>(), 
			_ => GenerateStandardCornerSelectiveElements(), 
		};
	}

	private string[] GenerateStandardCornerSelectiveElements()
	{
		List<string> list = new List<string>();
		MaterialsReadOnly.ToList();
		if (!RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return list.ToArray();
		}
		if (RoofCornerType == AutoSlopeCornerType.Outer)
		{
			int num = value.Shape.Rows[Info.Slope - 1];
			int columns = value.Shape.Columns;
			bool flag = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCW() == BlockFacing.FromCode(CornerInfo?.Direction);
			if (Info.Slope <= 3)
			{
				float num2 = (float)columns / (float)num;
				for (int i = 0; i < num; i++)
				{
					int num3 = (int)Math.Round((float)(i + 1) * num2);
					if (flag)
					{
						for (int j = 0; j <= num3; j++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{i}/{j}/*");
						}
					}
					else
					{
						for (int k = Math.Max(columns - num3 - 1, 0); k < columns; k++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{i}/{k}/*");
						}
					}
				}
			}
			else
			{
				float num4 = (float)columns / ((float)num * (float)(Info.Slope - 2));
				for (int l = 0; l < num; l++)
				{
					int num5 = (int)Math.Round((float)(l + 1) * num4 + (float)(2 - Info.Placement) * (float)columns / (float)(8 - Info.Slope));
					if (flag)
					{
						for (int m = 0; m <= num5; m++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{l}/{m}/*");
						}
					}
					else
					{
						for (int n = Math.Max(columns - num5 - 1, 0); n < columns; n++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{l}/{n}/*");
						}
					}
				}
			}
		}
		else if (RoofCornerType == AutoSlopeCornerType.Inner)
		{
			AutoSlopeCornerInfo value2 = CornerInfo.Value;
			int num6 = value.Shape.Rows[value2.Slope - 1];
			int columns2 = value.Shape.Columns;
			bool flag2 = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCW() == BlockFacing.FromCode(value2.Direction);
			(float effectiveRows, float effectiveStepSize, float rowOffset, float columnOffset) tuple = CalculateCornerBounds((AutoSlopeInfo)value2, Info, num6, columns2);
			float item = tuple.effectiveRows;
			float item2 = tuple.effectiveStepSize;
			float item3 = tuple.rowOffset;
			float item4 = tuple.columnOffset;
			int num7 = (HasEaveInnerCorner ? EaveRowCount(num6) : num6);
			for (int num8 = 0; num8 < num7; num8++)
			{
				int num9 = (int)Math.Round(item2 * (item - (float)num8 - item3) - item4, 0);
				if (flag2)
				{
					for (int num10 = columns2 - num9; num10 < columns2; num10++)
					{
						list.Add($"main/{value2.Placement.ToString().ToLower()}/{num8}/{num10}/*");
					}
				}
				else
				{
					for (int num11 = 0; num11 < num9; num11++)
					{
						list.Add($"main/{value2.Placement.ToString().ToLower()}/{num8}/{num11}/*");
					}
				}
			}
		}
		return list.ToArray();
	}

	private string[] GenerateEaveCornerSelectiveElements()
	{
		List<string> list = new List<string>();
		MaterialsReadOnly.ToList();
		if (!RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return list.ToArray();
		}
		if (RoofCornerType == AutoSlopeCornerType.Outer)
		{
			int num = value.Shape.Rows[Info.Slope - 1];
			int columns = value.Shape.Columns;
			int num2 = ((num > 5) ? (num / 2 + 1) : (num / 2));
			bool flag = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCW() == BlockFacing.FromCode(CornerInfo?.Direction);
			if (Info.Slope <= 3)
			{
				float num3 = columns / num2;
				for (int i = 0; i < num2; i++)
				{
					int num4 = (int)Math.Round((float)(i + 1) * num3 / 2f);
					if (flag)
					{
						for (int j = 0; j <= num4; j++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{i}/{j}/*");
						}
					}
					else
					{
						for (int k = Math.Max(columns - num4 - 1, 0); k < columns; k++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{i}/{k}/*");
						}
					}
				}
			}
			else
			{
				float num5 = (float)columns / ((float)num2 * (float)(Info.Slope - 2));
				for (int l = 0; l < num2; l++)
				{
					int num6 = (int)Math.Round((float)(l + 1) * num5 / ((float)Info.Slope - 2f));
					if (flag)
					{
						for (int m = 0; m <= num6; m++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{l}/{m}/*");
						}
					}
					else
					{
						for (int n = Math.Max(columns - num6 - 1, 0); n < columns; n++)
						{
							list.Add($"main/{Info.Placement.ToString().ToLower()}/{l}/{n}/*");
						}
					}
				}
			}
		}
		else if (RoofCornerType == AutoSlopeCornerType.Inner)
		{
			AutoSlopeCornerInfo value2 = CornerInfo.Value;
			float num7 = value.Shape.Rows[value2.Slope - 1];
			int num8 = (((int)num7 > 5) ? ((int)num7 / 2 + 1) : ((int)num7 / 2));
			float num9 = value.Shape.Columns;
			bool flag2 = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCW() == BlockFacing.FromCode(value2.Direction);
			(float effectiveRows, float effectiveStepSize, float rowOffset, float columnOffset) tuple = CalculateCornerBounds((AutoSlopeInfo)value2, Info, (int)num7, (int)num9);
			float item = tuple.effectiveRows;
			float item2 = tuple.effectiveStepSize;
			float item3 = tuple.rowOffset;
			float item4 = tuple.columnOffset;
			int num10 = (int)num9 / 2;
			int num11;
			int num12;
			switch (value2.SideEaveVariant)
			{
			default:
				num11 = 0;
				num12 = (int)num9;
				break;
			case EaveVariant.Left:
				num11 = 0;
				num12 = num10;
				break;
			case EaveVariant.Right:
				num11 = num10;
				num12 = (int)num9;
				break;
			}
			for (int num13 = 0; num13 < num8; num13++)
			{
				float num14 = item2 * (item - (float)num13 - item3);
				for (int num15 = num11; num15 < num12; num15++)
				{
					if (flag2)
					{
						if (num15 >= (int)(num9 - num14 + item4))
						{
							list.Add($"main/{value2.Placement.ToString().ToLower()}/{num13}/{num15}/*");
						}
					}
					else if (num15 <= (int)(num14 - item4))
					{
						list.Add($"main/{value2.Placement.ToString().ToLower()}/{num13}/{num15}/*");
					}
				}
			}
		}
		return list.ToArray();
	}

	private string[] GenerateRidgeSelectiveElements(AutoSlopeInfo info, AutoSlopeInfo? cw, AutoSlopeInfo? ccw, EaveVariant sideVariant)
	{
		List<string> list = new List<string>();
		MaterialsReadOnly.ToList();
		if (!RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return list.ToArray();
		}
		float num = value.Shape.Rows[info.Slope - 1];
		float num2 = value.Shape.Columns;
		float num3 = ((info.Slope > 3) ? (num2 / (num * (float)(info.Slope - 2))) : (num2 / num));
		float num4 = ((info.Slope == 5 && info.Placement == AutoSlopePlacement.Lower) ? (num2 / 6f) : 0f);
		int num5 = ((info.Slope <= 3) ? ((int)(num / 2f)) : 0);
		if (info.Slope == 5 && info.Placement == AutoSlopePlacement.Middle)
		{
			num5 = (int)(num / 2f);
		}
		for (int i = num5; (float)i < num; i++)
		{
			if (!cw.HasValue && !ccw.HasValue && sideVariant == EaveVariant.None)
			{
				list.Add($"main/{info.Placement.ToString().ToLower()}/{i}/*");
				continue;
			}
			for (int j = 0; (float)j < num2; j++)
			{
				int num6 = i - num5;
				float num7 = 0f;
				float num8 = num2;
				switch (sideVariant)
				{
				case EaveVariant.Left:
					num8 = (num2 - 1f) / 2f;
					break;
				case EaveVariant.Right:
					num7 = num2 / 2f;
					break;
				}
				int num9 = (int)Math.Round(num4 + (float)(num6 + 1) * num3);
				int num10 = (int)(num2 / 2f) + num9;
				int num11 = (int)num2 - 1 - num10;
				float num12 = ((!ccw.HasValue) ? num7 : ((float)num11));
				float num13 = ((!cw.HasValue) ? num8 : ((float)num10));
				if (j >= (int)num12 && j <= (int)num13)
				{
					list.Add($"main/{info.Placement.ToString().ToLower()}/{i}/{j}/*");
				}
			}
		}
		return list.ToArray();
	}

	private string[] GenerateRidgeInnerSelectiveElements(AutoSlopeInfo info, AutoSlopeInfo? secondary, bool alternate)
	{
		List<string> list = new List<string>();
		MaterialsReadOnly.ToList();
		if (!RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return list.ToArray();
		}
		float num = value.Shape.Rows[info.Slope - 1];
		int columns = value.Shape.Columns;
		float num2 = (float)columns / 2f;
		float num3 = ((info.Slope > 3) ? (num2 / (num * 2f)) : (num2 / num));
		int num4 = ((info.Slope <= 3) ? ((int)(num / 2f)) : 0);
		int num5 = (alternate ? ((int)num2) : 0);
		int num6 = (alternate ? columns : ((int)num2));
		if (info.Slope == 5 && info.Placement == AutoSlopePlacement.Middle)
		{
			num4 = (int)(num / 2f);
		}
		for (int i = num4; (float)i < num; i++)
		{
			int num7 = i - num4;
			if (alternate)
			{
				num5 += (int)Math.Round(num3 * (float)num7, 0);
			}
			else
			{
				num6 -= (int)Math.Round(num3 * (float)num7);
			}
			for (int j = num5; j < num6; j++)
			{
				list.Add($"main/{info.Placement.ToString().ToLower()}/{i}/{j}/*");
			}
		}
		return list.ToArray();
	}

	private string[] GenerateCornerInnerRidgeSelectiveElements(AutoSlopeCornerInfo cornerInfo)
	{
		List<string> list = new List<string>();
		MaterialsReadOnly.ToList();
		if (!RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return list.ToArray();
		}
		int num = value.Shape.Rows[cornerInfo.Slope - 1];
		int columns = value.Shape.Columns;
		int num2 = ((cornerInfo.Slope <= 3 || IsSlope5SecondPiece((AutoSlopeInfo)cornerInfo)) ? (num / 2) : 0);
		bool flag = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW() == BlockFacing.FromCode(cornerInfo.Direction);
		(float effectiveRows, float effectiveStepSize, float rowOffset, float columnOffset) tuple = CalculateCornerBounds((AutoSlopeInfo)cornerInfo, Info, num, columns);
		float item = tuple.effectiveRows;
		float item2 = tuple.effectiveStepSize;
		float item3 = tuple.rowOffset;
		float item4 = tuple.columnOffset;
		for (int i = num2; i < num; i++)
		{
			int num3 = (int)Math.Round(item2 * (item - (float)i - item3) - item4, 0);
			if (flag)
			{
				for (int j = columns - num3; j < columns; j++)
				{
					string item5 = $"main/{cornerInfo.Placement.ToString().ToLower()}/{i}/{j}/*";
					if (!list.Contains(item5))
					{
						list.Add(item5);
					}
				}
				continue;
			}
			for (int k = 0; k < num3; k++)
			{
				string item6 = $"main/{cornerInfo.Placement.ToString().ToLower()}/{i}/{k}/*";
				if (!list.Contains(item6))
				{
					list.Add(item6);
				}
			}
		}
		return list.ToArray();
	}

	private static (int depthStep, int heightStep, int stepSize, float startDepth, float startHeight) CalculateChiselStepParams(AutoSlopeInfo info, int factor)
	{
		int item = Math.Max(4 - info.Slope, 1) * factor;
		int item2 = Math.Max(info.Slope - 2, 1) * factor;
		int item3 = Math.Abs(info.Slope - 3) + 1;
		float item4 = COL_DEPTH_HEIGHT_OFFSET[info.Slope - 1, (int)info.Placement].DEPTH * 16f;
		float item5 = COL_DEPTH_HEIGHT_OFFSET[info.Slope - 1, (int)info.Placement].HEIGHT * 16f;
		return (depthStep: item, heightStep: item2, stepSize: item3, startDepth: item4, startHeight: item5);
	}

	private static (float x1, float x2, float y1, float y2) CalculateChiselStepBox(AutoSlopeInfo info, int j, int depthStep, int heightStep, float startDepth, float startHeight, int factor, int stepSize, float depthCap)
	{
		float item = ((info.Slope <= 3) ? ((float)(j * depthStep) / 16f) : (((float)(j * depthStep) + startDepth) / 16f));
		float num;
		if (info.Slope <= 3)
		{
			num = depthCap;
		}
		else
		{
			num = ((j == (16 / factor - 1) / stepSize) ? depthCap : (((float)(j * depthStep + depthStep) + startDepth) / 16f));
		}
		float item2 = ((info.Slope <= 3) ? (((float)(j * heightStep) + ((j == 0) ? 0f : startHeight)) / 16f) : 0f);
		float num2 = ((info.Slope <= 3) ? (((float)(j * heightStep + heightStep) + startHeight) / 16f) : ((float)(j * heightStep + heightStep) / 16f));
		if (info.Slope > 3)
		{
			float val = (depthCap * 16f - startDepth) * (float)heightStep / (float)depthStep / 16f;
			num = Math.Min(num, depthCap);
			num2 = Math.Min(num2, val);
		}
		return (x1: item, x2: num, y1: item2, y2: num2);
	}

	public Cuboidf[] GenerateChiselBoxes()
	{
		List<Cuboidf> list = new List<Cuboidf>();
		switch (RoofType)
		{
		case AutoRoofType.Standard:
		case AutoRoofType.Eave:
		{
			int num6 = ((RoofCornerType == AutoSlopeCornerType.Inner && !HasEaveInnerCorner) ? 3 : 2);
			(int depthStep, int heightStep, int stepSize, float startDepth, float startHeight) tuple4 = CalculateChiselStepParams(Info, num6);
			int item6 = tuple4.depthStep;
			int item7 = tuple4.heightStep;
			int item8 = tuple4.stepSize;
			float item9 = tuple4.startDepth;
			float item10 = tuple4.startHeight;
			bool flag = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW() == BlockFacing.FromCode(CornerInfo?.Direction);
			int num7 = ((RoofType == AutoRoofType.Eave) ? (16 / num6 / 2) : 0);
			int num8 = ((RoofType == AutoRoofType.Eave) ? (16 / num6 / 2 / item8) : 0);
			while (num7 < 16 / num6)
			{
				(float x1, float x2, float y1, float y2) tuple5 = CalculateChiselStepBox(Info, num8, item6, item7, item9, item10, num6, item8, 1f);
				float item11 = tuple5.x1;
				float x = tuple5.x2;
				float item12 = tuple5.y1;
				float item13 = tuple5.y2;
				float z3 = 0f;
				float z4 = 1f;
				if (RoofCornerType == AutoSlopeCornerType.Outer)
				{
					if (Info.Slope > 3)
					{
						x = 1f;
					}
					if (flag)
					{
						z4 = ((Info.Slope <= 3) ? (1f - item11) : (1f - item11));
					}
					else
					{
						z3 = ((Info.Slope <= 3) ? item11 : item11);
					}
				}
				else if (SideEaveVariant == EaveVariant.Left)
				{
					z4 = 0.5f;
				}
				else if (SideEaveVariant == EaveVariant.Right)
				{
					z3 = 0.5f;
				}
				Cuboidf cuboidf2 = new Cuboidf(item11, item12, z3, x, item13, z4);
				list.Add(cuboidf2.RotatedCopy(0f, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]), 0f, new Vec3d(0.5, 0.5, 0.5)).ClampTo(new Vec3f(0f, 0f, 0f), new Vec3f(1f, 1f, 1f)));
				num7 += item8;
				num8++;
			}
			if (RoofCornerType == AutoSlopeCornerType.Inner && !HasEaveInnerCorner)
			{
				AutoSlopeInfo info = (AutoSlopeInfo)CornerInfo.Value;
				(int depthStep, int heightStep, int stepSize, float startDepth, float startHeight) tuple6 = CalculateChiselStepParams(info, 3);
				int item14 = tuple6.depthStep;
				int item15 = tuple6.heightStep;
				int item16 = tuple6.stepSize;
				float item17 = tuple6.startDepth;
				float item18 = tuple6.startHeight;
				int num9 = ((RoofType == AutoRoofType.Eave) ? 2 : 0);
				int num10 = ((RoofType == AutoRoofType.Eave) ? (2 / item16) : 0);
				while (num9 < 5)
				{
					(float x1, float x2, float y1, float y2) tuple7 = CalculateChiselStepBox(info, num10, item14, item15, item17, item18, 3, item16, 1f);
					float item19 = tuple7.x1;
					float item20 = tuple7.x2;
					float item21 = tuple7.y1;
					float item22 = tuple7.y2;
					float z5 = 0f;
					float z6 = 1f;
					Cuboidf cuboidf3 = new Cuboidf(item19, item21, z5, item20, item22, z6);
					list.Add(cuboidf3.RotatedCopy(0f, RoofBlock.GetBaseRotation(CornerInfo?.Direction), 0f, new Vec3d(0.5, 0.5, 0.5)).ClampTo(new Vec3f(0f, 0f, 0f), new Vec3f(1f, 1f, 1f)));
					num9 += item16;
					num10++;
				}
			}
			break;
		}
		case AutoRoofType.Ridge:
		{
			int num = 2;
			for (int i = 0; i < 4; i++)
			{
				if (RidgeInfo[i].HasValue)
				{
					AutoSlopeInfo value = RidgeInfo[i].Value;
					AutoSlopeInfo? autoSlopeInfo = RidgeInfo[BlockFacing.ALLFACES[i].GetCCW().Index];
					AutoSlopeInfo? autoSlopeInfo2 = RidgeInfo[BlockFacing.ALLFACES[i].GetCW().Index];
					(int depthStep, int heightStep, int stepSize, float startDepth, float startHeight) tuple = CalculateChiselStepParams(value, num);
					int item = tuple.depthStep;
					int item2 = tuple.heightStep;
					int item3 = tuple.stepSize;
					float item4 = tuple.startDepth;
					float item5 = tuple.startHeight;
					int num2 = 0;
					int num3 = 0;
					while (num2 < 16 / num)
					{
						var (num4, num5, y, y2) = CalculateChiselStepBox(value, num3, item, item2, item4, item5, num, item3, 0.5f);
						if (num4 >= num5)
						{
							break;
						}
						float z = 0f;
						float z2 = 1f;
						if (autoSlopeInfo.HasValue)
						{
							z2 = 1f - num4;
						}
						if (autoSlopeInfo2.HasValue)
						{
							z = num4;
						}
						if (RidgeRoofInfo[i] == EaveVariant.Left)
						{
							z2 = 0.5f;
						}
						else if (RidgeRoofInfo[i] == EaveVariant.Right)
						{
							z = 0.5f;
						}
						Cuboidf cuboidf = new Cuboidf(num4, y, z, num5, y2, z2);
						list.Add(cuboidf.RotatedCopy(0f, RoofBlock.GetBaseRotation(BlockFacing.ALLFACES[i].Opposite.Code), 0f, new Vec3d(0.5, 0.5, 0.5)).ClampTo(new Vec3f(0f, 0f, 0f), new Vec3f(1f, 1f, 1f)));
						if (value.Slope < 4 && num2 >= 16 / num / 2 / (4 - value.Slope))
						{
							break;
						}
						num2 += item3;
						num3++;
					}
				}
				else
				{
					var (connect, connect2) = RidgeConnectInfo[i];
					AddRidgeConnectChiselBoxes(list, connect, 0f, 0.5f, num);
					AddRidgeConnectChiselBoxes(list, connect2, 0.5f, 1f, num);
				}
			}
			if (list.Count == 0)
			{
				list.Add(Cuboidf.Default());
			}
			break;
		}
		}
		foreach (Cuboidf item23 in list)
		{
			item23.X1 = Utils.ZeroClamp(Utils.Snap01(item23.X1));
			item23.X2 = Utils.ZeroClamp(Utils.Snap01(item23.X2));
			item23.Y1 = Utils.ZeroClamp(Utils.Snap01(item23.Y1));
			item23.Y2 = Utils.ZeroClamp(Utils.Snap01(item23.Y2));
			item23.Z1 = Utils.ZeroClamp(Utils.Snap01(item23.Z1));
			item23.Z2 = Utils.ZeroClamp(Utils.Snap01(item23.Z2));
		}
		return list.ToArray();
	}

	private void AddRidgeConnectChiselBoxes(List<Cuboidf> cols, AutoSlopeCornerInfo? connect, float z1, float z2, int factor)
	{
		if (!connect.HasValue)
		{
			return;
		}
		AutoSlopeInfo? autoSlopeInfo = RidgeInfo[BlockFacing.FromCode(connect?.Direction).Index];
		if (autoSlopeInfo.HasValue)
		{
			return;
		}
		AutoSlopeInfo info = (AutoSlopeInfo)connect.Value;
		string code = BlockFacing.FromCode(connect?.Direction).Opposite.Code;
		(int depthStep, int heightStep, int stepSize, float startDepth, float startHeight) tuple = CalculateChiselStepParams(info, factor);
		int item = tuple.depthStep;
		int item2 = tuple.heightStep;
		int item3 = tuple.stepSize;
		float item4 = tuple.startDepth;
		float item5 = tuple.startHeight;
		int num = 0;
		int num2 = 0;
		while (num < 16 / factor)
		{
			var (num3, num4, y, y2) = CalculateChiselStepBox(info, num2, item, item2, item4, item5, factor, item3, 0.5f);
			if (!(num3 >= num4))
			{
				Cuboidf cuboidf = new Cuboidf(num3, y, z1, num4, y2, z2);
				cols.Add(cuboidf.RotatedCopy(0f, RoofBlock.GetBaseRotation(code), 0f, new Vec3d(0.5, 0.5, 0.5)).ClampTo(new Vec3f(0f, 0f, 0f), new Vec3f(1f, 1f, 1f)));
				if (info.Slope >= 4 || num < 16 / factor / 2 / (4 - info.Slope))
				{
					num += item3;
					num2++;
					continue;
				}
				break;
			}
			break;
		}
	}

	private string CollectibleRecipeIdentifier(CollectibleObject collectible, CollectibleObject offhand = null)
	{
		if (collectible == null)
		{
			return "none";
		}
		IReadOnlyList<AutoRoofMaterialCollection> materialsReadOnly = MaterialsReadOnly;
		int num = materialsReadOnly?.Count ?? 0;
		foreach (var (result, autoRoofVariant2) in RoofBlock.AutoRoofVariants)
		{
			if (autoRoofVariant2.Materials != null && autoRoofVariant2.Materials.Length == num + 1 && RoofBlock.MatchesHistoryUpTo(autoRoofVariant2, materialsReadOnly, num) && RoofBlock.MatchesPrimaryAt(autoRoofVariant2, collectible, num, offhand))
			{
				return result;
			}
		}
		return "none";
	}

	public bool CanAddMaterial(CollectibleObject collectible, CollectibleObject offhand)
	{
		return CollectibleRecipeIdentifier(collectible, offhand) != "none";
	}

	public bool OnCollectibleInteraction(IPlayer byPlayer, CollectibleObject collectible)
	{
		string text = CollectibleRecipeIdentifier(collectible, byPlayer.InventoryManager.OffhandHotbarSlot?.Itemstack?.Collectible);
		if (text != "none")
		{
			List<AutoRoofMaterialCollection> list = MaterialsReadOnly.ToList();
			AutoRoofVariant autoRoofVariant = RoofBlock.AutoRoofVariants[text];
			AutoRoofMaterialInfoCollection autoRoofMaterialInfoCollection = autoRoofVariant.Materials[list.Count];
			if (autoRoofVariant.Offhand != null && byPlayer.InventoryManager.OffhandHotbarSlot?.Itemstack == null)
			{
				(Owner.Api as ICoreClientAPI)?.TriggerIngameError(this, "missing-item", Lang.Get("vsroofing:missing-item"));
				return false;
			}
			bool flag = false;
			if (autoRoofVariant.Offhand != null)
			{
				EnumTool? tool = autoRoofVariant.Offhand.Tool;
				if (tool.HasValue)
				{
					flag = autoRoofVariant.Offhand.Tool == byPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible?.Tool;
				}
				else if (autoRoofVariant.Offhand.Material != null)
				{
					AssetLocation[] code = autoRoofVariant.Offhand.Material.Code;
					for (int i = 0; i < code.Length; i++)
					{
						if (flag = WildcardUtil.Match(code[i], byPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.Collectible.Code))
						{
							if (autoRoofVariant.Offhand.Material.Quantity <= 0 || byPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.StackSize >= autoRoofVariant.Offhand.Material.Quantity)
							{
								break;
							}
							(Owner.Api as ICoreClientAPI)?.TriggerIngameError(this, "missing-item", Lang.Get("vsroofing:missing-item-quantity"));
							return false;
						}
					}
				}
				if (!flag)
				{
					(Owner.Api as ICoreClientAPI)?.TriggerIngameError(this, "wrong-item", Lang.Get("vsroofing:wrong-item"));
					return false;
				}
			}
			if (byPlayer.InventoryManager.ActiveHotbarSlot?.Itemstack?.StackSize < autoRoofMaterialInfoCollection.Primary.Quantity)
			{
				(Owner.Api as ICoreClientAPI)?.TriggerIngameError(this, "missing-material", Lang.Get("vsroofing:missing-material"));
				return false;
			}
			AutoRoofMaterialCollection materialCollection = new AutoRoofMaterialCollection();
			materialCollection.Primary = new ItemStack(collectible, autoRoofMaterialInfoCollection.Primary.Quantity);
			materialCollection.Additional = new List<ItemStack>();
			if (autoRoofVariant.Offhand != null)
			{
				EnumTool? tool2 = autoRoofVariant.Offhand.Tool;
				if (tool2.HasValue)
				{
					materialCollection.OffhandTool = autoRoofVariant.Offhand.Tool;
				}
				else if (autoRoofVariant.Offhand.Material != null)
				{
					materialCollection.OffhandCollectible = byPlayer.InventoryManager.OffhandHotbarSlot.Itemstack.GetEmptyClone();
					materialCollection.OffhandCollectible.StackSize = autoRoofVariant.Offhand.Material.Quantity;
				}
			}
			List<(ItemSlot slot, int qty)> slots = new List<(ItemSlot, int)>();
			foreach (AutoRoofMaterialInfo mat in autoRoofMaterialInfoCollection.Additional)
			{
				bool foundMaterial = false;
				byPlayer.Entity.WalkInventory((ItemSlot slot) =>
				{
					if (slot.Empty)
					{
						return true;
					}
					AssetLocation[] code2 = mat.Code;
					foreach (AssetLocation needle in code2)
					{
						foundMaterial = WildcardUtil.Match(needle, slot.Itemstack.Collectible.Code);
						if (foundMaterial)
						{
							break;
						}
					}
					if (foundMaterial && slot.Itemstack.StackSize >= mat.Quantity)
					{
						slots.Add((slot, mat.Quantity));
						ItemStack item = new ItemStack(slot.Itemstack.Collectible, mat.Quantity);
						materialCollection.Additional.Add(item);
						foundMaterial = true;
						return false;
					}
					return true;
				});
				if (!foundMaterial)
				{
					(Owner.Api as ICoreClientAPI)?.TriggerIngameError(this, "missing-material", Lang.Get("vsroofing:missing-material"));
					return false;
				}
			}
			if (HasSlopeSupport(text))
			{
				if (byPlayer != null && byPlayer.WorldData.CurrentGameMode == EnumGameMode.Survival)
				{
					byPlayer.InventoryManager.ActiveHotbarSlot?.TakeOut(materialCollection.Primary.StackSize);
					byPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
					foreach (var (itemSlot, quantity) in slots)
					{
						itemSlot.TakeOut(quantity);
						itemSlot.MarkDirty();
					}
					AutoRoofOffhandInfo? offhand = autoRoofVariant.Offhand;
					if (offhand != null && offhand.Material?.Quantity > 0)
					{
						byPlayer.InventoryManager.OffhandHotbarSlot?.TakeOut(autoRoofVariant.Offhand.Material.Quantity);
						byPlayer.InventoryManager.OffhandHotbarSlot.MarkDirty();
					}
				}
				if ((RoofBlock.AutoRoofVariants[text].Sounds?.Place).HasValue)
				{
					Owner.Api.World.PlaySoundAt((RoofBlock.AutoRoofVariants[text].Sounds?.Place).Value, Owner.Pos, -0.5);
				}
				bool flag2 = list.Count == 0;
				AddMaterial(materialCollection);
				if (flag2)
				{
					SnowCovered = 0;
				}
				GenerateCollisionBoxes();
				GenerateSelectionBoxes();
				if (Owner.Api.Side == EnumAppSide.Client)
				{
					ClearMeshData();
					LoadTexturesIntoAtlas();
				}
				SyncTypeVariant();
				Owner.MarkDirty(redrawOnClient: true, byPlayer);
				return true;
			}
			(Owner.Api as ICoreClientAPI)?.TriggerIngameError(this, "invalid-frame", Lang.Get("invalid-frame"));
			return false;
		}
		return false;
	}

	public bool OnPlantInteraction(IPlayer byPlayer, BlockPlant plant)
	{
		if (Plant != null)
		{
			return false;
		}
		if (!_roofVariant.Contains("sod"))
		{
			return false;
		}
		Plant = byPlayer.InventoryManager.ActiveHotbarSlot?.TakeOut(1);
		byPlayer.InventoryManager.ActiveHotbarSlot?.MarkDirty();
		Owner.MarkDirty(redrawOnClient: true, byPlayer);
		return true;
	}

	public bool OnHammerInteraction(IPlayer byPlayer)
	{
		HardLocked = !HardLocked;
		Owner.MarkDirty();
		return true;
	}

	public bool OnSawInteraction(IPlayer byPlayer, BlockSelection blockSel)
	{
		if ((object)blockSel?.HitPosition == null)
		{
			return false;
		}
		if (byPlayer != null && byPlayer.Entity.Controls.ShiftKey)
		{
			HiddenBeams = new List<string>();
		}
		else
		{
			Beam beam = FindTargetedBeam(blockSel.HitPosition.ToVec3f(), out var _, out var _);
			if (beam == null)
			{
				return false;
			}
			List<string> list = HiddenBeams.ToList();
			string item = beam.Key();
			if (!list.Remove(item))
			{
				list.Add(item);
			}
			HiddenBeams = list;
		}
		if (Owner.Api.Side == EnumAppSide.Client)
		{
			ClearMeshData();
			VSRoofingModSystem.BeamHighlightRenderer?.Invalidate();
		}
		Owner.MarkDirty(redrawOnClient: true);
		return true;
	}

	private Beam FindTargetedBeam(Vec3f point, out string beamType, out int beamIndex)
	{
		Beam result = null;
		beamType = null;
		beamIndex = 0;
		float num = float.MaxValue;
		foreach (var (text2, array2) in GenerateBeams())
		{
			for (int i = 0; i < array2.Length; i++)
			{
				float num2 = Utils.DistanceToSegment(point, array2[i].Start, array2[i].End);
				if (num2 < num)
				{
					num = num2;
					result = array2[i];
					beamType = text2;
					beamIndex = i;
				}
			}
		}
		if (num > 0.35f)
		{
			beamType = null;
			beamIndex = 0;
			return null;
		}
		return result;
	}

	public MeshData GetBeamHighlightMesh(Vec3f hitPosition, out string beamKey)
	{
		beamKey = null;
		if ((object)hitPosition == null)
		{
			return null;
		}
		Beam beam = FindTargetedBeam(hitPosition, out var beamType, out var beamIndex);
		if (beam == null)
		{
			return null;
		}
		MeshData meshData = BuildHighlightMesh(beam, beamType, beamIndex);
		if (meshData == null)
		{
			return null;
		}
		beamKey = beam.Key();
		return meshData;
	}

	public MeshData GetHiddenBeamsHighlightMesh(out string beamKey)
	{
		beamKey = null;
		if (HiddenBeams.Count == 0)
		{
			return null;
		}
		MeshData meshData = null;
		foreach (var (beamType, array2) in GenerateBeams())
		{
			for (int i = 0; i < array2.Length; i++)
			{
				if (!IsBeamHidden(array2[i]))
				{
					continue;
				}
				MeshData meshData2 = BuildHighlightMesh(array2[i], beamType, i);
				if (meshData2 != null)
				{
					if (meshData == null)
					{
						meshData = meshData2;
					}
					else
					{
						meshData.AddMeshData(meshData2);
					}
				}
			}
		}
		if (meshData == null)
		{
			return null;
		}
		beamKey = "all|" + string.Join(";", HiddenBeams);
		return meshData;
	}

	private MeshData BuildHighlightMesh(Beam beam, string beamType, int beamIndex)
	{
		MeshData[] beamMesh = (Owner.Block as RoofBlock).GetBeamMesh(_frameVariant, beamType, Frame, SnowCovered);
		if (beamMesh == null)
		{
			return null;
		}
		MeshData meshData = BuildBeamMesh(beamMesh, beam, beamIndex);
		Vec3f origin = new Vec3f((beam.Start.X + beam.End.X) / 2f, (beam.Start.Y + beam.End.Y) / 2f - 0.125f, (beam.Start.Z + beam.End.Z) / 2f);
		meshData.Scale(origin, 1.03f, 1.03f, 1.03f);
		return meshData;
	}

	private bool IsBeamHidden(Beam beam)
	{
		return HiddenBeams.Contains(beam.Key());
	}

	private bool CheckSlopeSupport()
	{
		if (MaterialsReadOnly.Count > 0 && !HasSlopeSupport(_roofVariant))
		{
			ICoreAPI api = Owner.Api;
			if (api != null && api.Side == EnumAppSide.Server)
			{
				foreach (AutoRoofMaterialCollection material in Materials)
				{
					Owner.Api.World.SpawnItemEntity(material.Primary, Owner.Pos.ToVec3d());
					if (material.Additional == null)
					{
						continue;
					}
					foreach (ItemStack item in material.Additional)
					{
						Owner.Api.World.SpawnItemEntity(item, Owner.Pos.ToVec3d());
					}
				}
				if (Plant != null)
				{
					Owner.Api.World.SpawnItemEntity(Plant, Owner.Pos.ToVec3d());
				}
			}
			ClearMaterials();
			Plant = null;
			if (Owner.Api.Side == EnumAppSide.Server)
			{
				Owner.MarkDirty();
			}
			return true;
		}
		return false;
	}

	public bool HasSlopeSupport(string variant)
	{
		if (variant == "None")
		{
			return false;
		}
		if (RoofType == AutoRoofType.Standard || RoofType == AutoRoofType.Eave)
		{
			if (RoofBlock.AutoRoofVariants[variant].SlopeMax >= Info.Slope)
			{
				return RoofBlock.AutoRoofVariants[variant].SlopeMin <= Info.Slope;
			}
			return false;
		}
		int num = 0;
		int num2 = 5;
		AutoSlopeInfo?[] ridgeInfo = RidgeInfo;
		for (int i = 0; i < ridgeInfo.Length; i++)
		{
			AutoSlopeInfo? autoSlopeInfo = ridgeInfo[i];
			if (autoSlopeInfo.HasValue)
			{
				AutoSlopeInfo value = autoSlopeInfo.Value;
				num = Math.Max(num, value.Slope);
				num2 = Math.Min(num2, value.Slope);
			}
		}
		(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] ridgeConnectInfo = RidgeConnectInfo;
		for (int i = 0; i < ridgeConnectInfo.Length; i++)
		{
			(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?) tuple = ridgeConnectInfo[i];
			AutoSlopeCornerInfo? autoSlopeCornerInfo;
			(autoSlopeCornerInfo, _) = tuple;
			if (autoSlopeCornerInfo.HasValue)
			{
				AutoSlopeInfo autoSlopeInfo2 = (AutoSlopeInfo)tuple.Item1.Value;
				num = Math.Max(num, autoSlopeInfo2.Slope);
				num2 = Math.Min(num2, autoSlopeInfo2.Slope);
			}
			autoSlopeCornerInfo = tuple.Item2;
			if (autoSlopeCornerInfo.HasValue)
			{
				AutoSlopeInfo autoSlopeInfo3 = (AutoSlopeInfo)tuple.Item2.Value;
				num = Math.Max(num, autoSlopeInfo3.Slope);
				num2 = Math.Min(num2, autoSlopeInfo3.Slope);
			}
		}
		if (RoofBlock.AutoRoofVariants[variant].SlopeMax >= num)
		{
			return RoofBlock.AutoRoofVariants[variant].SlopeMin <= num2;
		}
		return false;
	}

	public bool IsValidFillMaterial(Block block)
	{
		bool flag = block.Attributes?["canChisel"].Exists ?? false;
		bool flag2 = block.Attributes?["canChisel"].AsBool() ?? false;
		if (flag2)
		{
			return true;
		}
		if (flag && !flag2)
		{
			return false;
		}
		if (block is BlockChisel)
		{
			return false;
		}
		if (block.DrawType != EnumDrawType.Cube && block.Shape?.Base.Path != "block/basic/cube")
		{
			return false;
		}
		if (block.HasBehavior<BlockBehaviorDecor>())
		{
			return false;
		}
		return true;
	}

	public Cuboidf[] CreateSelectionBoxesFromInfo()
	{
		List<Cuboidf> list = new List<Cuboidf>();
		switch (RoofType)
		{
		case AutoRoofType.Standard:
		case AutoRoofType.Eave:
			if (RoofCornerType == AutoSlopeCornerType.None || RoofCornerType == AutoSlopeCornerType.Outer || HasEaveInnerCorner)
			{
				float num5 = 1f / Math.Max(4f - (float)Info.Slope, 1f);
				float num6 = 1f / Math.Max((float)Info.Slope - 2f, 1f);
				float num7 = num5 / 2f;
				float num8 = num6 / 2f;
				for (int j = ((RoofType != AutoRoofType.Standard) ? 1 : 0); j < 2; j++)
				{
					float num9 = num7 * (float)j;
					float num10 = num8 * (float)j;
					float num11 = ((Info.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[Info.Slope - 1, (int)Info.Placement]) : 0f);
					float num12 = ((Info.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - Info.Slope, (int)Info.Placement]) : 0f);
					float num13 = num10 + num12 * num6;
					float y3 = num9 + num11 * num5;
					float num14;
					if (SideEaveVariant != EaveVariant.None)
					{
						num14 = ((SideEaveVariant == EaveVariant.Left) ? 0f : 1f);
					}
					else
					{
						num14 = 0f;
					}
					float x3 = num10 + num8 + num12 * num6;
					float y4 = num9 + num7 + num11 * num5;
					float num15 = ((SideEaveVariant == EaveVariant.None) ? 1f : 0.5f);
					if (RoofCornerType == AutoSlopeCornerType.Outer)
					{
						if (BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCW() == BlockFacing.FromCode(CornerInfo?.Direction))
						{
							num14 = num13;
						}
						else
						{
							num14 = 1f - num13;
							num15 = 0f;
						}
					}
					list.Add(new Cuboidf(num13, y3, num14, x3, y4, num15).RotatedCopy(0f, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]), 0f, new Vec3d(0.5, 0.5, 0.5)));
					if (RoofCornerType == AutoSlopeCornerType.Outer)
					{
						num14 = 1f - num14;
						num15 = 1f - num15;
						list.Add(new Cuboidf(num13, y3, num14, x3, y4, num15).RotatedCopy(0f, RoofBlock.GetBaseRotation(CornerInfo?.Direction), 0f, new Vec3d(0.5, 0.5, 0.5)));
					}
				}
			}
			else if (RoofCornerType == AutoSlopeCornerType.Inner)
			{
				AutoSlopeCornerInfo value2 = CornerInfo.Value;
				bool flag = BlockFacing.FromCode(Owner.Block.Variant["side"]).GetCCW() == BlockFacing.FromCode(CornerInfo?.Direction);
				float num16 = 1f / Math.Max(4f - (float)Info.Slope, 1f);
				float num17 = 1f / Math.Max((float)Info.Slope - 2f, 1f);
				float num18 = num16 / 2f;
				float num19 = num17 / 2f;
				float num20 = 1f / Math.Max(4f - (float)value2.Slope, 1f);
				float num21 = 1f / Math.Max((float)value2.Slope - 2f, 1f);
				float num22 = num20 / 2f;
				float num23 = num21 / 2f;
				for (int k = ((RoofType != AutoRoofType.Standard) ? 1 : 0); k < 2; k++)
				{
					float num24 = num18 * (float)k;
					float num25 = num19 * (float)k;
					float num26 = ((Info.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[Info.Slope - 1, (int)Info.Placement]) : 0f);
					float num27 = ((Info.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - Info.Slope, (int)Info.Placement]) : 0f);
					float num28 = num22 * (float)k;
					float num29 = num23 * (float)k;
					float num30 = ((value2.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[value2.Slope - 1, (int)value2.Placement]) : 0f);
					float num31 = ((value2.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - value2.Slope, (int)value2.Placement]) : 0f);
					float x4 = num25 + num27 * num17;
					float y5 = num24 + num26 * num16;
					float z3 = (flag ? (1f - (num29 + num23 + num31 * num21)) : 0f);
					float x5 = num25 + num19 + num27 * num17;
					float y6 = num24 + num18 + num26 * num16;
					float z4 = (flag ? 1f : (num29 + num23 + num31 * num21));
					list.Add(new Cuboidf(x4, y5, z3, x5, y6, z4).RotatedCopy(0f, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]), 0f, new Vec3d(0.5, 0.5, 0.5)));
					float x6 = num29 + num31 * num21;
					float y7 = num28 + num30 * num20;
					float z5 = ((!flag) ? (1f - (num25 + num19 + num27 * num17)) : 0f);
					float x7 = num29 + num23 + num31 * num21;
					float y8 = num28 + num22 + num30 * num20;
					float z6 = ((!flag) ? 1f : (num25 + num19 + num27 * num17));
					list.Add(new Cuboidf(x6, y7, z5, x7, y8, z6).RotatedCopy(0f, RoofBlock.GetBaseRotation(value2.Direction), 0f, new Vec3d(0.5, 0.5, 0.5)));
				}
			}
			else if (RoofCornerType == AutoSlopeCornerType.InnerRidge)
			{
				list.Add(new Cuboidf(0f, 0f, 0f, 1f, 1f, 1f));
			}
			break;
		case AutoRoofType.Ridge:
		{
			float num = 1f;
			float num2 = 0f;
			float x = 0f;
			float z = 0f;
			float x2 = 1f;
			float z2 = 1f;
			for (int i = 0; i < 4; i++)
			{
				AutoSlopeInfo? autoSlopeInfo = RidgeInfo[i];
				(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?) tuple = RidgeConnectInfo[i];
				AutoSlopeCornerInfo? item = tuple.Item1;
				AutoSlopeCornerInfo? item2 = tuple.Item2;
				AutoSlopeInfo? autoSlopeInfo2 = autoSlopeInfo ?? ((AutoSlopeInfo?)item) ?? ((AutoSlopeInfo?)item2) ?? ((AutoSlopeInfo?)null);
				if (autoSlopeInfo2.HasValue)
				{
					AutoSlopeInfo value = autoSlopeInfo2.Value;
					float num3 = 1f / Math.Max(4f - (float)value.Slope, 1f);
					float num4 = ((value.Slope < 3) ? ((float)(HEIGHT_DEPTH_OFFSET[value.Slope - 1, (int)value.Placement] * 2)) : 0f);
					if (value.Slope <= 3)
					{
						num3 /= 2f;
					}
					else if (value.Slope == 5 && value.Placement == AutoSlopePlacement.Middle)
					{
						num3 /= 2f;
					}
					float val = num4 * num3;
					float val2 = num4 * num3 + num3;
					num = Math.Min(num, val);
					num2 = Math.Max(num2, val2);
				}
				if (RidgeRoofInfo[i] == EaveVariant.Left)
				{
					switch (i)
					{
					case 0:
						x = 0.5f;
						break;
					case 2:
						x2 = 0.5f;
						break;
					case 1:
						z = 0.5f;
						break;
					default:
						z2 = 0.5f;
						break;
					}
				}
				else if (RidgeRoofInfo[i] == EaveVariant.Right)
				{
					switch (i)
					{
					case 0:
						x2 = 0.5f;
						break;
					case 2:
						x = 0.5f;
						break;
					case 1:
						z2 = 0.5f;
						break;
					default:
						z = 0.5f;
						break;
					}
				}
			}
			float y = num;
			float y2 = num2;
			list.Add(new Cuboidf(x, y, z, x2, y2, z2));
			break;
		}
		}
		return list.ToArray();
	}

	public Cuboidf[] CreateCollisionBoxesFromInfo()
	{
		if (VSRoofingModSystem.Config.FallThroughFrames && MaterialsReadOnly.Count == 0 && (RoofType == AutoRoofType.Standard || RoofType == AutoRoofType.Eave) && RoofCornerType == AutoSlopeCornerType.None)
		{
			List<Cuboidf> list = new List<Cuboidf>();
			float num = 1f / Math.Max(4f - (float)Info.Slope, 1f);
			float num2 = 1f / Math.Max((float)Info.Slope - 2f, 1f);
			float num3 = (RoofInfo.LeftBeam ? 0.125f : 0.0625f);
			float num4 = (RoofInfo.RightBeam ? 0.125f : 0.0625f);
			float num5 = num / 2f;
			float num6 = num2 / 2f;
			for (int i = ((RoofType != AutoRoofType.Standard) ? 1 : 0); i < 2; i++)
			{
				float num7 = num5 * (float)i;
				float num8 = num6 * (float)i;
				float num9 = ((Info.Slope < 3) ? ((float)HEIGHT_DEPTH_OFFSET[Info.Slope - 1, (int)Info.Placement]) : 0f);
				float num10 = ((Info.Slope > 3) ? ((float)HEIGHT_DEPTH_OFFSET[5 - Info.Slope, (int)Info.Placement]) : 0f);
				float x = num8 + num10 * num2;
				float y = num7 + num9 * num;
				float z = 0f;
				float x2 = num8 + num6 + num10 * num2;
				float y2 = num7 + num5 + num9 * num;
				float num11 = 1f;
				num11 = num3;
				list.Add(new Cuboidf(x, y, z, x2, y2, num11).RotatedCopy(0f, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]), 0f, new Vec3d(0.5, 0.5, 0.5)));
				z = 1f - num4;
				num11 = 1f;
				list.Add(new Cuboidf(x, y, z, x2, y2, num11).RotatedCopy(0f, RoofBlock.GetBaseRotation(Owner.Block.Variant["side"]), 0f, new Vec3d(0.5, 0.5, 0.5)));
			}
			return list.ToArray();
		}
		return CreateSelectionBoxesFromInfo();
	}

	public void GenerateSelectionBoxes()
	{
		SelectionBoxes = CreateSelectionBoxesFromInfo();
	}

	public void GenerateCollisionBoxes()
	{
		CollisionBoxes = CreateCollisionBoxesFromInfo();
	}

	public int MaximumSlope()
	{
		AutoRoofType roofType = RoofType;
		if ((uint)roofType <= 1u || roofType != AutoRoofType.Ridge)
		{
			return Info.Slope;
		}
		int num = 0;
		AutoSlopeInfo?[] ridgeInfo = RidgeInfo;
		for (int i = 0; i < ridgeInfo.Length; i++)
		{
			AutoSlopeInfo? autoSlopeInfo = ridgeInfo[i];
			if (autoSlopeInfo.HasValue)
			{
				num = Math.Max(num, autoSlopeInfo.Value.Slope);
			}
		}
		(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?)[] ridgeConnectInfo = RidgeConnectInfo;
		for (int i = 0; i < ridgeConnectInfo.Length; i++)
		{
			(AutoSlopeCornerInfo?, AutoSlopeCornerInfo?) tuple = ridgeConnectInfo[i];
			AutoSlopeCornerInfo? autoSlopeCornerInfo;
			(autoSlopeCornerInfo, _) = tuple;
			if (autoSlopeCornerInfo.HasValue)
			{
				num = Math.Max(num, ((AutoSlopeInfo)tuple.Item1.Value).Slope);
			}
			autoSlopeCornerInfo = tuple.Item2;
			if (autoSlopeCornerInfo.HasValue)
			{
				num = Math.Max(num, ((AutoSlopeInfo)tuple.Item2.Value).Slope);
			}
		}
		return num;
	}

	public bool DoEmitSideAoAutoRoof(int facing)
	{
		if (!(Owner.Block is RoofBlock) || !Owner.Block.Variant.ContainsKey("side"))
		{
			return false;
		}
		if (Owner is BlockEntityChisel blockEntityChisel && blockEntityChisel.VoxelCuboids.Count > 0)
		{
			return blockEntityChisel.DoEmitSideAo(facing);
		}
		return facing != 4;
	}

	public bool SideIsSolid(int faceIndex)
	{
		if (!(Owner.Block is RoofBlock) || !Owner.Block.Variant.ContainsKey("side"))
		{
			return false;
		}
		if (MaterialsReadOnly.Count == 0)
		{
			if (Owner is BlockEntityChisel blockEntityChisel && blockEntityChisel.VoxelCuboids.Count > 0)
			{
				return blockEntityChisel.sideAlmostSolid[faceIndex];
			}
			return false;
		}
		if (RoofType == AutoRoofType.Eave)
		{
			return false;
		}
		if (faceIndex == 5 || faceIndex == BlockFacing.FromCode(Owner.Block.Variant["side"]).Index || (RoofCornerType == AutoSlopeCornerType.Inner && !HasEaveInnerCorner && faceIndex == BlockFacing.FromCode(CornerInfo?.Direction).Index))
		{
			return true;
		}
		if (Owner is BlockEntityChisel blockEntityChisel2 && blockEntityChisel2.VoxelCuboids.Count > 0)
		{
			return blockEntityChisel2.sideAlmostSolid[faceIndex];
		}
		return false;
	}

	public Cuboidf[] GetCollisionBoxesAutoRoof(IBlockAccessor blockAccessor, BlockPos pos)
	{
		if (Owner is BlockEntityChisel blockEntityChisel && blockEntityChisel.VoxelCuboids.Count > 0)
		{
			return CollisionBoxes.Append(blockEntityChisel.GetCollisionBoxes(blockAccessor, pos));
		}
		return CollisionBoxes;
	}

	private static bool IsCoolingMaterial(EnumBlockMaterial? material)
	{
		if (material != EnumBlockMaterial.Ore && material != EnumBlockMaterial.Stone && material != EnumBlockMaterial.Soil)
		{
			return material == EnumBlockMaterial.Ceramic;
		}
		return true;
	}

	public int GetRetention(BlockFacing facing, EnumRetentionType type)
	{
		if (!(Owner.Block is RoofBlock) || !Owner.Block.Variant.ContainsKey("side") || Owner.Api == null)
		{
			return 0;
		}
		BlockEntityChisel blockEntityChisel = Owner as BlockEntityChisel;
		int[] array = blockEntityChisel?.BlockIds;
		if (MaterialsReadOnly.Count == 0)
		{
			if (blockEntityChisel != null && blockEntityChisel.VoxelCuboids.Count > 0)
			{
				if (VSRoofingModSystem.Config.ChiselBlockAlwaysInsulates)
				{
					if (type == EnumRetentionType.Sound)
					{
						return 10;
					}
					if (!IsCoolingMaterial((Owner.Api?.World?.GetBlock(array[0]))?.BlockMaterial))
					{
						return 1;
					}
					return -1;
				}
				if (array != null && (blockEntityChisel.sideAlmostSolid[facing.Index] || blockEntityChisel.sideAlmostSolid[facing.Opposite.Index]) && array.Length != 0 && blockEntityChisel.VolumeRel >= 0.5f)
				{
					if (type == EnumRetentionType.Sound)
					{
						return 10;
					}
					if (!IsCoolingMaterial((Owner.Api?.World?.GetBlock(array[0]))?.BlockMaterial))
					{
						return 1;
					}
					return -1;
				}
			}
			return 0;
		}
		if (facing == BlockFacing.DOWN || facing == BlockFacing.FromCode(Owner.Block.Variant["side"]) || (RoofCornerType == AutoSlopeCornerType.Inner && !HasEaveInnerCorner && facing == BlockFacing.FromCode(CornerInfo?.Direction)))
		{
			if (RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value) && value.Retention != 0)
			{
				if (type == EnumRetentionType.Sound)
				{
					return Math.Abs(value.Retention) * 10;
				}
				return value.Retention;
			}
		}
		else if (blockEntityChisel != null && blockEntityChisel.VoxelCuboids.Count > 0)
		{
			if (VSRoofingModSystem.Config.ChiselBlockAlwaysInsulates)
			{
				if (type == EnumRetentionType.Sound)
				{
					return 10;
				}
				if (!IsCoolingMaterial((Owner.Api?.World?.GetBlock(array[0]))?.BlockMaterial))
				{
					return 1;
				}
				return -1;
			}
			if (array != null && (blockEntityChisel.sideAlmostSolid[facing.Index] || blockEntityChisel.sideAlmostSolid[facing.Opposite.Index]) && array.Length != 0 && blockEntityChisel.VolumeRel >= 0.5f)
			{
				if (type == EnumRetentionType.Sound)
				{
					return 10;
				}
				if (!IsCoolingMaterial((Owner.Api?.World?.GetBlock(array[0]))?.BlockMaterial))
				{
					return 1;
				}
				return -1;
			}
		}
		return 0;
	}

	public void SyncTypeVariant()
	{
		if (!(Owner.Block is RoofBlock) || !Owner.Block.Variant.ContainsKey("type"))
		{
			return;
		}
		string text = (IsFilled ? "filled" : "bare");
		if (!(Owner.Block.Variant["type"] == text))
		{
			Block block = Owner.Api?.World.GetBlock(Owner.Block.CodeWithVariant("type", text));
			if (block != null)
			{
				Block block2 = Owner.Block;
				Owner.Api.World.BlockAccessor.ExchangeBlock(block.Id, Owner.Pos);
				UpdateRainHeightMap(Owner.Api.World.BlockAccessor, block2, block, Owner.Pos);
			}
		}
	}

	private static void UpdateRainHeightMap(IBlockAccessor blockAccessor, Block oldBlock, Block newBlock, BlockPos pos)
	{
		IMapChunk mapChunkAtBlockPos = blockAccessor.GetMapChunkAtBlockPos(pos);
		if (mapChunkAtBlockPos == null)
		{
			return;
		}
		int num = (pos.Z & 0x1F) * 32 + (pos.X & 0x1F);
		int num2 = mapChunkAtBlockPos.RainHeightMap[num];
		if (!newBlock.RainPermeable)
		{
			mapChunkAtBlockPos.RainHeightMap[num] = (ushort)Math.Max(num2, pos.Y);
		}
		else if (!oldBlock.RainPermeable && num2 == pos.Y && pos.Y > 0)
		{
			BlockPos blockPos = pos.Copy();
			blockPos.Y = pos.Y - 1;
			while (blockPos.Y > 0 && blockAccessor.GetBlock(blockPos, 3).RainPermeable)
			{
				blockPos.Y--;
			}
			mapChunkAtBlockPos.RainHeightMap[num] = (ushort)blockPos.Y;
		}
		mapChunkAtBlockPos.MarkDirty();
	}

	public EnumBlockMaterial GetBlockMaterial()
	{
		if (MaterialsReadOnly.ToList().Count > 0 && RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return value.BlockMaterial;
		}
		if (Frame != null && RoofBlock.Frames.TryGetValue(_frameVariant, out var value2))
		{
			return value2.BlockMaterial;
		}
		return EnumBlockMaterial.Wood;
	}

	public BlockSounds GetRoofSounds()
	{
		if (MaterialsReadOnly.ToList().Count > 0 && RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value))
		{
			return value.Sounds;
		}
		if (Frame != null && RoofBlock.Frames.TryGetValue(_frameVariant, out var value2))
		{
			return value2.Sounds;
		}
		return new BlockSounds();
	}

	public ITexPositionSource GenerateBlockTextureSource()
	{
		List<AutoRoofMaterialCollection> list = MaterialsReadOnly.ToList();
		AutoRoofFrame value2;
		if (list.Count > 0)
		{
			string roofVariant = _roofVariant;
			if (roofVariant != null && RoofBlock.AutoRoofVariants.TryGetValue(roofVariant, out var value) && value != null)
			{
				return new MaterialsTextureSource(Owner.Api as ICoreClientAPI, list, value, Owner.Pos);
			}
		}
		else if (Frame != null && RoofBlock.Frames.TryGetValue(_frameVariant, out value2) && value2 != null)
		{
			return new FrameTextureSource(Owner.Api as ICoreClientAPI, Frame, value2);
		}
		return null;
	}

	private void LoadTexturesIntoAtlas()
	{
		if (!(Owner.Api is ICoreClientAPI capi))
		{
			return;
		}
		if (Frame != null && RoofBlock.Frames.TryGetValue(_frameVariant, out var value))
		{
			FrameTextureSource frameTextureSource = new FrameTextureSource(capi, Frame, value, SnowCovered);
			frameTextureSource.LoadIntoAtlas(value.Textures.Keys);
			if (value.TexturesFromMaterial != null)
			{
				frameTextureSource.LoadIntoAtlas(value.TexturesFromMaterial.Keys);
			}
			if (value.TexturesByMaterial != null)
			{
				frameTextureSource.LoadIntoAtlas(value.TexturesByMaterial.Keys);
			}
		}
		List<AutoRoofMaterialCollection> list = MaterialsReadOnly.ToList();
		if (list.Count > 0 && RoofBlock.AutoRoofVariants.TryGetValue(_roofVariant, out var value2))
		{
			MaterialsTextureSource materialsTextureSource = new MaterialsTextureSource(capi, list, value2, Owner.Pos, SnowCovered);
			materialsTextureSource.LoadIntoAtlas(value2.Textures.Keys);
			if (value2.TexturesFromMaterial != null)
			{
				materialsTextureSource.LoadIntoAtlas(value2.TexturesFromMaterial.Keys);
			}
			if (value2.TexturesByMaterial != null)
			{
				materialsTextureSource.LoadIntoAtlas(value2.TexturesByMaterial.Keys);
			}
		}
	}

	private void UpdateRoofVariant()
	{
		int lightAbsorption = LightAbsorption;
		if (MaterialsReadOnly.Count == 0)
		{
			_roofVariant = "None";
		}
		else
		{
			_roofVariant = RoofBlock.RoofVariant(MaterialsReadOnly);
		}
		MarkLightAbsorptionChanged(lightAbsorption);
	}

	internal void MarkLightAbsorptionChanged(int oldAbsorption)
	{
		int lightAbsorption = LightAbsorption;
		if (oldAbsorption != lightAbsorption)
		{
			Owner.Api?.World.BlockAccessor.MarkAbsorptionChanged(oldAbsorption, lightAbsorption, Owner.Pos);
		}
	}

	private void UpdateFrameVariant()
	{
		if (Frame == null)
		{
			_frameVariant = "None";
		}
		else
		{
			_frameVariant = RoofBlock.FrameVariant(Frame, Offhand);
		}
	}

	public void ClearMeshData()
	{
		lock (this)
		{
			RoofMesh?.Dispose();
			FenceConnectMesh?.Dispose();
			PlantMesh?.Dispose();
			RoofMesh = null;
			FenceConnectMesh = null;
			PlantMesh = null;
		}
	}

	public bool IsAboveFence()
	{
		if (Owner.Api == null)
		{
			return false;
		}
		Block block = Owner.Api?.World.BlockAccessor.GetBlockBelow(Owner.Pos);
		if (block is BlockFence)
		{
			if (block.FirstCodePart() == "fencebamboo")
			{
				return block.Variant["type"] == "empty";
			}
			if (block.FirstCodePart() == "wattle")
			{
				if (!(block.Variant["type"] == "empty") && !(block.Variant["type"] == "n") && !(block.Variant["type"] == "s") && !(block.Variant["type"] == "e"))
				{
					return block.Variant["type"] == "w";
				}
				return true;
			}
			return true;
		}
		return false;
	}

	private bool ShouldBuildFenceConnect()
	{
		if (RoofType == AutoRoofType.Ridge)
		{
			return true;
		}
		if (RoofType == AutoRoofType.Standard)
		{
			if (Info.Slope > 3)
			{
				return Info.Placement == AutoSlopePlacement.Lower;
			}
			return true;
		}
		return false;
	}

	private Block GetFenceBlock()
	{
		if (Owner.Api == null)
		{
			return null;
		}
		Block block = Owner.Api?.World.BlockAccessor.GetBlockBelow(Owner.Pos);
		if (block is BlockFence)
		{
			return block;
		}
		return null;
	}

	private int GetGlowLevel()
	{
		if (RoofVariant == "glass" && MaterialsReadOnly.First().Primary.Collectible.Code.BeginsWith("bricklayers", "glassluminous"))
		{
			string text = MaterialsReadOnly.First().Primary.Collectible.Variant["light"];
			if (text == "faint")
			{
				return 70;
			}
			if (text == "normal")
			{
				return 120;
			}
			return 200;
		}
		return 0;
	}

	public static Shape GetOrCreateRoofShape(ICoreClientAPI capi, AutoRoofVariant variant, AutoSlopeInfo info, bool splitSections, int snow)
	{
		AssetLocation assetLocation;
		if (splitSections)
		{
			if (snow >= 3 && variant.Shape.Slopes[info.Slope - 1].MainSnow.Length > 2)
			{
				assetLocation = variant.Shape.Slopes[info.Slope - 1].SectionsSnow[2];
			}
			else if (snow >= 2 && variant.Shape.Slopes[info.Slope - 1].MainSnow.Length > 1)
			{
				assetLocation = variant.Shape.Slopes[info.Slope - 1].SectionsSnow[1];
			}
			else
			{
				assetLocation = ((snow < 1 || variant.Shape.Slopes[info.Slope - 1].MainSnow.Length == 0) ? variant.Shape.Slopes[info.Slope - 1].Sections : variant.Shape.Slopes[info.Slope - 1].SectionsSnow[0]);
			}
		}
		else if (snow >= 3 && variant.Shape.Slopes[info.Slope - 1].MainSnow.Length > 2)
		{
			assetLocation = variant.Shape.Slopes[info.Slope - 1].MainSnow[2];
		}
		else if (snow >= 2 && variant.Shape.Slopes[info.Slope - 1].MainSnow.Length > 1)
		{
			assetLocation = variant.Shape.Slopes[info.Slope - 1].MainSnow[1];
		}
		else
		{
			assetLocation = ((snow < 1 || variant.Shape.Slopes[info.Slope - 1].MainSnow.Length == 0) ? variant.Shape.Slopes[info.Slope - 1].Main : variant.Shape.Slopes[info.Slope - 1].MainSnow[0]);
		}
		if (!RoofBlock.RoofShapes.TryGetValue(assetLocation, out var value))
		{
			value = capi.Assets.TryGet(assetLocation)?.ToObject<Shape>();
			RoofBlock.RoofShapes[assetLocation] = value;
		}
		return value;
	}

	public static MeshData generateMesh(Vec3f start, Vec3f end, BlockFacing facing, MeshData[] origMeshes, float yOffset, float rotation = 0f)
	{
		MeshData meshData = new MeshData(4, 6).WithRenderpasses().WithXyzFaces().WithColorMaps();
		float[] array = new float[16];
		double num = end.X - start.X;
		double num2 = end.Y - start.Y;
		double num3 = end.Z - start.Z;
		double num4 = Math.Sqrt(num3 * num3 + num2 * num2 + num * num);
		double y = Math.Sqrt(num3 * num3 + num * num);
		double num5 = 1.0 / Math.Max(1.0, num4);
		Vec3f vec3f = new Vec3f((float)(num * num5), (float)(num2 * num5), (float)(num3 * num5));
		float num6 = (float)Math.Atan2(0.0 - num, 0.0 - num3) + (float)Math.PI / 2f;
		float num7 = (float)Math.Atan2(y, 0.0 - num2) + (float)Math.PI / 2f;
		float val = Math.Abs((float)(Math.Sin(num6) * Math.Cos(num6)));
		float val2 = Math.Abs((float)(Math.Sin(num7) * Math.Cos(num7)));
		float num8 = Math.Max(val, val2);
		float num9 = 0.0625f * num8 * 4f;
		num4 += (double)num9;
		for (float num10 = 0f - num9; (double)num10 < num4; num10++)
		{
			double num11 = Math.Min(1.0, num4 - (double)num10);
			if (!(num11 < 0.01))
			{
				Vec3f vec3f2 = start + num10 * vec3f;
				_ = num4 / 2.0;
				if (origMeshes.Length > 1 && num4 < 1.125)
				{
					num11 = num4;
					num10++;
				}
				int num12 = GameMath.Clamp((int)Math.Round((num11 - 0.25) * (double)origMeshes.Length), 0, origMeshes.Length - 1);
				float num13 = (float)(num12 + 1) / 4f;
				float num14 = ((origMeshes.Length == 1) ? ((float)num11) : ((float)num11 / num13));
				Mat4f.Identity(array);
				Mat4f.Translate(array, array, vec3f2.X, vec3f2.Y, vec3f2.Z);
				Mat4f.RotateY(array, array, num6);
				Mat4f.RotateZ(array, array, num7);
				if (rotation != 0f)
				{
					Mat4f.RotateX(array, array, rotation * ((float)Math.PI / 180f));
				}
				Mat4f.Scale(array, array, new float[3] { num14, 1f, 1f });
				Mat4f.Translate(array, array, -1f, yOffset, -0.5f);
				MeshData meshData2 = origMeshes[num12].Clone();
				meshData2.MatrixTransform(array);
				meshData.AddMeshData(meshData2);
				meshData2.Dispose();
			}
		}
		return meshData;
	}
}
