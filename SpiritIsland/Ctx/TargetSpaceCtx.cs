namespace SpiritIsland;

/// <summary>
/// Scoped to a single ActionScope.  Don't reuse between action scopes.
/// </summary>
/// <param name="self"></param>
/// <param name="target"></param>
public class TargetSpaceCtx( Spirit self, SpaceSpec target ) : IHaveASpirit {

	#region private fields
	InvaderBinding? _invadersRO;
	BoundPresence_ForSpace? _presence;
	#endregion

	public SpaceSpec SpaceSpec { get; } = target ?? throw new ArgumentNullException( nameof( target ) );

	#region constructors

	public Spirit Self { get; } = self;

	#endregion

	#region Parts from SelfCtx

	// ========== Parts from SelfCtx ===========

	public Task<bool> YouHave( string elementString ) => Self.Elements.YouHave( elementString );

	// public Task<T?> SelectAsync<T>( A.TypedDecision<T> originalDecision ) where T : class, IOption => Self.SelectAsync<T>( originalDecision );

	public TargetSpaceCtx TargetSpec( SpaceSpec space ) => Self.Target( space ); // !!! OLD - remove
	public TargetSpaceCtx Target( Space space ) => Self.Target(space.SpaceSpec);

	#endregion

	/// <summary> adds Target to Fear context </summary>
	public Task AddFear(int count) => Space.AddFear(count);

	// overridden by Trickster to Select-All - !!! Could be put on Spirit to make easier to override, then we could seal this class.
	// !!! Check usages of Cmd.Pick1 and reroute through here for all Spirit Powers - so Trickster can do all.
	public virtual async Task SelectActionOption( params IActOn<TargetSpaceCtx>[] options ) {
		IActOn<TargetSpaceCtx>[] applicable = options
			.Where( opt => opt != null && opt.IsApplicable( this ) )
			.ToArray();

		string? text = await Self.SelectText( "Select Power Option", applicable.Select( a => a.Description ).ToArray(), Present.AutoSelectSingle );

		if(text is not null && text != TextOption.Done.Text) {
			var selectedOption = applicable.Single( a => a.Description == text );
			await selectedOption.ActAsync( this );
		}
	}

	public bool MatchesRavageCard => GameState.Current.InvaderDeck.Ravage.Cards.Any(c=>c.MatchesCard(Space));
	public bool MatchesBuildCard => GameState.Current.InvaderDeck.Build.Cards.Any(c=>c.MatchesCard(Space));

	public Space Space => _space ??= SpaceSpec.ScopeSpace;
	Space? _space;

	#region Token Shortcuts
	public void Defend(int defend) => Scope.Defender.Defend( Space, defend );
	public void Isolate() => Space.Isolate();

	public BeastBinding Beasts              => Space.Beasts;
	public TokenBinding Disease             => Space.Disease;
	public TokenBinding Wilds               => Space.Wilds;
	public TokenBinding Vitality            => Space.Vitality;
	public TokenBinding Badlands			=> Space.Badlands;
	public BlightTokenBinding Blight        => Space.Blight;
	public DahanBinding Dahan    => Space.Dahan;
	public Task AddDefault( HumanTokenClass tokenClass, int count, AddReason addReason = AddReason.Added )
		=> Space.AddDefaultAsync( tokenClass, count, addReason );
	public Task Remove( IToken token, int count, RemoveReason reason = RemoveReason.Removed )
		=> Space.RemoveAsync( token, count, reason );

	#endregion

	// This is different than Push / Gather which ManyMinds adjusts, this is straight 'Move' that is not adjusted.
	/// <returns>Destination</returns>
	public async Task<Space?> MoveTokensToSingleLand( int max, TargetCriteria targetCriteria, params ITokenClass[] tokenClass ) {

		Space? destination = null;

		await new TokenMover(Self,"Move",
			sourceSelector: SourceSelector.UseQuota(new Quota().AddGroup(max, tokenClass)),
			destinationSelector: new DestinationSelector( Range( targetCriteria ) )
				.Config( Distribute.ToASingleLand )
				.Track( to => destination = to )
		).DoUpToN();

		return destination;
	}

	#region Push

	public Task PushUpToNDahan( int countToPush ) => PushUpTo( countToPush, Human.Dahan );

	public Task<Space[]> PushDahan( int countToPush ) => Push( countToPush, Human.Dahan );

	/// <summary>
	/// "Any number" (int.MaxValue, which a quota never counts down) is the number here now, so a piece pushed back in
	/// (Confounding Mists next door) isn't pushed again, for ever (self-play, Serpent seed 29: Retreat). A finite count is
	/// kept as it is: a piece that can't leave (Stubborn Solidity) still uses one up.
	/// </summary>
	int AtMostWhatIsHere( int count, ITokenClass[] groups ) => count == int.MaxValue ? Space.SumAny( groups ) : count;

