using System.Collections.Generic;

namespace VSRoofing;

public class AutoRoofMaterialInfoCollection
{
	public AutoRoofMaterialInfo Primary;

	public List<AutoRoofMaterialInfo> Additional = new List<AutoRoofMaterialInfo>();

	public override string ToString()
	{
		string text = $"Main: {Primary} ";
		foreach (AutoRoofMaterialInfo item in Additional)
		{
			text += $"{item}, ";
		}
		return text;
	}
}
