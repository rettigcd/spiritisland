namespace SpiritIsland.JaggedEarth;

[InnatePower("Let's See What Happens"), Fast, FromPresence(1,Filter.Invaders)]
public class LetsSeeWhatHappens {

	[InnateTier("1 moon,1 fire,2 air","Discard Minor Powers from the deck until you get one that targets a land. Use immediately. All 'up to' instructions must be used at max and ORs treated as ANDs ")]
	static public async Task Option1(TargetSpaceCtx ctx ) {
		await DawCardAndActivateAtMax( ctx );
	}

	[InnateTier("2 moon,1 fire,2 air","You may Forget a Power Card to gain the just-used Power Card and 1 Energy")]
	static public async Task Option2(TargetSpaceCtx ctx ) {

		PowerCard card = await DawCardAndActivateAtMax( ctx );

		// You MAY Forget a Power Card to gain the just-used Power Card and 1 energy.
		if(! await ctx.Self.UserSelectsFirstText( "Keep Card by forgetting another card?", "Yes, keep " + card.Title, "No, thank you." )) return;

		ctx.Self.AddCardToHand( card );
		await ctx.Self.Forget.ACard();

		if(ctx.Self.Hand.Contains( card ))
			ctx.Self.Energy++;
	}

	static async Task<PowerCard> DawCardAndActivateAtMax( TargetSpaceCtx ctx ) {

		// Discard Minor Powers from the deck until you get one that targets a land.
		PowerCard card = DiscardMinorPowersUntilYouTargetLand( ctx.Self );

		// Show to the user what card is being triggered
		await ctx.Self.Select(new A.TypedDecision<IActionFactory>("Perform All Action at Max", [card], Present.Always));

		// Use immediately. All 'up to' instructions must be used at max and 'OR's treated as 'AND's "
		// (a Spirit action: ActionScope.Start is only for non-spirit actions, and this one is owned by the spirit)
		await using var maxScope = await ActionScope.StartSpiritAction(ActionCategory.Spirit_Power, ctx.Self);
		maxScope.MoverFactory = new TrickesterMoverFactory();
		maxScope[ScopeKey] = true; // Cleaning up Messes is a Drag ignores this power


		await card.InvokeOn( new LetsSeeWhatHappensCtx( ctx ) );
		return card;
	}

	/// <summary> Set on the action scope of the card this power uses. </summary>
	public const string ScopeKey = "LetsSeeWhatHappens";

	static PowerCard DiscardMinorPowersUntilYouTargetLand( Spirit self ) {
		PowerCard card;
		do { 
			card = GameState.Current.MinorCards!.FlipNext( self ); 
		} while(card.LandOrSpirit != LandOrSpirit.Land);
		return card;
	}


	// * Runs things at max.  (Pusher,Gatherer)
	class TrickesterMoverFactory : IMoverFactory {
		public TokenMover Gather(Spirit self, Space space) => new TokenMover(self, "Gather", space.Adjacent, space).RunAtMax(true);
		public TokenMover Pusher(Spirit self, SourceSelector sourceSelector, DestinationSelector? dest = null)
			=> new TokenMover(self, "Push", sourceSelector, dest ?? DestinationSelector.Adjacent).RunAtMax(true);
		public DestinationSelector PushDestinations => DestinationSelector.Adjacent;
	}

}