	/// <returns>Spaces pushed too.</returns>
	public async Task PushUpTo( int countToPush, params ITokenClass[] groups ) {
		await SourceSelector
			.UseQuota(new Quota().AddGroup( AtMostWhatIsHere( countToPush, groups ), groups ))
			.PushUpToN(Self);
	}

	public async Task<Space[]> Push( int countToPush, params ITokenClass[] groups ) {
		List<Space> destinations = [];
		await SourceSelector
			.UseQuota(new Quota().AddGroup( AtMostWhatIsHere( countToPush, groups ), groups ))
			.ConfigDestination( d=>d.Track( to => destinations.Add(to) ) )
			.PushN( Self );
		return destinations.Distinct().ToArray();
	}

	public SourceSelector SourceSelector => Space.SourceSelector;

	#endregion Push

	#region Gather

	// Binds to Dahan
	public Task GatherUpToNDahan( int dahanToGather )
		=> GatherUpTo( dahanToGather, Human.Dahan );

	public Task GatherDahan( int countToGather )
		=> Gather( countToGather, Human.Dahan);

	public Task GatherUpTo( int countToGather, params ITokenClass[] groups )
		=> Gatherer.UseQuota(new Quota().AddGroup(countToGather, groups)).DoUpToN();

	public Task Gather( int countToGather, params ITokenClass[] groups )
		=> Gatherer.UseQuota(new Quota().AddGroup(countToGather,groups)).DoN();

	public TokenMover Gatherer => Scope.MoverFactory.Gather(Self, Space);

	#endregion Gather

	/// <summary> Use this for Power-Pushing, since Powers can push invaders into the ocean. </summary>
	public IEnumerable<Space> Adjacent => Space.Adjacent;
	public IEnumerable<TargetSpaceCtx> AdjacentCtxs => Adjacent.Select(adj=>Target(adj)); // !!! ??? should we really spin up TargetSpaceCtx for each of these?

	public IEnumerable<Space> Range( int range ) => Range( new TargetCriteria( range ) );

	/// <summary> Calculate Range using Power Range Calculator/Strategy. </summary>
	public IEnumerable<Space> Range( TargetCriteria targetCriteria ) 
		=> Self.PowerRangeCalc.GetTargetingRoute( Space, targetCriteria ).Targets;

	#region Terrain

	TerrainMapper TerrainMapper => _terrainMapper ??= Scope.TerrainMapper;
	TerrainMapper? _terrainMapper;

	/// <summary> The effective Terrain for powers. Will be Wetland for Ocean when Oceans-Hungry-Grasp is on board </summary>
	public bool IsOneOf(params Terrain[] terrain) => TerrainMapper.MatchesTerrain(Space, terrain);
	public bool Is(Terrain terrain) => TerrainMapper.MatchesTerrain(Space, terrain);
	public bool IsCoastal => TerrainMapper.IsCoastal( Space );
	public bool IsInland => TerrainMapper.IsInland( Space );
	#endregion

	public bool HasBlight => Blight.Any;

	public Task AddBlight(int delta, AddReason reason = AddReason.Added ) => Blight.AddAsync( delta, reason );

	/// <summary> Returns blight from the board to the blight card. </summary>
	public Task RemoveBlight(int count=1) => Blight.Remove( count );

	public int BlightOnSpace => Blight.Count;

	public bool HasInvaders => Space.HasInvaders();

	// The current targets power
	public InvaderBinding Invaders => _invadersRO ??= Space.Invaders;

	// Damage invaders in the current target space
	// This called both from powers and from Fear
	public async Task DamageInvaders( int originalDamage, params ITokenClass[] invaderTypesToDamage ) {
		if(originalDamage == 0) return;

		// Calculate Total Damage available
		CombinedDamage combinedDamage = Space.CombinedDamageFor_Invaders( originalDamage );
		int damageApplied = await Space.UserSelected_DamageInvadersAsync( Self, combinedDamage.Available, invaderTypesToDamage );
		combinedDamage.TrackDamageDone( damageApplied );
	}

	// For strifed Damage
	public async Task StrifedDamageOtherInvaders( int originalDamage, HumanToken damageSource, bool excludeSource ) {
		if(originalDamage == 0) return; // when no strifed invaders

		Func<HumanToken,bool> filterTokensToDamage = excludeSource 
			? (t => t != damageSource) 
			: (_ => true);
		HumanToken[] invadersToDamage() => Space.InvaderTokens().Where(filterTokensToDamage).ToArray();

		// Calculate Total Damage available
		CombinedDamage combinedDamage = Space.CombinedDamageFor_Invaders( originalDamage );
		int damageApplied = await Space.UserSelected_ApplyDamageToSpecificTokenAsync( Self, combinedDamage.Available, damageSource, invadersToDamage );
		combinedDamage.TrackDamageDone( damageApplied );
	}

