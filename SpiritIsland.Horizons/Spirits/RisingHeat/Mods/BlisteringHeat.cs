using SpiritIsland;

class BlisteringHeat(Spirit spirit) : SpiritPresenceToken(spirit)
	, IModifyAddingToken, IModifyRemovingToken // Invaders
	, IHandleTokenAdded, IHandleTokenRemoved   // Presence
{
	public const string Name = "Blistering Hear";
	const string Description = "At your Sacred Site, Invades have -1 Health (min 1).";
	static public SpecialRule Rule => new SpecialRule(Name, Description);

	#region Adding/Removing Invaders
	Task IModifyAddingToken.ModifyAddingAsync(AddingTokenArgs args) {
		if( Self.Presence.IsSacredSite(args.To) 
			&& args.Token is HumanToken ht 
			&& ht.HasTag(TokenCategory.Invader)
			&& 1 < ht.FullHealth 
		) {
			var downgraded = ht.AddHealth(-1);
			// One the -1 kills (already damaged) is destroyed once it has arrived: see HandleTokenAddedAsync.
			// (Destroying it here, before it was on the land, threw; and a move's count can't be changed. Found by the self-play runner.)
			if( !downgraded.IsDestroyed ) {
				_downgradedTokens.Add(downgraded);
				args.Token = downgraded;
			}
		}
		return Task.CompletedTask;
	}

	Task IModifyRemovingToken.ModifyRemovingAsync(RemovingTokenArgs args) {
		if( Self.Presence.IsSacredSite(args.From)
			&& args.Token is HumanToken ht
			&& _downgradedTokens.Contains(ht)
		) {
			var upgraded = ht.AddHealth(+1);
			// swap out
			args.From.Adjust(ht,-args.Count); 
			args.From.Adjust(upgraded,args.Count);

			args.Token = upgraded;
		}
		return Task.CompletedTask;
	}

	#endregion Adding/Removing Invaders

	#region Creating / Removing Sacred Site

	Task IHandleTokenAdded.HandleTokenAddedAsync(Space to, ITokenAddedArgs args) {
		// An invader that arrived at full health because the -1 kills it (see ModifyAddingAsync).
		if( args.Added is HumanToken ht
			&& ht.HasTag(TokenCategory.Invader)
			&& 1 < ht.FullHealth
			&& ht.AddHealth(-1).IsDestroyed
			&& Self.Presence.IsSacredSite(to)
			&& 0 < to[ht]
		)
			return to.Destroy(ht, Math.Min(args.Count, to[ht]));

		if( args.To is Space space && args.To == this ) {
			int pc = space[this];
			bool becameSacredSite = pc - args.Count < 2 && 2 <= pc;
			if( becameSacredSite )
				return DowngradeAll(space);
		}
		return Task.CompletedTask;
	}

	public override async Task HandleTokenRemovedAsync(ITokenRemovedArgs args) {
		await base.HandleTokenRemovedAsync(args);

		// if we lose sacred site, upgrade invaders
		if( args.From is not Space space || args.From != this ) return;
		int pc = space[this];
		bool lostSacredSite = pc < 2 && 2 <= pc + args.Count;
		if( lostSacredSite )
			foreach( var orig in space.HumanOfAnyTag(TokenCategory.Invader).ToArray() )
				UpgradeAllOf1Type(space, orig);
	}


	async Task DowngradeAll(Space space) {
		foreach( var orig in space.HumanOfAnyTag(TokenCategory.Invader).ToArray() )
			await DowngradeAllOf1Type(space, orig);
	}

	void UpgradeAllOf1Type(Space space, HumanToken orig) {
		var upgraded = orig.AddHealth(1);
		space.Adjust(upgraded, space[orig]);
		space.Init(orig,0);
	}

	async Task DowngradeAllOf1Type(Space space, HumanToken orig) {
		var downgraded = orig.AddHealth(-1);
		if( downgraded.IsDestroyed ) {
			await space.Destroy(orig, space[orig]);
		} else {
			_downgradedTokens.Add(downgraded);
			space.Adjust(downgraded, space[orig]);
			space.Init(orig, 0);
		}
	}

	#endregion

	#region Json

	// SpiritPresenceToken's base ToJson (shared fixed tag) only captures Self - this has extra state
	// (_downgradedTokens, which invaders got their sacred-site health reduction, needed to know which
	// to restore when they leave), so it needs its own override - same shape as
	// FrightfulShadowsEludeDestruction's UsedThisRound.
	public override JsonArray ToJson( ISerializationContext ctx ) => new JsonArray(
		Tag, ctx.IndexOf( Self ), new JsonArray( _downgradedTokens.Select( t => (JsonNode)ctx.SerializeHumanToken( t ) ).ToArray() )
	);

	const string Tag = "BlisteringHeat";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SpaceEntitySerialization.Register( Tag, FromJson );

	static object FromJson( JsonArray json, ISerializationContext ctx ) {
		var token = (BlisteringHeat)ctx.SpiritAt( (int)json[1]! ).Presence.Token;
		token._downgradedTokens = ( (JsonArray)json[2]! ).Select( n => ctx.DeserializeHumanToken( n! ) ).ToHashSet();
		return token;
	}

	#endregion

	HashSet<HumanToken> _downgradedTokens = [];
}