using System.Collections.Generic;
using Newtonsoft.Json;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace VSRoofing;

public class AutoRoofVariant
{
	public string Key;

	public string DisplayName;

	public int SlopeMin;

	public int SlopeMax;

	public AutoRoofShape Shape;

	public Dictionary<string, CompositeTexture> Textures = new Dictionary<string, CompositeTexture>();

	public Dictionary<string, AutoRoofMaterialTexture>? TexturesFromMaterial;

	public Dictionary<string, AutoRoofMaterialVariantTexture>? TexturesByMaterial;

	public AutoRoofOffhandInfo? Offhand;

	public AutoRoofMaterialInfoCollection[] Materials;

	public bool ReturnMaterials = true;

	public string ColorTextureCode;

	public EnumBlockMaterial BlockMaterial;

	public BlockSounds Sounds;

	public int Retention = 1;

	[JsonConverter(typeof(JsonObjectConverter))]
	public JsonObject Attributes;

	public int LightAbsorption = 99;
}