	public Task DamageEachInvader( int individualDamage ) => DamageEachInvader( individualDamage, Human.Invader);
	public async Task DamageEachInvader( int individualDamage, ITokenClass[] tokenClasses ) {
		await Invaders.ApplyDamageToEach( individualDamage, tokenClasses );

		var bonusDamage = Space.CombinedDamageFor_Invaders();
		int damageApplied = await Space.UserSelected_DamageInvadersAsync( Self, bonusDamage.Available, tokenClasses );
		bonusDamage.TrackDamageDone( damageApplied );
	}

	public async Task Apply1DamageToDifferentInvaders( int count ) {
		const int damagePerInvader = 1;

		// For Veil the Nights Hunt, badland damage can only be added to invaders already damaged. Might be different for other powers.

		// Find All Invaders
		var invaders = new List<IToken>();
		foreach(HumanToken token in Space.InvaderTokens())
			for(int i = 0; i < Space[token]; ++i)
				invaders.Add( token );

		// Limit # to select
		var damagedInvaders = new List<IToken>();
		count = System.Math.Min( count, invaders.Count );
		while(count-- > 0) {
			var st = await Self.Select( An.Invader.ForIndividualDamage( damagePerInvader, invaders.On(Space) ) );
			if(st is null) break;
			HumanToken invader = st.Token.AsHuman();
			invaders.Remove( invader );
			var (_, damaged) = await Invaders.ApplyDamageTo1( damagePerInvader, invader );
			if(0 < damaged.RemainingHealth)
				damagedInvaders.Add( damaged );
		}

		var combined = Space.CombinedDamageFor_Invaders();
		int damageDone = await Space.UserSelected_ApplyDamageToSpecificTokensAsync( Self, damagedInvaders, combined.Available );
		combined.TrackDamageDone(damageDone); 
	}

	public async Task DamageDahan( int damage ) {
		if(damage == 0) return;

		var totalDamage = Space.CombinedDamageFor_Dahan( damage );
		int applied = await Dahan.ApplyDamage_Inefficiently( totalDamage.Available );
		totalDamage.TrackDamageDone( applied );
	}

	/// <summary> Incomporates bad lands </summary>
	public async Task Apply1DamageToEachDahan() {

		await Dahan.Apply1DamageToAll();
		var moreDamage = Space.CombinedDamageFor_Dahan();
		int applied = await Dahan.ApplyDamage_Inefficiently( moreDamage.Available );
		moreDamage.TrackDamageDone( applied );
	}

	public Task AddStrife( params HumanTokenClass[] groups ) => AddStrife(1,groups);

	/// <param name="groups">Option: if null/empty, no filtering</param>
	public async Task AddStrife( int strifeCount, params HumanTokenClass[] groups ) {
		if( groups.Length == 0) groups = Human.Invader;
		await SourceSelector.UseQuota(new Quota().AddGroup( strifeCount, groups )).StrifeAll(Self);
	}

	public Task RemoveInvader( ITokenClass group, RemoveReason reason = RemoveReason.Removed ) => Invaders.RemoveLeastDesirable( reason, group );

	#region presence

	public BoundPresence_ForSpace Presence => _presence ??= new BoundPresence_ForSpace(this);


	// ! See base class for more Presence options

	public bool IsSelfSacredSite => Self.Presence.IsSacredSite(Space);

	public int PresenceCount => Self.Presence.CountOn( Space );

	/// <summary> Spirit has presence on this space. </summary>
	public bool IsPresent => Self.Presence.IsOn( Space );

	public async Task PlacePresenceHere() {
		var from = await Self.SelectAlways(Prompts.SelectPresenceTo(), Self.DeployablePresence());
		await from.MoveToAsync(Space);
	}

	#endregion

	/// <remarks> Simple Helper - has access to: Spirit, Space/Adjacent, Target() </remarks>
	public async Task<TargetSpaceCtx?> SelectAdjacentLandAsync( string prompt ) {
		var space = await Self.Select( prompt, Space.Adjacent, Present.Always );
		return space is not null ? Target( space ) : null;
	}

	/// <remarks>This could be on GameState but everywhere it is used has access to TargetSpaceCtx and it is more convenient here.</remarks>
	public ITokenClass[] AllPresenceTokens => GameState.Current.Spirits
		.SelectMany(s=>s.Presence.TokensDeployedOn( Space ) )
		.Select(x=>x.Class)
		.ToArray();

	#region ActionScope

	ActionScope Scope => _scope ??= ActionScope.Current;
	ActionScope? _scope;

	#endregion ActionScope
}