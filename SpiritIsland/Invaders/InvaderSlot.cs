namespace SpiritIsland;

/// <summary>
/// The Engine + card management
/// </summary>
public abstract class InvaderSlot( string label ) : IHaveMemento {

	public string Label { get; } = label; public List<InvaderCard> Cards { get; } = [];
	public void HoldNextBack() { _holdBackCount++; }
	public void SkipNextNormal() { _skipCount++; }
	public virtual async Task Execute( GameState gs ) {
		foreach( var card in Cards )
			await ActivateCard(card, gs );
		await ActionComplete.InvokeAsync(gs);
	}

	/// <summary>
	/// The normal Activate-Card action.
	/// May be skipped if Skip-next-N-actions has been called on slot.
	/// </summary>
	public async Task ActivateCard(InvaderCard card, GameState gs) {
		if( 0 < _skipCount )
			_skipCount--;
		else
			await ActivateCard_Internal(card, gs);
	}

	/// <summary>
	/// All Builds, or all Explores, or all Ravages
	/// </summary>
	public readonly AsyncEvent<GameState> ActionComplete = new AsyncEvent<GameState>();

	public virtual List<InvaderCard> GetCardsToAdvance() {
		var result = new List<InvaderCard>();
		for(int i=0; i < Cards.Count; ++i)
			if(0 < _holdBackCount)
				--_holdBackCount;
			else {
				result.Add(Cards[i]);
				Cards.RemoveAt(i--); // post-decrement is correct
			}
		return result;
	}

	protected abstract Task ActivateCard_Internal( InvaderCard card, GameState gameState);

	/// <summary>
	/// Starts the card to be resolved one land at a time: adds its action tokens and returns the lands (see <see cref="LandSteps"/>).
	/// A card that is skipped (Skip-next-N-actions) returns <see cref="LandSteps.None"/>. Returns null when this slot's engine
	/// cannot be stepped by land; run the card whole with <see cref="ActivateCard"/> then.
	/// </summary>
	public LandSteps? BeginCard( InvaderCard card, GameState gs ) {
		if( 0 < _skipCount ) {
			_skipCount--;
			return LandSteps.None;
		}
		return BeginCard_Internal( card, gs );
	}

	protected virtual LandSteps? BeginCard_Internal( InvaderCard card, GameState gs ) => null;

	/// <summary>
	/// Carries on a card that <see cref="BeginCard"/> started before the game was saved: its action tokens are already on the lands, so
	/// this adds none; it returns the lands that still have some (see <see cref="LandSteps"/>). Null when the engine cannot be stepped by land.
	/// </summary>
	public LandSteps? ResumeCard( InvaderCard card, GameState gs ) => ResumeCard_Internal( card, gs );

	protected virtual LandSteps? ResumeCard_Internal( InvaderCard card, GameState gs ) => null;

	/// <summary> What happens after the slot's last card: all Builds, or all Explores, or all Ravages are done. </summary>
	public Task CompleteAsync( GameState gs ) => ActionComplete.InvokeAsync( gs );

	#region Json

	/// <summary> Same field list as MyMemento below. Engine isn't captured - like MyMemento, it's
	/// assumed setup-time-stable, not per-turn state. </summary>
	public JsonArray ToJson() => new JsonArray(
		_skipCount, _holdBackCount,
		new JsonArray( Cards.Select( c => (JsonNode)c.ToJson() ).ToArray() )
	);

	/// <summary> Restores onto this existing slot (Explore/Build/Ravage are fixed, always-present
	/// instances on an InvaderDeck) rather than constructing a new one - InvaderSlot is abstract and
	/// its subclasses carry their own pluggable Engine that this doesn't try to reconstruct. </summary>
	public void RestoreFromJson( JsonArray json ) {
		_skipCount = json[0]!.GetValue<int>();
		_holdBackCount = json[1]!.GetValue<int>();
		Cards.SetItems( ( (JsonArray)json[2]! ).Select( n => InvaderCardRegistry.Deserialize( (JsonArray)n! ) ).ToArray() );
	}

	#endregion Json

	object IHaveMemento.Memento {
		get => new MyMemento(this);
		set => ((MyMemento)value).Restore(this);
	}

	class MyMemento {
		public MyMemento(InvaderSlot slot) {
			_cards = [..slot.Cards];
			_flipped = [.._cards.Select(x=>x.Flipped)];
			_skipCount = slot._skipCount;
			_holdBackCount = slot._holdBackCount;
		}
		public void Restore(InvaderSlot slot ) {
			slot.Cards.SetItems( _cards );
			for(int i=0;i< _cards.Length; ++i) slot.Cards[i].Flipped = _flipped[i];
			slot._skipCount = _skipCount;
			slot._holdBackCount = _holdBackCount;
		}
		readonly int _skipCount;
		readonly int _holdBackCount;
		readonly InvaderCard[] _cards;
		readonly bool[] _flipped;
	}

	int _skipCount = 0;
	protected int _holdBackCount = 0;
}
