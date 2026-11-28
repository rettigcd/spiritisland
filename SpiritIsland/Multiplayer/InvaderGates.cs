namespace SpiritIsland.Multiplayer;

/// <summary>
/// One unit of the Invader phase: a Fear card, or one land's Ravage, Build or Explore, or the finish of a card. <see cref="Gate"/> is
/// "Fear", "Ravage", "Build" or "Explore" (a slot of an adversary keeps its own label).
/// </summary>
public record InvaderUnit( string Gate, string Label );

/// <summary>
/// The Invader phase of a multiplayer game, cut into units that are resolved strictly one at a time: each Fear card is resolved
/// before the next one starts, and each land's actions (Ravage, Build or Explore) are resolved before the next land. The gates run in
/// the order of the phase: Fear (after the pre-invader actions), Ravage, Build, Explore (then the deck advances).
/// What a unit asks, and of whom, is up to the engine code it runs: a Fear card asks each spirit its own part, and a land's actions ask
/// the spirit of the land's board. This class only decides what runs next.
/// </summary>
/// <remarks>
/// <see cref="Peek"/> runs the parts of the phase that ask nobody (adding a card's action tokens) to find the next unit, so call it,
/// like <see cref="RunNextAsync"/>, only where the game may be changed. A card whose engine cannot be stepped by land (Scotland,
/// Habsburg, Russia level 6) is one unit for the whole card. A slot's "all done" event is a unit only when something listens to it.
/// </remarks>
public class InvaderGates( GameState gs ) {

	/// <summary> The next unit, or null when the phase is finished. </summary>
	public InvaderUnit? Peek() {
		while( _next is null && _stage != Stage.Done ) {
			switch( _stage ) {

				case Stage.PreInvader:
					_next = new InvaderUnit( "Fear", "Pre-invader actions" );
					_run = async () => {
						await gs.RunPreInvaderActions();
						_stage = Stage.Fear;
					};
					break;

				case Stage.Fear:
					if( 0 < gs.Fear.ActivatedCards.Count ) {
						_next = new InvaderUnit( "Fear", "Fear card: " + gs.Fear.ActivatedCards.Peek().Text );
						_run = async () => { await gs.Fear.ResolveNextActivatedCard(); };
					} else {
						gs.CheckWinLoss();
						_stage = Stage.Slots;
					}
					break;

				case Stage.Slots:
					PeekSlots();
					break;

				case Stage.Advance:
					_next = new InvaderUnit( "Explore", "Advance the Invader deck" );
					_run = async () => {
						await gs.InvaderDeck.AdvanceAsync();
						await gs.RunPostInvaderActions();
						_stage = Stage.Done;
					};
					break;
			}
		}
		return _next;
	}

	/// <summary> Resolves the unit <see cref="Peek"/> returns. </summary>
	public async Task RunNextAsync() {
		if( Peek() is null )
			throw new InvalidOperationException( "The Invader phase is finished." );
		Func<Task> run = _run!;
		_next = null;
		_run = null;
		await run();
	}

	void PeekSlots() {
		List<InvaderSlot> slots = gs.InvaderDeck.ActiveSlots;
		if( slots.Count <= _slot ) {
			_stage = Stage.Advance;
			return;
		}
		InvaderSlot slot = slots[_slot];

		if( _cardIndex < slot.Cards.Count ) {
			InvaderCard card = slot.Cards[_cardIndex];

			if( _steps is null ) {
				_steps = slot.BeginCard( card, gs ); // adds the card's action tokens; asks nobody
				if( _steps is null ) { // its engine cannot be stepped by land: the whole card is one unit
					_next = new InvaderUnit( slot.Label, $"{slot.Label}: {card.Code}" );
					_run = async () => {
						await slot.ActivateCard( card, gs );
						NextCard();
					};
					return;
				}
				_landIndex = 0;
				_endPending = _steps.HasEnd;
			}

			if( _landIndex < _steps.Lands.Length ) {
				LandSteps steps = _steps;
				Space land = steps.Lands[_landIndex];
				_next = new InvaderUnit( slot.Label, $"{slot.Label}: {land.SpaceSpec.Label}" );
				_run = async () => {
					await steps.DoLandAsync( land );
					++_landIndex;
				};
				return;
			}

			if( _endPending ) {
				LandSteps steps = _steps;
				_next = new InvaderUnit( slot.Label, $"{slot.Label}: finish {card.Code}" );
				_run = async () => {
					await steps.EndAsync();
					_endPending = false;
				};
				return;
			}

			NextCard();
			return;
		}

		if( !_slotCompleted && slot.ActionComplete.HasHandlers ) {
			_next = new InvaderUnit( slot.Label, $"{slot.Label}: all done" );
			_run = async () => {
				await slot.CompleteAsync( gs );
				_slotCompleted = true;
			};
			return;
		}

		gs.CheckWinLoss();
		++_slot;
		_cardIndex = 0;
		_steps = null;
		_slotCompleted = false;
	}

	void NextCard() {
		++_cardIndex;
		_steps = null;
	}

	enum Stage { PreInvader, Fear, Slots, Advance, Done }

	Stage _stage = Stage.PreInvader;
	int _slot;
	int _cardIndex;
	LandSteps? _steps;
	int _landIndex;
	bool _endPending;
	bool _slotCompleted;

	InvaderUnit? _next;
	Func<Task>? _run;
}
