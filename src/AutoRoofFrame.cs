using System.Collections.Generic;
using Newtonsoft.Json;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace VSRoofing;

public class AutoRoofFrame
{
	public string Key;

	public string DisplayName;

	public Dictionary<string, CompositeShape[]> Shapes;

	public Dictionary<string, CompositeTexture> Textures = new Dictionary<string, CompositeTexture>();

	public Dictionary<string, AutoRoofMaterialTexture> TexturesFromMaterial;

	public Dictionary<string, AutoRoofMaterialVariantTexture>? TexturesByMaterial;

	public CompositeTexture? BlendedOverlay;

	public AutoRoofMaterialInfo Material;

	public AutoRoofOffhandInfo Offhand;

	public string ColorTextureCode;

	public EnumBlockMaterial BlockMaterial;

	public BlockSounds Sounds;

	[JsonConverter(typeof(JsonObjectConverter))]
	public JsonObject Attributes;
}
