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

	/// <summary> Image for a phase: Fast, Slow, Growth and Invaders have icons; other phases have none. </summary>
	static public string ImageFileName(string phase) => phase.ToLower() switch {
		"fast" => "icon_fast.png",
		"slow" => "icon_slow.png",
		"growth" => "icon_phase_growth.png",
		"invaders" => "icon_phase_invaders.png",
		string other => other + ".png"
	};

	public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) {
		return Phase.None;
	}
}
