using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Util;

namespace VSRoofing;

internal static partial class CompositeTextureUtil
{
	internal static readonly CompositeTexture snowNormalTexture = new CompositeTexture(new AssetLocation("game:block/liquid/snow/normal1"));

	internal static readonly CompositeTexture transparentTexture = new CompositeTexture(new AssetLocation("game:block/transparent"));

	private static readonly Dictionary<string, CompositeTexture> cache = new Dictionary<string, CompositeTexture>();

	[GeneratedRegex("{([^}]*)}")]
	private static partial Regex VariantRegex();

	public static bool HasPlaceholders(CompositeTexture texture)
	{
		if (texture.Base.Path.Contains('{'))
		{
			return true;
		}
		if (texture.BlendedOverlays != null && texture.BlendedOverlays.Any((BlendedOverlayTexture o) => o.Base.Path.Contains('{')))
		{
			return true;
		}
		if (texture.Alternates != null && texture.Alternates.Any(HasPlaceholders))
		{
			return true;
		}
		if (texture.Tiles != null && texture.Tiles.Any(HasPlaceholders))
		{
			return true;
		}
		return false;
	}

	private static void FindPlaceholders(CompositeTexture texture, HashSet<string> placeholders)
	{
		FindPlaceholders(texture.Base.Path, placeholders);
		if (texture.BlendedOverlays != null)
		{
			BlendedOverlayTexture[] blendedOverlays = texture.BlendedOverlays;
			for (int i = 0; i < blendedOverlays.Length; i++)
			{
				FindPlaceholders(blendedOverlays[i].Base.Path, placeholders);
			}
		}
		if (texture.Alternates != null)
		{
			CompositeTexture[] alternates = texture.Alternates;
			for (int i = 0; i < alternates.Length; i++)
			{
				FindPlaceholders(alternates[i], placeholders);
			}
		}
		if (texture.Tiles != null)
		{
			CompositeTexture[] alternates = texture.Tiles;
			for (int i = 0; i < alternates.Length; i++)
			{
				FindPlaceholders(alternates[i], placeholders);
			}
		}
	}

	private static void FindPlaceholders(string path, HashSet<string> placeholders)
	{
		foreach (Match item in VariantRegex().Matches(path))
		{
			placeholders.Add(item.Groups[1].Value);
		}
	}

	public static CompositeTexture Resolve(string variant, string code, CompositeTexture texture, RelaxedReadOnlyDictionary<string, string> variants, ICoreClientAPI capi)
	{
		if (!HasPlaceholders(texture))
		{
			return texture;
		}
		HashSet<string> hashSet = new HashSet<string>();
		FindPlaceholders(texture, hashSet);
		string text = variant + code;
		foreach (string item in hashSet)
		{
			if (variants.TryGetValue(item, out var value))
			{
				text += value;
			}
		}
		if (cache.TryGetValue(text, out var value2))
		{
			return value2;
		}
		value2 = texture.Clone();
		foreach (string item2 in hashSet)
		{
			if (variants.TryGetValue(item2, out var value3))
			{
				value2.FillPlaceholder("{" + item2 + "}", value3);
			}
		}
		cache.Add(text, value2);
		return value2;
	}
}
