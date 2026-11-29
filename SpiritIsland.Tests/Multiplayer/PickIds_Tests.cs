using SpiritIsland.Multiplayer;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary> How a pick names the options of a decision when some of them have the same text. </summary>
public class PickIds_Tests {

	sealed class Option( string text ) : IOption {
		public string Text => text;
	}

	static string[] IdsOf( params string[] texts ) => PickIds.Of( texts.Select( t => new Option( t ) ) );

	[Fact]
	public void OptionsWithDifferentTexts_AreNamedByTheirText() {
		IdsOf( "A1", "A2", "Done" ).ShouldBe( ["A1", "A2", "Done"] );
	}

	[Fact]
	public void RepeatedTexts_AreNumberedFromTheSecond() {
		IdsOf( "Place Presence(1)", "Gain Power Card", "Place Presence(1)", "Place Presence(1)" )
			.ShouldBe( ["Place Presence(1)", "Gain Power Card", "Place Presence(1) [2]", "Place Presence(1) [3]"] );
	}

	[Fact]
	public void TheNamesAreUnique() {
		IdsOf( "x", "x", "y", "x", "y" ).ShouldBeUnique();
	}
}
