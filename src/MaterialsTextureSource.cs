using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace VSRoofing;

public class MaterialsTextureSource : ITexPositionSource
{
	private ICoreClientAPI capi;

	private List<AutoRoofMaterialCollection> materialsCollection;

	private AutoRoofVariant variant;

	private BlockPos pos;

	private int snow;

	public TextureAtlasPosition this[string textureCode]
	{
		get
		{
			CompositeTexture compositeTexture = ResolveTextureAtPosition(textureCode);
			if (compositeTexture == null)
			{
				return capi.BlockTextureAtlas.UnknownTexturePosition;
			}
			capi.BlockTextureAtlas.GetOrInsertTexture(compositeTexture, out var _, out var texPos);
			return texPos ?? capi.BlockTextureAtlas.UnknownTexturePosition;
		}
	}

	public Size2i AtlasSize => capi.BlockTextureAtlas.Size;

	public MaterialsTextureSource(ICoreClientAPI capi, List<AutoRoofMaterialCollection> materials, AutoRoofVariant variant, BlockPos pos = null, int snow = 0)
	{
		this.capi = capi;
		materialsCollection = materials;
		this.variant = variant;
		this.pos = pos;
		this.snow = snow;
	}

	public void LoadIntoAtlas(IEnumerable<string> textureCodes)
	{
		foreach (string textureCode in textureCodes)
		{
			CompositeTexture compositeTexture = ResolveTextureAtPosition(textureCode);
			if (compositeTexture != null)
			{
				capi.BlockTextureAtlas.GetOrInsertTexture(compositeTexture, out var _, out var _);
			}
		}
	}

	private CompositeTexture ResolveTextureAtPosition(string textureCode)
	{
		CompositeTexture compositeTexture = ResolveTexture(textureCode);
		if (compositeTexture == null)
		{
			return null;
		}
		compositeTexture.Bake(capi.Assets);
		if (compositeTexture.Alternates == null)
		{
			return compositeTexture;
		}
		int num = GameMath.MurmurHash3Mod(pos.X, pos.Y, pos.Z, compositeTexture.Baked.BakedVariants.Length);
		if (num == 0)
		{
			return compositeTexture;
		}
		CompositeTexture obj = compositeTexture.Alternates[num - 1];
		obj.Bake(capi.Assets);
		return obj;
	}

	private CompositeTexture ResolveTexture(string textureCode)
	{
		CompositeTexture result = null;
		string key = textureCode + "-snow";
		if (textureCode == "color")
		{
			if (variant.ColorTextureCode == null)
			{
				return null;
			}
			textureCode = variant.ColorTextureCode;
		}
		AutoRoofMaterialTexture value;
		AutoRoofMaterialVariantTexture value2;
		if (textureCode.StartsWith("snow"))
		{
			if (snow > 0)
			{
				int num = textureCode.Substring(5).ToInt();
				result = ((snow < num) ? CompositeTextureUtil.transparentTexture : CompositeTextureUtil.snowNormalTexture);
			}
			else
			{
				result = CompositeTextureUtil.transparentTexture;
			}
		}
		else if (snow > 0 && variant.Textures != null && variant.Textures.ContainsKey(key))
		{
			result = variant.Textures[key];
		}
		else if (variant.Textures != null && variant.Textures.ContainsKey(textureCode))
		{
			result = variant.Textures[textureCode];
		}
		else if (variant.TexturesFromMaterial != null && variant.TexturesFromMaterial.TryGetValue(textureCode, out value))
		{
			if (materialsCollection.Count > value.Index)
			{
				CollectibleObject collectible = materialsCollection[value.Index].Primary.Collectible;
				if (collectible.ItemClass == EnumItemClass.Item && (collectible as Item).Textures.ContainsKey(value.TextureCode))
				{
					result = (collectible as Item).Textures[value.TextureCode];
				}
				else if (collectible.ItemClass == EnumItemClass.Block && (collectible as Block).Textures.ContainsKey(value.TextureCode))
				{
					result = (collectible as Block).Textures[value.TextureCode];
				}
			}
		}
		else if (variant.TexturesByMaterial != null && variant.TexturesByMaterial.TryGetValue(textureCode, out value2) && value2.Index < materialsCollection.Count && value2.Index < variant.Materials.Length)
		{
			foreach (AssetLocation key2 in value2.Textures.Keys)
			{
				if (WildcardUtil.Match(key2, materialsCollection[value2.Index].Primary.Collectible.Code) && value2.Textures.TryGetValue(key2, out var value3))
				{
					result = CompositeTextureUtil.Resolve(variant.Key, textureCode, value3, materialsCollection[value2.Index].Primary.Collectible.Variant, capi);
					break;
				}
			}
		}
		return result;
	}
}
