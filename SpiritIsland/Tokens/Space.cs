namespace SpiritIsland;

/// <summary>
/// Wraps: Space, Token-Counts on that space, API to publish token-changed events.
/// Has same Scope as GameState (not bound to an ActionScope
/// </summary>
public sealed partial class Space 
	: ISeeAllNeighbors<Space>
	, ILocation // used as the Location for SpaceToken/TokenOn (see SpaceToken.Location)
	, IOption
{

	#region constructor

	public Space( SpaceSpec space, CountDictionary<ISpaceEntity> counts, IEnumerable<ISpaceEntity> islandMods ) {
		SpaceSpec = space;
		_counts = counts;
		_islandMods = islandMods;
	}

	#endregion

	public SpaceSpec SpaceSpec { get; }

	public int this[ISpaceEntity specific] {
		// We do temporarily store Destroyed, then immediatly Remove/Destroy them
		get => _counts[specific];
	}

	public IEnumerable<ISpaceEntity> Keys => _counts.Keys; // !! This won't list virtual (defend) tokens

	// Misc
	public ITokenClass[] ClassesPresent => OfType<IToken>().Select( x => x.Class ).Distinct().ToArray();

	#region Enumeration / Detection(HaS) / Summing
	// ==================

	// -- Has --
	public bool Has( ITag tag )   => OfTagEnumeration( tag ).Any();
	public bool HasAny( params ITokenClass[] healthyInvaders ) => OfAnyTagEnumeration( healthyInvaders ).Any();

	// -- Sum --
	public int Sum( ITag tag ) => OfTagEnumeration( tag ).Sum( k => _counts[k] );
	public int SumAny( params ITag[] healthyInvaders ) => OfAnyTagEnumeration( healthyInvaders ).Sum( k => _counts[k] );

	// -- IEnumerable<SpaceToken> --
	public IEnumerable<SpaceToken> SpaceTokensOfTag( ITag tag ) => OfTagEnumeration(tag).On(this);
	public IEnumerable<SpaceToken> SpaceTokensOfAnyTag( params ITag[] tag ) => OfAnyTagEnumeration( tag ).On(this);

	// -- HumanToken[] --
	public IEnumerable<HumanToken> AllHumanTokens() => OfType<HumanToken>();
	public HumanToken[] HumanOfTag( ITag tag ) => OfTagEnumeration( tag ).Cast<HumanToken>().ToArray();
	public HumanToken[] HumanOfAnyTag( params ITag[] classes ) => OfAnyTagEnumeration( classes ).Cast<HumanToken>().ToArray();

	// -- IToken[] --
	public IToken[] OfTag( ITag tag ) => OfTagEnumeration( tag ).ToArray();
	public IToken[] OfAnyTag( params ITag[] tags ) => OfAnyTagEnumeration( tags ).ToArray();

	// -- IEnumerable<IToken> --
	IEnumerable<IToken> OfTagEnumeration( ITag tag ) => OfType<IToken>().Where( token => token.HasTag(tag) );
	IEnumerable<IToken> OfAnyTagEnumeration( params ITag[] classes ) => OfType<IToken>().Where( token => token.HasAny(classes) );

	// .OfType<> 
	public IEnumerable<T> ModsOfType<T>() => Keys.Union( _islandMods ).OfType<T>();
	public IEnumerable<T> OfType<T>() => Keys.OfType<T>();

	// ==================
	#endregion

	#region To-String methods

	/// <summary>Gets all tokens that have a SpaceAbreviation</summary>
	public string Summary => _counts.TokenSummary();

	public override string ToString() => SpaceSpec.Label + ":" + Summary;

	#endregion

	#region Token-Type Sub-groups

	public BlightTokenBinding Blight => new BlightTokenBinding( this );
	public DefendTokenBinding Defend => new DefendTokenBinding( this );
	public BeastBinding Beasts => new ( this, Token.Beast );
	public TokenBinding Disease => new ( this, Token.Disease );
	public TokenBinding Wilds => new ( this, Token.Wilds );
	public TokenBinding Badlands => new ( this, Token.Badlands );
	public DahanBinding Dahan => new DahanBinding( this );
	public TokenBinding Vitality => new( this, Token.Vitality );
	public InvaderBinding Invaders => new InvaderBinding( this );

	#endregion

	#region fields

	static void ValidateNotDestroyed( ISpaceEntity specific ) {
		if(specific is HumanToken ht && ht.IsDestroyed) 
			throw new ArgumentException( "We don't store dead counts" );
	}

	readonly CountDictionary<ISpaceEntity> _counts;
	readonly IEnumerable<ISpaceEntity> _islandMods;

	#endregion

	#region Non-event Generationg Token Changes

	/// <summary> Add or Remove tokens without generating events. </summary>
	public void Adjust( IToken specific, int delta ) {
		// Don't let them add Destroyed tokens.
		// But it is ok to remove destroyed tokens because we might be undoing a destroyed token
		if( 0 < delta ) ValidateNotDestroyed( specific );

		if(specific is ITrackMySpaces selfTracker) 
			AdjustTrackedToken( selfTracker, delta );
		_counts[specific] += delta;
	}

	/// <summary>
	/// For Adjust()ing in the positive direction, HumanTokens that might be Destroyed. 
	/// Only trigger a Destroyed/Remove event if the added token is already destroyed.
	/// </summary>
	/// <remarks> Though counter-intuitive, this significantly simplifies replacing-token logic.</remarks>
	public async Task AdjustUpOrDestroyAsync( HumanToken token, int deltaCount ) {
		if(deltaCount < 0) throw new ArgumentOutOfRangeException(nameof(deltaCount), "Add only. For removing tokens, use Adjust(...)" );
		if(deltaCount == 0) return;

		// Do Adjustment
		if(token is ITrackMySpaces selfTracker) 
			AdjustTrackedToken( selfTracker, deltaCount );

		_counts[token] += deltaCount;

		if(token.IsDestroyed) {
			ActionScope.Current.LogDebug( $"{SpaceSpec.Label} Adjusting-Up {deltaCount} {token.SpaceAbreviation} => Destroyed!" );
			await this.RemoveAsync(token, deltaCount, RemoveReason.Destroyed);
		}
	}

	/// <summary> Non-event-triggering changes </summary>
	public void Adjust( ISpaceEntity specific, int delta ) {
		if(specific is HumanToken human && human.RemainingHealth == 0) 
			throw new System.ArgumentException( "Don't try to track dead tokens." );
		if(specific is ITrackMySpaces selfTracker) 
			AdjustTrackedToken( selfTracker, delta );
		_counts[specific] += delta;
	}

	/// <summary> Non-event setup. </summary>
	public void Init( ISpaceEntity specific, int newValue ) {
		int old = _counts[specific];
		Adjust( specific, newValue-old ); // go through Adjust so that we keep ITrackMySpaces in sync
	}

	public void InitDefault( HumanTokenClass tokenClass, int value )
		=> Init( GetDefault( tokenClass ), value );

	public void AdjustDefault( HumanTokenClass tokenClass, int delta ) 
		=> Adjust( GetDefault( tokenClass ), delta );

	public HumanToken GetDefault( ITokenClass tokenClass ) => GameState.Current.Tokens.GetDefault( tokenClass );

	#endregion

	#region AdjustProps

	public HumanAdjustBinding Humans( int count, HumanToken tokenToReplace ) 
		=> new HumanAdjustBinding( this, count, tokenToReplace );

	public HumanAdjustBinding AllHumans( HumanToken orig ) => Humans( this[orig], orig );

	#endregion AdjustProps

	#region Invader Specific

	/// <summary> Includes dreaming invaders. </summary>
	public IEnumerable<HumanToken> InvaderTokens() => HumanOfTag( TokenCategory.Invader ).Cast<HumanToken>();

	public bool HasInvaders() => Has( TokenCategory.Invader );

	public bool HasStrife => AllHumanTokens().Any(x=>0<x.StrifeCount);
	public int StrifeCount => AllHumanTokens().Sum( x => x.StrifeCount );

	public int CountStrife() => AllHumanTokens().Where(x=>0<x.StrifeCount).Sum( t => _counts[t] );

	public int TownsAndCitiesCount() => this.SumAny( Human.Town_City );

	public int InvaderTotal() => InvaderTokens().Sum( i => _counts[i] );

	#endregion

	#region Adjacent Properties

	/// <summary> Space Adjacent_Existing (including gateway) </summary>
	public IEnumerable<Space> Adjacent_Existing { 
		get {
			foreach(var space in SpaceSpec.Adjacent_Existing)
				yield return space.ScopeSpace;

			foreach(var gateway in OfType<GatewayToken>() ) {
				Space? linked = gateway.GetLinked(this);
				if(linked is not null) yield return linked;
			}
		}
	}

	/// <summary> Existing & IsInPlay </summary>
	public IEnumerable<Space> Adjacent => Adjacent_Existing.IsInPlay();

	public IEnumerable<Space> Adjacent_ForInvaders => IsConnected ? Adjacent.Where( x => x.IsConnected ) : [];

	public IEnumerable<Space> Range(int maxDistance) => this.CalcDistances( maxDistance ).Keys.IsInPlay();

	/// <summary> Explicitly named so not to confuse with Powers - Range commands. </summary>
	public IEnumerable<Space> InOrAdjacentTo => Range( 1 );

	/// <summary> Has no Isolate token. </summary>
	public bool IsConnected => !OfType<IIsolate>().Any(x=>x.IsIsolated);

	#endregion

	void AdjustTrackedToken( ITrackMySpaces token, int delta ) {
		token.TrackAdjust(this,delta);
	}


	#region GetHashCode and Equals

	// Utter a Curse of Dread and Bone & Bargains of Power require these overrides:
	public override int GetHashCode() => SpaceSpec.GetHashCode();
	public override bool Equals( object? obj ) => obj is Space other && other.SpaceSpec == SpaceSpec;
	public static bool operator ==( Space ss1, Space ss2 ) => ReferenceEquals( ss1, ss2) || (ss1 is not null &&  ss1.Equals(ss2));
	public static bool operator !=( Space ss1, Space ss2 ) => !(ss1==ss2);

	#endregion

	// It is questionable if this should be here since adjusting shouldn't make any difference
	// but in this case, it COULD destroy a token.



	public async Task<SpaceToken> Add1StrifeToAsync( HumanToken invader ) { 
		var token = await AddRemoveStrifeAsync( invader, 1, 1 );
		return token.On(this);
	}

	public Task<HumanToken> Remove1StrifeFromAsync( HumanToken invader, int tokenCount ) => AddRemoveStrifeAsync(invader,-1,tokenCount);

	/// <returns>New invader</returns>
	/// <param name="tokenCount">The # of tokens to apply change to.</param>
	async Task<HumanToken> AddRemoveStrifeAsync( HumanToken originalInvader, int strifeDelta, int tokenCount ) {

		if(this[originalInvader] < tokenCount)
			throw new ArgumentOutOfRangeException( $"collection does not contain {tokenCount} {originalInvader}" );

		// ReplaceAsync replaces 1 piece with N, so do the pieces one at a time. (Passing tokenCount as N left all but one of
		// the originals in place and added extra invaders. Found by the self-play runner.)
		HumanToken added = originalInvader.AddStrife(strifeDelta);
		for(int i = 0; i < tokenCount; ++i) {
			TokenReplacedArgs replacement = await ReplaceAsync( originalInvader, 1, originalInvader.AddStrife(strifeDelta) );
			added = replacement.Added.AsHuman(); // may differ from the request: a mod can change what arrives (e.g. Blistering Heat's -1 Health)
		}
		return added;
	}

	/// <summary>
	/// Replaces 1 Human type/class with another (1 to 1)
	/// </summary>
	public async Task<TokenReplacedArgs> ReplaceHumanAsync(HumanToken oldToken, HumanTokenClass newTokenClass) {

		var newToken = GetDefault( newTokenClass );

		newToken = newToken.AddDamage( oldToken.Damage );
		if(newToken.HasTag(TokenCategory.Invader))
			newToken = newToken.AddStrife(oldToken.StrifeCount);

		// The new piece keeps the damage (Rules Reference: "a replaced Invader keeps any Damage it had"), so it may arrive
		// with damage >= its health, e.g. a damaged Dahan replaced by an Explorer. Then it is immediately destroyed.
		if(newToken.IsDestroyed) {
			// Invaders
			if( newToken.HasTag( TokenCategory.Invader ) && PreventsInvaderDamage() ) return TokenReplacedArgs.Null(this,oldToken,newToken);

			// A destroyed piece can't sit on a space, so place it one damage short of dead, then destroy it (with its fear).
			HumanToken fresh = GetDefault( newTokenClass );
			HumanToken alive = fresh.AddDamage( fresh.RemainingHealth - 1 );
			if(alive.HasTag(TokenCategory.Invader))
				alive = alive.AddStrife(oldToken.StrifeCount);
			TokenReplacedArgs placed = await ReplaceAsync( oldToken, 1, alive );
			if( 0 < this[alive] ) await Destroy( alive, 1 );
			return placed;
		}

		return await ReplaceAsync( oldToken, 1, newToken );
	}

	/// <returns>null if null oldToken passed in.</returns>
	/// <param name="reason"> Replaced, or RemoveFromGame when the old token leaves the game (presence: not to the Destroyed pile). </param>
	public async Task<TokenReplacedArgs> ReplaceAsync(IToken oldToken, int newCount, IToken newToken, RemoveReason reason = RemoveReason.Replaced) {

		#pragma warning disable CA1859 // Use concrete types when possible for improved performance
		ILocation source = this;
		#pragma warning restore CA1859 // Use concrete types when possible for improved performance

		var (removed, removedHandler) = await source.SourceAsync( oldToken, 1, reason );
		if(removed.Count == 0) return TokenReplacedArgs.Null(this,oldToken,newToken);

		var (added, addedHandler) = await SinkAsync( newToken, newCount, AddReason.AsReplacement);

		var replaced = new TokenReplacedArgs(removed,added);

		await removedHandler( replaced );
		await addedHandler( replaced );

		ActionScope.Current.Log(replaced);
		return replaced;
	}

	public Task<ITokenAddedArgs> AddDefaultAsync( ITokenClass tokenClass, int count, AddReason addReason = AddReason.Added )
		=> AddAsync( GetDefault(tokenClass), count, addReason);

	public async Task<ITokenAddedArgs> AddAsync( IToken token, int count, AddReason addReason = AddReason.Added ) {
		(ITokenAddedArgs addResult, Func<ITokenAddedArgs, Task> notifier) = await SinkAsync( token, count, addReason );
		await notifier( addResult );
		return addResult;
	}

	/// <summary>
	/// Called by Add(...) and Move(...) to do the Adding... 
	/// DOES trigger the IModifyAdding handlers
	/// Does not trigger Add-Completed events.
	/// </summary>
	/// <returns>The move event, MAY contain Count=0</returns>
	public async Task<(ITokenAddedArgs,Func<ITokenAddedArgs,Task>)> SinkAsync( IToken token, int count, AddReason addReason = AddReason.Added ) {
		ArgumentOutOfRangeException.ThrowIfNegative( count );
		ValidateNotDestroyed( token );

		// Pre-Add check/adjust
		var addingArgs = new AddingTokenArgs( token, count, this, addReason );

		// Modify Adding
		await ModifyAdding( addingArgs );

		if(addingArgs.Count < 0) throw new IndexOutOfRangeException( nameof( addingArgs.Count ) );

		// A modifier made it arrive already dead (e.g. a damaged Invader gaining Strife while Strife lowers Health): it is destroyed at once.
		if(0 < addingArgs.Count && addingArgs.Token is HumanToken { IsDestroyed: true } dead) {
			await AdjustUpOrDestroyAsync( dead, addingArgs.Count );
			return ( new TokenAddedArgs( dead, this, 0, addReason ), NotifyAddedAsync );
		}

		// Do Add
		if(0 < addingArgs.Count)
			Adjust( addingArgs.Token, addingArgs.Count );

		// Post-Add event
		return (
			new TokenAddedArgs( addingArgs.Token, this, addingArgs.Count, addReason ),
			NotifyAddedAsync
		);
	}

	// callback used for ISinkTokens
	async Task NotifyAddedAsync( ITokenAddedArgs args ) {
		var tokens = ModSnapshot;
		// Async  (these must not be run in parallel because IDecision cannot handle it.)
		foreach(IHandleTokenAdded handler in tokens.OfType<IHandleTokenAdded>())
			await handler.HandleTokenAddedAsync( this, args );
	}

	public Task<int> DestroyAll( HumanToken humanToken )
		=> Destroy( humanToken, this[humanToken] );

	// Convenience only
	public async Task<int> Destroy( IToken token, int count ) {
		if(this[token] < count)
			throw new InvalidOperationException( $"Cannot remove {count} {this} tokens because there aren't that many." );

		var result = await this.RemoveAsync( token, count, RemoveReason.Destroyed );
		if(token is HumanToken ht )
			await this.AddFear(
				ht.HumanClass.FearGeneratedWhenDestroyed * result.Count,
				FearType.FromInvaderDestruction // this is the destruction that Dread Apparitions ignores.
			);
		return result.Count;
	}

	/// <summary> Triggers IModifyRemoving but does NOT publish TokenRemovedArgs. </summary>
	public async Task<(ITokenRemovedArgs,Func<ITokenRemovedArgs,Task>)> SourceAsync( IToken token, int count, RemoveReason reason = RemoveReason.Removed ) {
		count = System.Math.Min( count, this[token] );

		RemovingTokenCtx removedHandlers = RemovedHandlerSnapshop;

		// Pre-Remove check/adjust (sync)
		RemovingTokenArgs removingArgs = reason == DestroyingFromDamage.TriggerReason
			? new DestroyingFromDamage( this ) { Count = count, Token = token }
			: new RemovingTokenArgs( this, reason ) { Count = count, Token = token };

		await ModifyRemoving( removingArgs );

		// Do Remove
		if(0<removingArgs.Count)
			Adjust( removingArgs.Token, -removingArgs.Count );

		// Post-Remove event
		return (
			new TokenRemovedArgs( this, removingArgs.Token, removingArgs.Count, reason ),
			removedHandlers.NotifyRemoved
		);

	}

	#region Mods
	//-------------
	/// <summary> A snapshot of all tokens + the Island-mods </summary>
	ISpaceEntity[] ModSnapshot => Keys.Union(_islandMods).ToArray();

	async Task ModifyRemoving( RemovingTokenArgs args ) {
		var modArray = ModSnapshot;
		// Async - (must NOT do this in Parallel)
		foreach(IModifyRemovingToken x in modArray.OfType<IModifyRemovingToken>())
			if(0 < args.Count)
				await x.ModifyRemovingAsync( args );
	}

	RemovingTokenCtx RemovedHandlerSnapshop => new RemovingTokenCtx( ModSnapshot );

	async Task ModifyAdding( AddingTokenArgs args ) {
		var keyArray = ModSnapshot; 
		// Sync - series, NOT parallel (IDecision can't manage them)
		foreach(var mod in keyArray.OfType<IModifyAddingToken>())
			if(0 < args.Count)
				await mod.ModifyAddingAsync( args );
	}

	public void TimePasses() {
		var keyArray = ModSnapshot;
		foreach(var cleanup in keyArray.OfType<ICleanupSpaceWhenTimePasses>())
			cleanup.CleanupSpace( this );

		// remove keys (this-space-only, no entities from Island Mods)
		foreach(var removeMe in OfType<IEndWhenTimePasses>().ToArray())
			Init((ISpaceEntity)removeMe,0);
	}

	//-------------
	#endregion Mods

	#region Ravage

	/// <summary> Does 1 potential Ravage (if no stopper tokens) </summary>
	public Task Ravage() => RavageBehavior.Exec( this );

	public RavageBehavior RavageBehavior {
		get {
			var mod = Keys.OfType<RavageBehavior>().FirstOrDefault();
			if(mod == null) {
				mod = RavageBehavior.GetDefault();
				Init( mod, 1 );
			}
			return mod;
		}
	}

	#endregion

	public async Task DestroySpace() {

		// Destroy Invaders
		await Invaders.DestroyAll( Human.Invader );

		// Destroy Dahan
		await Dahan.DestroyAll();

		// Blight is removed from the game and does not go back to the card
		Blight.Init(0);

		// Destroy all other tokens
		foreach(IToken token in OfType<IToken>().ToArray())
			await Destroy( token, this[token] );

		if(SpaceSpec is SingleSpaceSpec s1)
			s1.NativeTerrain = Terrain.Destroyed;
		else if(SpaceSpec is MultiSpaceSpec ms)
			foreach(var part in ms.OrigSpaces)
				part.NativeTerrain = Terrain.Destroyed;

	}

	public void Isolate() => Init(Token.Isolate,1);

	// Helper
	public SourceSelector SourceSelector => new SourceSelector(this);

	string IOption.Text => SpaceSpec.Label;
	public string Label => SpaceSpec.Label;

	public bool PreventsInvaderDamage() => ModsOfType<IAdjustDamageToInvaders_ByStoppingIt>().Any();

}

/// <summary>
/// Captures the Mod tokens before they are removed, so their handlers can be invoked post-removal
/// </summary>
public class RemovingTokenCtx( ISpaceEntity[] keyArray ) {
	public async Task NotifyRemoved( ITokenRemovedArgs args ) {
		// Async
		foreach(IHandleTokenRemoved x in keyArray.OfType<IHandleTokenRemoved>())
			await x.HandleTokenRemovedAsync( args );
	}
}
