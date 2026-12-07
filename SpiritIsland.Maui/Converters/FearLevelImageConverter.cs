using System.Globalization;

namespace SpiritIsland.Maui;

[AcceptEmptyServiceProvider]
public class FearLevelImageConverter : IValueConverter {

	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) {
		if (value is string s)
			value = string.IsNullOrEmpty(s) ? 0 : int.Parse(s);
		if( value is not int i ) return null;

		if( i == 0 ) return ImageCache.FromFile("piece_disease.png");

		return i switch {
			1 => ImageCache.FromFile("icon_terror_level_one.png"),
			2 => ImageCache.FromFile("icon_terror_level_two.png"),
			3 => ImageCache.FromFile("icon_terror_level_three.png"),
			_ => null
		};
	}

	public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) {
		return 1;
	}

}
