namespace SpiritIsland;

public class ExploreSlot : InvaderSlot {
	public ExploreSlot() : base( "Explore" ) { }

	/// <summary>
	/// Sinlge Entry point for Exploring a card.
	/// </summary>
	protected async override Task ActivateCard_Internal( InvaderCard card, GameState gameState ) {
		card.Flip();
		await Engine.ActivateCard( card, gameState );
	}

	// The Engine is Configured and replaced for different adversaries.
	public ExploreEngine Engine = new ExploreEngine();

	protected override LandSteps? ResumeCard_Internal( InvaderCard card, GameState gameState )
		=> Engine.CanStepByLand ? new LandSteps( Engine.LandsStillToDo(), land => Engine.DoLandAsync( card, land ), () => Engine.EndCardAsync( card, gameState ) ) : null;

	protected override LandSteps? BeginCard_Internal( InvaderCard card, GameState gameState ) {
		if( !Engine.CanStepByLand ) return null;
		card.Flip();
		return new LandSteps( Engine.BeginCard( card ), land => Engine.DoLandAsync( card, land ), () => Engine.EndCardAsync( card, gameState ) );
	}
}
