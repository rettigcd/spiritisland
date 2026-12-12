namespace SpiritIsland;

// ** NOTE **
// Repeat != Replay
// Repeat => a card in play may be activated a 2nd time (already in play so no new elements added)
// Play => a card in Hand may be played (new elements added)

/// <summary>
/// A card already in Play, may be Activated an additional time. (no new elements)
/// </summary>
public class RepeatCardForCost( string exclude = "" ) : IActionFactory, ISerializableActionFactory {

	public bool CouldActivateDuring( Phase speed, Spirit _ )
		=> speed == Phase.Fast || speed == Phase.Slow;

	string IOption.Text => Title;

	public virtual string Title => "Repeat Card for Cost";

	public async Task ActivateAsync( Spirit self ) {

		PowerCard[] options = GetCardOptions( self, GameState.Current.Phase );
		if(options.Length == 0) return;

		PowerCard? powerCard = await self.SelectPowerCard( "Select card to repeat", 1, options, CardUse.Repeat, Present.Always );
		if(powerCard == null) return;

		self.Energy -= powerCard.Cost;
		self.AddActionFactory( powerCard );

	}

	public virtual PowerCard[] GetCardOptions( Spirit self, Phase phase ) {
		int maxCardCost = self.Energy;
		PowerCard[] options = self.UsedActions.OfType<PowerCard>() // can't use Discard pile because those cards are from prior rounds.
			.Where( card => card.Title != _exclude )
			.Where( card => card.CouldActivateDuring( phase, self ) )
			.Where( card => card.Cost <= maxCardCost )
			.Distinct() // a card already repeated this turn is in UsedActions twice, and a choice can't offer it twice
			.ToArray();
		return options;
	}

	readonly protected string _exclude = exclude;

	#region Json

	protected virtual string Tag => "RepeatCardForCost";

	public virtual JsonArray ToJson( ISerializationContext ctx ) => new JsonArray( Tag, _exclude );

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> ActionFactoryRegistry.Register( "RepeatCardForCost", ( json, ctx ) => new RepeatCardForCost( json[1]!.GetValue<string>() ) );

	#endregion Json

}

public class RepeatCheapestCardForCost( string exclude = "" ) : RepeatCardForCost(exclude) {
	public override PowerCard[] GetCardOptions( Spirit self, Phase phase ) {
		IGrouping<int,PowerCard>? cheapest = base.GetCardOptions(self,phase)
			.GroupBy( pc => pc.Cost )  // group with lowest cost
			.OrderBy( grp => grp.Key )
			.FirstOrDefault(); // all the cards in the 1st group; none when there is nothing to repeat
		return cheapest is null ? [] : [.. cheapest];
	}

	#region Json

	protected override string Tag => "RepeatCheapestCardForCost";

	[ModuleInitializer]
	internal static void RegisterCheapestSerialization()
		=> ActionFactoryRegistry.Register( "RepeatCheapestCardForCost", ( json, ctx ) => new RepeatCheapestCardForCost( json[1]!.GetValue<string>() ) );

	#endregion Json

}
