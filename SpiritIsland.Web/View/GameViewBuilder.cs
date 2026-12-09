namespace SpiritIsland.Web.View;

/// <summary>
/// Projects the live GameState into what a player legitimately sees. Modelled on the MCP server's PlayerObservation, whose
/// rules for what is hidden apply here: invader-deck order and contents, power-card deck order, face-down fear cards,
/// unused invader cards and the unflipped blight card are never read, only counted.
/// Plain engine reads and plain records: nothing here knows about the web.
/// </summary>
public static class GameViewBuilder {

	/// <param name="viewer">The spirit that belongs to the person looking.</param>
	/// <param name="hideOthersCards">At a table with several players: the other spirits' hands and discard piles are not shown (what is in play, their elements and energy are).</param>
	public static GameView Build( GameState gs, Spirit viewer, bool hideOthersCards = false ) {
		ActionScope.Initialize( gs.RootScope ); // engine state is read through the AsyncLocal scope
		var screen = ScreenCoordinates.For( gs ); // positions are sent the way up a screen draws them
		return new GameView(
			gs.RoundNumber, gs.Phase.ToString(),
			FearOf( gs ), BlightOf( gs ), InvadersOf( gs ),
			viewer.SpiritName, [.. gs.Spirits.Select( s => SpiritOf( s, hidden: hideOthersCards && s != viewer ) )],
			[.. gs.Spaces_Unfiltered.Select( s => SpaceOf( s, screen ) )] );
	}

	static FearView FearOf( GameState gs ) => new(
		gs.Fear.TerrorLevel, gs.Fear.EarnedFear, gs.Fear.PoolMax,
		gs.Fear.Deck.Count, // count only; identities are hidden
		// Earned cards lie face down until the next Invader Phase flips them, so only how many are waiting is public.
		gs.Fear.ActivatedCards.Count,
		CardsToNextTerrorLevel( gs.Fear ) );

	/// <summary> The level goes up when the deck is down to the cards of the levels above (the numbers of cards per level are public). </summary>
	static int CardsToNextTerrorLevel( Fear fear ) {
		int above = fear.CardsPerLevel_Initial.Skip( fear.TerrorLevel ).Sum();
		return Math.Max( 0, fear.Deck.Count - above );
	}

	static BlightView BlightOf( GameState gs ) {
		BlightCard card = gs.BlightCard;
		// The card is set up healthy side up without looking at the back, so its name and Blighted Island effect stay
		// hidden until it flips. Only the blight count (printed on the front) is public before then.
		return new BlightView(
			card.CardFlipped,
			card.CardFlipped ? card.Name : null,
			card.CardFlipped ? card.Description : null,
			(int)card.Memento, // the only public accessor of the count
			card.CardFlipped ? LogFilter.BlightOf( card ) : null );
	}

	static InvadersView InvadersOf( GameState gs ) {
		InvaderDeck deck = gs.InvaderDeck;
		InvaderCard? next = deck.Explore.Cards.FirstOrDefault() ?? deck.UnrevealedCards.FirstOrDefault();
		return new InvadersView(
			[.. deck.ActiveSlots.Where( slot => slot != deck.Explore ).Select( slot => new InvaderSlotView( slot.Label, Cards( slot.Cards ) ) )],
			Cards( deck.Discards ),
			// order and contents are hidden. The card in the Explore slot is not flipped until the Invader Phase's Explore step,
			// so it is counted with the deck, not shown. Only its stage, printed on its back, is.
			deck.UnrevealedCards.Count + deck.Explore.Cards.Count,
			next?.InvaderStage );
		static InvaderCardView[] Cards( IEnumerable<InvaderCard> cards ) => [.. cards.Select( c => new InvaderCardView( c.Code, c.InvaderStage ) )];
	}

	static SpiritView SpiritOf( Spirit s, bool hidden = false ) => new(
		s.SpiritName, s.SpiritName, s.Energy, s.Elements.Summary(),
		new PresenceView(
			RevealedOf( s.Presence.Energy ), RevealedOf( s.Presence.CardPlays ),
			s.Presence.EnergyPerTurn, s.Presence.CardPlayPerTurn, s.Presence.Destroyed.Count,
			[.. s.Presence.SacredSites.Select( space => space.SpaceSpec.Label )] ),
		[.. s.GrowthTrack.Groups.Where( g => g.Used ).Select( g => g.ToString() )],
		hidden ? [] : [.. s.Hand.Select( CardOf )], [.. s.InPlay.Select( CardOf )], hidden ? [] : [.. s.DiscardPile.Select( CardOf )],
		[.. s.InnatePowers.Select( p => new InnateView( p.Title,
			[.. p.DrawableOptions.Select( tier => s.Elements.CouldHave( tier.Elements ).ToString() )] ) )] );

	static TrackView RevealedOf( IPresenceTrack track ) {
		List<Track> slots = [.. track.Slots];
		return new TrackView( [.. track.Revealed.Select( slot => slots.IndexOf( slot ) )] );
	}

	internal static CardView CardOf( PowerCard c )
		=> new( c.Title, c.Title, c.Cost, c.Speed.ToString(), c.Elements.BuildElementString( true ), c.RangeText, c.TargetFilter, c.Instructions, c.Artist );

	/// <summary> Token positions come from the same layout the other UIs use, so they are always inside their space. </summary>
	static SpaceView SpaceOf( Space space, ScreenCoordinates screen ) {
		ManageInternalPoints points = new ManageInternalPoints( space.SpaceSpec.Layout ).Init( space );
		return new SpaceView( space.SpaceSpec.Label, [.. space.OfType<IToken>().OrderBy( t => t.Text ).Select( t => TokenOf( space, points, t, screen ) )] );
	}

	static TokenView TokenOf( Space space, ManageInternalPoints points, IToken token, ScreenCoordinates screen ) {
		PointView at = screen.Point( points.GetPointFor( token ) );
		return new TokenView(
			token.Text,
			token is SpiritPresenceToken presence ? "Presence:" + presence.Self.SpiritName : token.Img.ToString(),
			token.Text,
			space[token],
			token.Badge,
			token is HumanToken human ? human.StrifeCount : 0,
			new SpaceToken( space, token ).IsSacredSite,
			at.X, at.Y );
	}
}
