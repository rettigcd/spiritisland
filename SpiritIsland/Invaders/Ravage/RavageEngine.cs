namespace SpiritIsland;

public class RavageEngine {

	/// <summary>
	/// Hook for a ravage engine that caches a direct reference to one of its own island-mod tokens (e.g.
	/// Russia L6's RecordBlightAdded). Replaying
	/// Init on a restored GameState reconstructs the engine and a fresh copy of that token together, but
	/// Tokens_ForIsland.FromJson then wipes/replaces island mods from the JSON snapshot - orphaning the
	/// engine's cached reference. A restore driver should call this (with the same ISerializationContext
	/// used for that wipe) once tokens are restored, so the engine can re-point at whatever instance
	/// actually ended up live. No-op by default; only overridden where such a gap actually exists.
	/// </summary>
	public virtual void ResolveAfterTokensRestored( ISerializationContext ctx ) { }

	protected virtual bool MatchesCardForRavage( InvaderCard card, Space space ) => card.MatchesCard( space );

	public virtual async Task ActivateCard( InvaderCard card ) {
		foreach(var ravageSpace in BeginCard( card ))
			await DoLandAsync( ravageSpace );
	}

	/// <summary> Whether the card can be ravaged one land at a time (see <see cref="LandSteps"/>). </summary>
	public bool CanStepByLand => EngineStepping.ActivateCardIsNotOverridden( this, typeof( RavageEngine ) );

	/// <summary> Adds the Ravage tokens for the card. Returns the lands to ravage, in order (this includes lands that already had Ravage tokens). </summary>
	public Space[] BeginCard( InvaderCard card ) {
		ActionScope.Current.Log( new Log.InvaderActionEntry( "Ravaging:" + card.Code ) );
		var ravageSpacesMatchingCard = ActionScope.Current.Spaces
			.Where( ss => MatchesCardForRavage( card, ss ) )
			.ToList();

		// find ravage spaces that have invaders
		var ravageSpacesWithInvaders = ravageSpacesMatchingCard
			.Where( tokens => tokens.HasInvaders() )
			.ToArray();

		// Add Ravage tokens to spaces with invaders
		foreach(var s in ravageSpacesWithInvaders)
			s.Adjust(InvaderActionToken.DoRavage, s.SpaceSpec.InvaderActionCount );

		// get spaces with just-added Ravages + any previously added ravages
		return ActionScope.Current.Spaces
			.Where( ss => ss[InvaderActionToken.DoRavage] > 0 )
			.ToArray();
	}

	/// <summary> The lands that still have Ravage tokens, in order: where a card that was started and saved carries on. </summary>
	public Space[] LandsStillToDo() => ActionScope.Current.Spaces.Where( ss => ss[InvaderActionToken.DoRavage] > 0 ).ToArray();

	/// <summary> All the Ravages in the land. </summary>
	public Task DoLandAsync( Space ravageSpace ) => DoAllRavagesOn1Space( ravageSpace );

	static async Task DoAllRavagesOn1Space( Space ravageSpace ) {
		int ravageCount = PullRavageTokens( ravageSpace );

		while(0 < ravageCount--)
			await ravageSpace.Ravage();
	}

	static int PullRavageTokens( Space ravageSpace ) {
		int ravageCount = ravageSpace[InvaderActionToken.DoRavage];
		ravageSpace.Init(InvaderActionToken.DoRavage, 0 );
		return ravageCount;
	}

}
