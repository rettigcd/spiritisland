namespace SpiritIsland;

public class BuildEngine {

	public event Func<Space, HumanToken, Task>? BuildComplete;

	public virtual async Task ActivateCard( InvaderCard card ) {
		foreach(var space in BeginCard( card ))
			await DoLandAsync( space );
	}

	/// <summary> Whether the card can be built one land at a time (see <see cref="LandSteps"/>). </summary>
	public bool CanStepByLand => EngineStepping.ActivateCardIsNotOverridden( this, typeof( BuildEngine ) );

	/// <summary> Adds the Build tokens for the card. Returns the lands to build in, in order (this includes lands that already had Build tokens). </summary>
	public Space[] BeginCard( InvaderCard card ) {
		ActionScope.Current.Log( new Log.InvaderActionEntry( "Building:" + card.Code ) );
		AddBuildTokensMatchingCard( card );
		return SpacesWithBuildTokens();
	}

	/// <summary> The lands that still have Build tokens, in order: where a card that was started and saved carries on. </summary>
	public Space[] LandsStillToDo() => SpacesWithBuildTokens();

	/// <summary> All the Builds in the land. </summary>
	public Task DoLandAsync( Space space ) => DoAllBuildsInSpace( space );

	static protected Space[] GetSpacesMatchingCard( InvaderCard card )
		=> ActionScope.Current.Spaces.Where( card.MatchesCard ).ToArray();

	// step 1 - Add Build Tokens in correct spot.
	void AddBuildTokensMatchingCard( InvaderCard card ) {
		var cardDependentBuildSpaces = GetSpacesMatchingCard( card );
		var spacesMatchingCardCriteria = cardDependentBuildSpaces
			.Where( ShouldBuildOnSpace )    // usually because it has invaders on it
			.ToArray();
		foreach(Space space in spacesMatchingCardCriteria)
			space.Adjust(InvaderActionToken.DoBuild, space.SpaceSpec.InvaderActionCount );

		// log any spaces that look like they should get built on but didn't
		var noBuildsSpaceNames = cardDependentBuildSpaces   // Space that should be build on
			.Except( spacesMatchingCardCriteria )    // Spaces that we are actually building on.
			.SelectLabels()
			.ToArray();

		// one line for each land, led by the land like the other Invader log lines ("A3: Town")
		foreach( string label in noBuildsSpaceNames )
			ActionScope.Current.Log( new Log.InvaderActionEntry( $"{label}: No build due to no invaders" ) );
	}

	// step 2 - Build where there are build tokens.
	static Space[] SpacesWithBuildTokens() {

		// Scan for all Build Tokens - both Card-Build-Spaces plus any pre-existing DoBuilds
		// ** May contain more than just Normal Build, due to rule/power that added extra ones.
		return ActionScope.Current.Spaces
			.Where( tokens => 0 < tokens[InvaderActionToken.DoBuild] )
			.OrderBy( tokens => tokens.SpaceSpec.Label )
			.ToArray();
	}

	protected virtual async Task DoAllBuildsInSpace( Space space ) {
		int buildCounts = PullBuildTokens( space );
		while(0 < buildCounts--)
			await TryToDo1Build( space );
	}

	/// <summary> Gets the Build tokens, then clears them. </summary>
	static int PullBuildTokens( Space space ) {
		int buildCounts = space[InvaderActionToken.DoBuild];
		space.Init( InvaderActionToken.DoBuild, 0 );
		return buildCounts;
	}

	/// <summary> Makes 1 attempt to build, may be stopped by Build-Stoppers </summary>
	public async Task TryToDo1Build( Space space ){
		var builtToken = await OneSpacebuilder.ActAsync( space );
		// publish event
		if(builtToken is not null && BuildComplete is not null)
			await BuildComplete(space,builtToken); // Trigger event
	}

	public BuildOnceOnSpace_Default OneSpacebuilder = new BuildOnceOnSpace_Default();

	public virtual bool ShouldBuildOnSpace(Space space ) => space.HasInvaders();

	/// <summary>
	/// Makes Invader-to-Build visible to the current ActionScope
	/// </summary>
	static public readonly ActionScopeValueNullable<HumanTokenClass> InvaderToAdd = new( "InvaderToBuild" );

}
