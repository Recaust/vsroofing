using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace VSRoofing;

public class FrameTextureSource : ITexPositionSource
{
	private ICoreClientAPI capi;

	public CollectibleObject collectible;

	public AutoRoofFrame frame;

	public BlockPos pos;

	private int snow;

	public TextureAtlasPosition this[string textureCode]
	{
		get
		{
			CompositeTexture compositeTexture = ResolveTexture(textureCode);
			if (compositeTexture == null)
			{
				return capi.BlockTextureAtlas.UnknownTexturePosition;
			}
			capi.BlockTextureAtlas.GetOrInsertTexture(compositeTexture, out var _, out var texPos);
			return texPos ?? capi.BlockTextureAtlas.UnknownTexturePosition;
		}
	}

	public Size2i AtlasSize => capi.BlockTextureAtlas.Size;

	public FrameTextureSource(ICoreClientAPI capi, CollectibleObject collectible, AutoRoofFrame frame, int snow = 0)
	{
		this.capi = capi;
		this.collectible = collectible;
		this.frame = frame;
		this.snow = snow;
	}

	public void LoadIntoAtlas(IEnumerable<string> textureCodes)
	{
		foreach (string textureCode in textureCodes)
		{
			CompositeTexture compositeTexture = ResolveTexture(textureCode);
			if (compositeTexture != null)
			{
				capi.BlockTextureAtlas.GetOrInsertTexture(compositeTexture, out var _, out var _);
			}
		}
	}

	private CompositeTexture ResolveTexture(string textureCode)
	{
		CompositeTexture result = null;
		if (textureCode == "color")
		{
			textureCode = frame.ColorTextureCode;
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
		else if (frame.Textures != null && frame.Textures.ContainsKey(textureCode))
		{
			result = frame.Textures[textureCode];
		}
		else if (frame.TexturesFromMaterial != null && frame.TexturesFromMaterial.TryGetValue(textureCode, out value))
		{
			if (collectible != null)
			{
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
		else if (frame.TexturesByMaterial != null && frame.TexturesByMaterial.TryGetValue(textureCode, out value2))
		{
			foreach (AssetLocation key in value2.Textures.Keys)
			{
				if (WildcardUtil.Match(key, collectible.Code) && value2.Textures.TryGetValue(key, out var value3))
				{
					result = CompositeTextureUtil.Resolve("frame-" + frame.Key, textureCode, value3, collectible.Variant, capi);
					break;
				}
			}
		}
		return result;
	}
}
