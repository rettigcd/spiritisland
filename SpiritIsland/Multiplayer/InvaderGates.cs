namespace SpiritIsland.Multiplayer;

/// <summary>
/// One action of the Invader phase: a Fear card, or one land's Ravage, Build or Explore, or the finish of a card. <see cref="Gate"/> is
/// "Fear", "Ravage", "Build" or "Explore" (a slot of an adversary keeps its own label).
/// </summary>
public record InvaderAction( string Gate, string Label );

/// <summary>
/// The Invader phase of a multiplayer game, cut into actions that are resolved strictly one at a time: each Fear card is resolved
/// before the next one starts, and each land's actions (Ravage, Build or Explore) are resolved before the next land. The gates run in
/// the order of the phase: Fear (after the pre-invader actions), Ravage, Build, Explore (then the deck advances).
/// What an action asks, and of whom, is up to the engine code it runs: a Fear card asks each spirit its own part, and a land's actions ask
/// the spirit of the land's board. This class only decides what runs next.
/// </summary>
/// <remarks>
/// <see cref="Peek"/> runs the parts of the phase that ask nobody (adding a card's action tokens) to find the next action, so call it,
/// like <see cref="RunNextAsync"/>, only where the game may be changed. A card whose engine cannot be stepped by land (Scotland,
/// Habsburg, Russia level 6) is one action for the whole card. A slot's "all done" event is an action only when something listens to it.
/// </remarks>
public class InvaderGates( GameState gs ) {

	/// <summary> The next action, or null when the phase is finished. </summary>
	public InvaderAction? Peek() {
		while( _next is null && _stage != Stage.Done ) {
			switch( _stage ) {

				case Stage.PreInvader:
					_next = new InvaderAction( "Fear", "Pre-invader actions" );
					_run = async () => {
						await gs.RunPreInvaderActions();
						_stage = Stage.Fear;
					};
					break;

				case Stage.Fear:
					if( 0 < gs.Fear.ActivatedCards.Count ) {
						_next = new InvaderAction( "Fear", "Fear card: " + gs.Fear.ActivatedCards.Peek().Text );
						_run = async () => {
							await gs.Fear.ResolveNextActivatedCard();
							gs.CheckWinLoss(); // a card can earn the last fear card (Terror Level 4) before the next resolves
						};
					} else {
						gs.CheckWinLoss();
						_stage = Stage.Slots;
					}
					break;

				case Stage.Slots:
					PeekSlots();
					break;

				case Stage.Advance:
					_next = new InvaderAction( "Explore", "Advance the Invader deck" );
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

	/// <summary> Resolves the action <see cref="Peek"/> returns. </summary>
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
				// Adds the card's action tokens (asks nobody). A card that was started before the game was saved carries on instead:
				// its tokens are on the lands already, so only the lands that still have some are left.
				bool resumed = _resumeBegunCard;
				_resumeBegunCard = false;
				_steps = resumed ? slot.ResumeCard( card, gs ) : slot.BeginCard( card, gs );
				if( _steps is null ) { // its engine cannot be stepped by land: the whole card is one action
					_next = new InvaderAction( slot.Label, $"{slot.Label}: {card.Code}" );
					_run = async () => {
						await slot.ActivateCard( card, gs );
						NextCard();
					};
					return;
				}
				_landIndex = 0;
				if( !resumed )
					_endPending = _steps.HasEnd; // (after a load it was restored)
			}

			if( _landIndex < _steps.Lands.Length ) {
				LandSteps steps = _steps;
				Space land = steps.Lands[_landIndex];
				_next = new InvaderAction( slot.Label, $"{slot.Label}: {land.SpaceSpec.Label}" );
				_run = async () => {
					await steps.DoLandAsync( land );
					++_landIndex;
				};
				return;
			}

			if( _endPending ) {
				LandSteps steps = _steps;
				_next = new InvaderAction( slot.Label, $"{slot.Label}: finish {card.Code}" );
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
			_next = new InvaderAction( slot.Label, $"{slot.Label}: all done" );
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

	#region Json

	/// <summary>
	/// [ stage, slot, card, a card has been started, its end is still to do, the slot's "all done" has run ]. The next action and the lands of a
	/// started card are not saved: they are worked out again from the game (the lands that still have action tokens). Only valid between
	/// actions.
	/// </summary>
	// (a game that was loaded and is saved again before its next step still has a begun card: that is the flag, not _steps)
	public JsonArray ToJson() => new( (int)_stage, _slot, _cardIndex, _steps is not null || _resumeBegunCard, _endPending, _slotCompleted );

	public void RestoreFromJson( JsonArray json ) {
		_stage = (Stage)json[0]!.GetValue<int>();
		_slot = json[1]!.GetValue<int>();
		_cardIndex = json[2]!.GetValue<int>();
		_resumeBegunCard = json[3]!.GetValue<bool>();
		_endPending = json[4]!.GetValue<bool>();
		_slotCompleted = json[5]!.GetValue<bool>();
		_steps = null;
		_landIndex = 0;
		_next = null;
		_run = null;
	}

	#endregion Json

	enum Stage { PreInvader, Fear, Slots, Advance, Done }

	Stage _stage = Stage.PreInvader;
	int _slot;
	int _cardIndex;
	LandSteps? _steps;
	int _landIndex;
	bool _endPending;
	bool _slotCompleted;
	bool _resumeBegunCard; // set by a load: the current card was started before the save

	InvaderAction? _next;
	Func<Task>? _run;
}
