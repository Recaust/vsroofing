using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using ProtoBuf;
using Vintagestory.API.Common;

namespace VSRoofing;

[ProtoContract]
public class AutoRoofMaterialCollection
{
	public ItemStack Primary;

	public List<ItemStack> Additional;

	public ItemStack OffhandCollectible;

	[ProtoMember(1)]
	public byte[] PrimaryStackSerialized;

	[ProtoMember(2)]
	public List<byte[]> AdditionalStacksSerialized;

	[ProtoMember(3)]
	public byte[] OffhandCollectibleSerialized;

	[ProtoMember(4)]
	public EnumTool? OffhandTool;

	[OnDeserialized]
	protected void OnDeserializedMethod(StreamingContext context)
	{
		if (PrimaryStackSerialized != null)
		{
			Primary = new ItemStack(PrimaryStackSerialized.AsSpan());
		}
		if (AdditionalStacksSerialized != null)
		{
			Additional = new List<ItemStack>();
			foreach (byte[] item2 in AdditionalStacksSerialized)
			{
				Additional.Add(new ItemStack(item2.AsSpan()));
			}
		}
		if (OffhandCollectibleSerialized != null)
		{
			OffhandCollectible = new ItemStack(OffhandCollectibleSerialized.AsSpan());
		}
	}

	[ProtoBeforeSerialization]
	protected void BeforeSerialization()
	{
		using (MemoryStream memoryStream = new MemoryStream())
		{
			using (BinaryWriter stream = new BinaryWriter(memoryStream))
			{
				Primary.ToBytes(stream);
			}
			PrimaryStackSerialized = memoryStream.ToArray();
		}
		if (Additional != null)
		{
			AdditionalStacksSerialized = new List<byte[]>();
			foreach (ItemStack item2 in Additional)
			{
				using MemoryStream memoryStream2 = new MemoryStream();
				using (BinaryWriter stream2 = new BinaryWriter(memoryStream2))
				{
					item2.ToBytes(stream2);
				}
				byte[] item = memoryStream2.ToArray();
				AdditionalStacksSerialized.Add(item);
			}
		}
		if (OffhandCollectible != null)
		{
			using (MemoryStream memoryStream3 = new MemoryStream())
			{
				using (BinaryWriter stream3 = new BinaryWriter(memoryStream3))
				{
					OffhandCollectible.ToBytes(stream3);
				}
				OffhandCollectibleSerialized = memoryStream3.ToArray();
				return;
			}
		}
		OffhandCollectibleSerialized = null;
	}
}
