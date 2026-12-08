using System.Globalization;

namespace SpiritIsland.Maui;

[AcceptEmptyServiceProvider]
public class NameToBadgeImgConverter : IValueConverter {

	/// <remarks> ConverterParameter="flag" for adversaries (flag_{name}.png); otherwise spirit badges (bdg_{name}.png). </remarks>
	public object? Convert(object? value, Type _, object? parameter, CultureInfo _1) {
		return value is not string name ? null : (object)NameToImage(name, parameter as string ?? "bdg");
	}

	public object? ConvertBack(object? value, Type _, object? _1, CultureInfo _2) {
		throw new NotImplementedException();
	}

	static public ImageSource NameToImage(string name, string prefix = "bdg") {
		string filename = $"{prefix}_{name.ToResourceName()}.png";
		return ImageCache.FromFile(filename);
	}
}
