using System;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Datastructures;

namespace VSRoofing;

public static class JsonObjectExtensions
{
	public static JsonObject WithoutKeys(this JsonObject source, params string[] keysToExclude)
	{
		if (!source.Exists)
		{
			return source;
		}
		JsonObject jsonObject = source.Clone();
		if (jsonObject.Token is JObject jObject)
		{
			foreach (string propertyName in keysToExclude)
			{
				jObject.Remove(propertyName);
			}
		}
		return jsonObject;
	}

	public static JsonObject MergeWith(this JsonObject source, JsonObject other, bool otherWins = true)
	{
		if (!other.Exists)
		{
			return source;
		}
		if (!(other.Token is JObject jObject))
		{
			throw new ArgumentException("Can only merge in a JsonObject that wraps a JObject");
		}
		JObject jObject2 = ((source.Exists && source.Token is JObject jObject3) ? ((JObject)jObject3.DeepClone()) : new JObject());
		jObject2.Merge(jObject.DeepClone(), new JsonMergeSettings
		{
			MergeArrayHandling = MergeArrayHandling.Replace,
			MergeNullValueHandling = MergeNullValueHandling.Ignore,
			PropertyNameComparison = StringComparison.OrdinalIgnoreCase
		});
		if (!otherWins)
		{
			JObject jObject4 = (JObject)jObject.DeepClone();
			jObject4.Merge(source.Exists ? ((JObject)source.Token).DeepClone() : new JObject(), new JsonMergeSettings
			{
				MergeArrayHandling = MergeArrayHandling.Replace,
				MergeNullValueHandling = MergeNullValueHandling.Ignore,
				PropertyNameComparison = StringComparison.OrdinalIgnoreCase
			});
			return new JsonObject(jObject4);
		}
		return new JsonObject(jObject2);
	}
}
