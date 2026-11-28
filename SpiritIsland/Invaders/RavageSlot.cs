namespace SpiritIsland;

public class RavageSlot : InvaderSlot {
	public RavageSlot() : base( "Ravage" ) { }
	protected override Task ActivateCard_Internal( InvaderCard card, GameState _ ) => Engine.ActivateCard( card );
	public RavageEngine Engine = new RavageEngine();

	protected override LandSteps? ResumeCard_Internal( InvaderCard card, GameState _ )
		=> Engine.CanStepByLand ? new LandSteps( Engine.LandsStillToDo(), Engine.DoLandAsync ) : null;

	protected override LandSteps? BeginCard_Internal( InvaderCard card, GameState _ )
		=> Engine.CanStepByLand ? new LandSteps( Engine.BeginCard( card ), Engine.DoLandAsync ) : null;

	public override List<InvaderCard> GetCardsToAdvance() {
		var result = new List<InvaderCard>();
		for(int i = 0; i < Cards.Count; ++i) {
			if(0 < _holdBackCount) { --_holdBackCount; continue; }
		
			// This is a hack because .Ravage slot is not settable. Habsburg Mining Colony
			// !! If Invader Cards had a property on them like .ShouldAdvance, then we could override that property.
			if(Cards[i].Code.Contains("Salt")) continue;
				
			result.Add( Cards[i] );
			Cards.RemoveAt( i-- ); // post-decrement is correct
		}
		return result;
	}


}
