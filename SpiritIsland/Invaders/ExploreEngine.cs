#nullable enable
namespace SpiritIsland;

public class ExploreEngine {

	public Func<GameState, Task>? Escalation;
	public event Func<GameState,Task>? ExploreForCardComplete;
	public event Func<Space,Task>? ExploredSpace;

	public virtual async Task ActivateCard( InvaderCard card, GameState gameState ) {
		await ExplorePerMarker_ManySpaces_Stoppable( BeginCard( card ), card.TriggersEscalation );
		await EndCardAsync( card, gameState );
	}

	/// <summary> Whether the card can be explored one land at a time (see <see cref="LandSteps"/>). </summary>
	public bool CanStepByLand => EngineStepping.ActivateCardIsNotOverridden( this, typeof( ExploreEngine ) );

	/// <summary> Adds the Explore tokens for the card. Returns the lands to explore, in order. </summary>
	public Space[] BeginCard( InvaderCard card ) {
		ActionScope.Current.Log( new Log.InvaderActionEntry( "Exploring:" + card.Code ) );
		return PreExplore( card );
	}

	/// <summary> The lands that still have Explore tokens, in order: where a card that was started and saved carries on. </summary>
	public Space[] LandsStillToDo() => ActionScope.Current.Spaces.Where( x => x[InvaderActionToken.DoExplore] > 0 ).ToArray();

	/// <summary> All the Explores in the land. </summary>
	public Task DoLandAsync( InvaderCard card, Space land ) => ExplorePerMarker_1Space_Stoppable( card.TriggersEscalation, land );

	/// <summary> What comes after the last land: Escalation, then the card-complete event. </summary>
	public async Task EndCardAsync( InvaderCard card, GameState gameState ) {
		if( card.TriggersEscalation && Escalation != null )
			await Escalation(gameState);

		if(ExploreForCardComplete is not null)
			await ExploreForCardComplete(gameState);
	}

	/// <summary> What explores: the Ocean, and any land with a Town or City. </summary>
	static bool IsExplorerSource( Space space ) => space.SpaceSpec.IsOcean || space.HasAny( Human.Town_City );

	/// <summary>
	/// Where an Explorer that is added to this land comes from: the first of the places that can explore into it, by label (the Ocean next to it, or
	/// a land with a Town or City, which may be this land itself). Null if there is none (something else is adding the Explorer).
	/// </summary>
	static Space? SourceOf( Space destination )
		=> ActionScope.Current.Spaces_Existing
			.Where( IsExplorerSource )
			.Where( source => !source.ModsOfType<ISkipExploreFrom>().Any() )
			.Where( source => new ExploreRoute { Source = source, Destination = destination }.IsValid
				&& (source == destination || source.Adjacent_ForInvaders.Contains( destination )) )
			.OrderBy( source => source.SpaceSpec.Label )
			.FirstOrDefault();

	static protected Space[] PreExplore( InvaderCard card ) {

		// Modify
		var sources = ActionScope.Current.Spaces_Existing
			.Where( IsExplorerSource )
			.Where( ss => !ss.ModsOfType<ISkipExploreFrom>().Any() )
			.ToHashSet();

		var exploreRoutes = sources.SelectMany(
			source=>source.Adjacent_ForInvaders.Union(new []{source})
				.Where( card.MatchesCard )
				.Select(dst => new ExploreRoute { Source = source, Destination = dst })
			)
			.OrderBy( route => route.Destination.SpaceSpec.Label )
			.ThenBy( route => route.Source.SpaceSpec.Label )
			.ToArray();

		var spacesWeExplore = exploreRoutes
			.Where( rt => rt.IsValid )
			.Select( rt => rt.Destination )
			.Distinct()
			.OrderBy( x => x.SpaceSpec.Label )
			.ToArray();


		foreach(var x in spacesWeExplore)
			x.Adjust(InvaderActionToken.DoExplore, x.SpaceSpec.InvaderActionCount );

		return ActionScope.Current.Spaces
			.Where( x => x[InvaderActionToken.DoExplore] > 0 )
			.ToArray();
	}

	protected async Task ExplorePerMarker_ManySpaces_Stoppable( Space[] tokenSpacesToExplore, bool escalation ) {
		foreach(var exploredSpace in tokenSpacesToExplore)
			await ExplorePerMarker_1Space_Stoppable( escalation, exploredSpace );
	}

	async Task ExplorePerMarker_1Space_Stoppable( bool escalation, Space exploredSpace ) {
		int markerCount = exploredSpace[InvaderActionToken.DoExplore];
		exploredSpace.Init(InvaderActionToken.DoExplore, 0 );
		while(0 < markerCount--) {
			await using ActionScope actionScope = await ActionScope.Start( ActionCategory.Invader );
			await Explore_1Space_Stoppable( exploredSpace, escalation );
		}
	}

	protected virtual async Task Explore_1Space_Stoppable( Space space, bool escalation ) {

		foreach(ISkipExploreTo stopper in space.ModsOfType<ISkipExploreTo>().ToArray())
			if(await stopper.Skip( space ))
				return;

		ActionScope.Current.Log( new Log.SpaceExplored( space.SpaceSpec, SourceOf( space )?.SpaceSpec ) );
		await AddToken( space );
		if(ExploredSpace is not null) 
			await ExploredSpace( space );
	}

	protected virtual async Task AddToken( Space space ) 
		=> await space.AddDefaultAsync( Human.Explorer, 1, AddReason.Explore );
}
