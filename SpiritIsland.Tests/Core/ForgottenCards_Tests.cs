namespace SpiritIsland.Tests.Core;

/// <summary> The spirit remembers the cards it has forgotten, so a power can give one back. </summary>
public class ForgottenCards_Tests {

	[Fact]
	public void ForgettingACardInHand_RemembersIt() {
		var spirit = new TestSpirit();
		PowerCard card = spirit.Hand.Single();

		spirit.Forget.ThisCard( card );

		spirit.Hand.ShouldBeEmpty();
		spirit.ForgottenCards.ShouldBe( [card] );
	}

	[Fact]
	public void ForgettingACardInPlay_RemembersIt() {
		var spirit = new TestSpirit();
		PowerCard card = spirit.Hand.Single();
		spirit.Hand.Remove( card );
		spirit.InPlay.Add( card );

		spirit.Forget.ThisCard( card );

		spirit.InPlay.ShouldBeEmpty();
		spirit.ForgottenCards.ShouldBe( [card] );
	}

	[Fact]
	public void ForgettingACardInTheDiscardPile_RemembersIt() {
		var spirit = new TestSpirit();
		PowerCard card = spirit.Hand.Single();
		spirit.Hand.Remove( card );
		spirit.DiscardPile.Add( card );

		spirit.Forget.ThisCard( card );

		spirit.DiscardPile.ShouldBeEmpty();
		spirit.ForgottenCards.ShouldBe( [card] );
	}

	[Fact]
	public void ForgettingACardTheSpiritDoesNotHave_RemembersNothing() {
		var spirit = new TestSpirit();
		PowerCard card = spirit.Hand.Single();
		spirit.Forget.ThisCard( card );

		spirit.Forget.ThisCard( card ); // already gone

		spirit.ForgottenCards.Count.ShouldBe( 1 );
	}

	[Fact]
	public void TheForgottenCards_RoundTrip() {
		var gs = new SoloGameState();
		var ctx = new GameStateSerializationContext( gs );
		var original = new TestSpirit();
		PowerCard card = original.Hand.Single();
		original.Forget.ThisCard( card );

		JsonObject json = original.ToJson( ctx );
		var restored = new TestSpirit();
		restored.RestoreFromJson( json, ctx );

		restored.ForgottenCards.Select( c => c.Title ).ShouldBe( [card.Title] );
	}

	[Fact]
	public void ASaveWithoutForgottenCards_RestoresWithNone() {
		var gs = new SoloGameState();
		var ctx = new GameStateSerializationContext( gs );
		JsonObject json = new TestSpirit().ToJson( ctx );
		json.Remove( "ForgottenCards" ); // saved before the list existed

		var restored = new TestSpirit();
		restored.RestoreFromJson( json, ctx );

		restored.ForgottenCards.ShouldBeEmpty();
	}

}
