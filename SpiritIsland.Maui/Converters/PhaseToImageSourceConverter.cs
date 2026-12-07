using System.Globalization;

namespace SpiritIsland.Maui;

[AcceptEmptyServiceProvider]
public class PhaseToImageSourceConverter : IValueConverter {
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) {
		if(value is Phase phase)
			value = phase.ToString();
		return value is string s ? ImageFileName(s)
			: (object?)null;
	}

	/// <summary> Fast and Slow use the shared icons; other phases have their own images, e.g. "growth.png". </summary>
	static public string ImageFileName(string phase) => phase.ToLower() switch {
		"fast" => "icon_fast.png",
		"slow" => "icon_slow.png",
		string other => other + ".png"
	};

	public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) {
		return Phase.None;
	}
}
