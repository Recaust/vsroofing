using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Datastructures;

namespace VSRoofing;

public class JsonObjectConverter : JsonConverter<JsonObject>
{
	public override JsonObject ReadJson(JsonReader reader, Type objectType, JsonObject existingValue, bool hasExistingValue, JsonSerializer serializer)
	{
		return new JsonObject(JToken.ReadFrom(reader));
	}

	public override void WriteJson(JsonWriter writer, JsonObject value, JsonSerializer serializer)
	{
		(value?.Token ?? JValue.CreateNull()).WriteTo(writer);
	}
}
