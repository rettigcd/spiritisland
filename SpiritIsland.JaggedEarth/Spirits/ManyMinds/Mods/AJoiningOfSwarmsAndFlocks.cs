namespace SpiritIsland.JaggedEarth;

/// <summary>
/// Adds/Removes a single Beast token for a Sacred Site
/// </summary>
public class AJoiningOfSwarmsAndFlocks : SpiritPresenceToken, IHandleTokenAdded {

	#region Rule
	public const string Name = "A Joining of Swarms and Flocks";
	const string Description = "Your Sacred Sites may also count as beast. If something change a beast that is your presence, it affects 2 of your Presence there.";
	static public SpecialRule Rule => new SpecialRule( Name,	Description	);
	#endregion Rule

	#region constructor

	public AJoiningOfSwarmsAndFlocks(Spirit spirit):base(spirit) {
		_beastToken = new ManyMindsBeast(spirit);
	}

	#endregion

	Task IHandleTokenAdded.HandleTokenAddedAsync( Space to, ITokenAddedArgs args ){
		UpdateBeastCount( args.Added, to );
		return Task.CompletedTask;
	}

	public override async Task HandleTokenRemovedAsync( ITokenRemovedArgs args ){
		await base.HandleTokenRemovedAsync(args);
		UpdateBeastCount( args.Removed, (Space)args.From );
	}

	void UpdateBeastCount( ISpaceEntity token, Space ss ) {
		if(token != this) return;
		int beastCount = ss[this] < 2 ? 0 : 1;
		ss.Init(_beastToken,beastCount);
	}

	/// <summary> The one token that stands for 2 of this spirit's presence: the same instance every time (it is a dictionary key on the board). </summary>
	public ManyMindsBeast BeastToken => _beastToken;

	#region private fields
	readonly ManyMindsBeast _beastToken;
	#endregion

	// No override/registration of its own needed - SpiritPresenceToken's base ToJson (shared fixed
	// tag + Self) resolves this back to the spirit's own already-existing Presence.Token instance
	// (with its already-tracked _beastToken intact), which is actually *better* than the old
	// per-type registration this replaced: that one reconstructed a fresh instance via `new
	// AJoiningOfSwarmsAndFlocks(spirit)`, rebuilding a disconnected _beastToken rather than reusing
	// the one already tracked on the board.
}


/// <remarks>
/// Creating this as a separate token from presence because:
///  - it simplifies selecting Beasts vs Presence-Beasts
///  - simplifies Moving the Presence with the Presence-Beasts into the AddedTo space.
/// </remarks>
public class ManyMindsBeast(Spirit spirit)
	: IToken, IHandleTokenAdded, IHandleTokenRemoved, ISerializableSpaceEntity {

	AJoiningOfSwarmsAndFlocks PresenceToken => (AJoiningOfSwarmsAndFlocks)spirit.Presence.Token;

	public Img Img => Img.Beast;
	string IToken.Badge => "MM";

	ITokenClass IToken.Class => Token.Beast;
	bool IToken.HasTag(ITag tag) => Token.Beast.HasTag(tag);

	public string Text => "SS-Beast";

	public string SpaceAbreviation => Text;

	public Task HandleTokenAddedAsync(Space to, ITokenAddedArgs args) {
		// If we added it, it came from somewhere and represented 2 presence.
		if( args.Added == this ) {
			if( args.Reason != AddReason.MovedTo ) throw new InvalidOperationException($"adding MM-Beast reason {args.Reason}");
			to.Init(this, 1); // limit to max 1
		}
		return Task.CompletedTask;
	}

	public async Task HandleTokenRemovedAsync(ITokenRemovedArgs args) {
		if( args.Removed != this ) return;
		Space from = (Space)args.From;

		// Page 28 of JE says that 'Removing' presence is treated the same as Destroying, just voluntary

		if( args.Reason.IsDestroyingPresence() )
			await from.Destroy(PresenceToken, 2);
		else if( args is ITokenMovedArgs movedArgs && movedArgs.To is Space to ) {
			await PresenceToken.On(from).MoveTo(to, 2);
		} else
			throw new InvalidOperationException("MM SS Beast should never be UsedUp nor .None");

	}

	JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag, ctx.IndexOf( spirit ) );

	const string Tag = "ManyMindsBeast";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		// (the spirit's own token, not a new one: a second instance would be a different key on the board)
		=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => ( (AJoiningOfSwarmsAndFlocks)ctx.SpiritAt( (int)json[1]! ).Presence.Token ).BeastToken );
}