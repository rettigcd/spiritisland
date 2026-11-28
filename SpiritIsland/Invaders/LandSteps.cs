namespace SpiritIsland;

/// <summary>
/// One Invader card, resolved one land at a time instead of all at once. <see cref="Lands"/> are the lands to act on, in order
/// (the action tokens are already on them); <see cref="DoLandAsync"/> resolves all of one land's actions, and
/// <see cref="EndAsync"/> does what comes after the last land (when <see cref="HasEnd"/>). Doing every land and then the end gives
/// the same result as the engine's own ActivateCard, which is built from these steps.
/// </summary>
public sealed class LandSteps( Space[] lands, Func<Space, Task> doLand, Func<Task>? end = null ) {

	public Space[] Lands { get; } = lands;

	public Task DoLandAsync( Space land ) => doLand( land );

	/// <summary> True when something has to be done after the last land (Explore: Escalation and the card-complete event). </summary>
	public bool HasEnd => end is not null;

	public Task EndAsync() => end?.Invoke() ?? Task.CompletedTask;

	/// <summary> A card that is skipped: nothing to do. </summary>
	public static LandSteps None => new( [], _ => Task.CompletedTask );
}

static class EngineStepping {

	/// <summary>
	/// An engine can be stepped by land unless a subclass replaced its ActivateCard (Scotland, Habsburg, Russia level 6): what that does
	/// is not known, so such a card is run whole.
	/// </summary>
	public static bool ActivateCardIsNotOverridden( object engine, Type engineType )
		=> engine.GetType().GetMethod( "ActivateCard" )?.DeclaringType == engineType;
}
