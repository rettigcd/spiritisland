namespace SpiritIsland.BranchAndClaw;

public class AidFromLesserSpirits : BlightCard {

	public AidFromLesserSpirits():base("Aid from Lesser Spirits", "Immediatly, draw 1 Minor Power Card per player plus 1 more.  Give 1 to each Spirit.  They may be used every turn as if played, but cost no Card Plays/Energy.  Place unselected card in Minor Powers discard pile.", 2 ) { }

	public override BaseCmd<GameState> Immediately => 

		new BaseCmd<GameState>("Distribute N+1 cards to players that can play for free each round.", async gs => {

			// Draw 1 minor power card per player plus 1 more.
			var cards = gs.MinorCards!.Flip(gs.Spirits.Length+1, seat: 0); // the spirit that picks first (seat 0) flips all of them from its own pile
			foreach(var spirit in gs.Spirits ){

				// Give 1 to each spirit.
				// (can't use TakeCard because that adds it to hand.)
				PowerCard card = (await spirit.SelectPowerCard("Pick card to play every turn for free.", 1, cards, CardUse.AddToHand, Present.Always))!;
				cards.Remove(card);

				// They may be used every turn as if played, but cost no card plays/energy.
				// (don't put card in hand, because we don't want them discarding or forgetting, or playing normally.)
				// (Just add it and its elements every time.)
				// (a mod, not a handler on EnergyCollected, so that it is saved with the spirit)
				spirit.Mods.Add( new FreeCardEachTurn( card ) );

			}

			// Place unselected cards into the minor powers discard pile.
			gs.MinorCards.Discard(cards);

		} );

	/// <summary> The card the spirit may use every turn as if played: added, with its elements, each time the spirit collects its energy. </summary>
	class FreeCardEachTurn( PowerCard card ) : IRunAfterEnergyCollected, ISerializableSpiritMod {

		public PowerCard Card { get; } = card;

		void IRunAfterEnergyCollected.EnergyWasCollected( Spirit spirit ) {
			spirit.AddActionFactory( Card );
			spirit.Elements.Add( Card.Elements );
		}

		JsonArray ISerializableSpiritMod.ToJson( ISerializationContext ctx ) => new JsonArray( Tag, Card.ToJson() );

		public const string Tag = "AidFromLesserSpirits";
	}

	[ModuleInitializer]
	internal static void RegisterSerialization() {
		BlightCardRegistry.Register( nameof( AidFromLesserSpirits ), ( json, ctx ) => new AidFromLesserSpirits() );
		SpiritModRegistry.Register( FreeCardEachTurn.Tag, ( spirit, json, ctx ) => {
			PowerCard card = PowerCardRegistry.Deserialize( json[1]! );
			// (restoring onto a game that already has it, such as a rollback, must not add it twice)
			if( !spirit.Mods.OfType<FreeCardEachTurn>().Any( m => m.Card.Title == card.Title ) )
				spirit.Mods.Add( new FreeCardEachTurn( card ) );
		} );
	}

}