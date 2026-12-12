namespace SpiritIsland.NatureIncarnate;

public class BargainOfCoursingPaths {

	public const string Name = "Bargain of Coursing Paths";

	[MajorCard(Name,2,"moon,air,water,earth"),Fast]
	[FromPresence(0,Filter.TwoDahan)]
	[Instructions( "Bargain: 1 presence now and -1 Energy/turn. Now: Mark both target land and another with 2 or more Dahan. Ongoing: After pieces are added or moved into the marked lands: move those pieces directly to any 1 land. -If you have- 3 air,2 water,2 earth: The presence cost comes from your presence tracks." ), Artist( Artists.AgnieszkaDabrowiecka )]
	static public async Task ActAsync(TargetSpaceCtx ctx) {
		// Bargain: 1 presence now and -1 Energy/turn.
		// -If you have- 3 air,2 water,2 earth: The presence cost comes from your presence tracks.
		await ctx.Self.PayPresenceForBargain( "3 air,2 water,2 earth" );

		// and you gain 1 less Energy each turn.
		ctx.Self.Presence.AdjustEnergyTrackDueToBargain(-1);

		// Now: Mark both target land and another with 2 or more Dahan.
		var token = new CoursingPaths(ctx.Self);
		ctx.Space.Init(token,1);
		Space? other = await SelectSecondSite( ctx );
		other?.Init(token,1);

	}

	static Task<Space?> SelectSecondSite( TargetSpaceCtx ctx ) {
		Space[] options = ActionScope.Current.Spaces.Where( s => s != ctx.Space && 2 <= s.Dahan.CountAll ).ToArray();
		if(options.Length == 0) return Task.FromResult<Space?>(null); // no other Dahan sites.
		return ctx.Self.Select( "Mark Second Space for Coursing", options, Present.Always );
	}

	/// <summary>
	/// For each Action, Moves tokens added to its space to a single other space.
	/// </summary>
	internal class CoursingPaths( Spirit spirit ) 
		: TokenClassToken(Name,'>', Img.Land_Push_Dahan)
		, IHandleTokenAdded
		, ISerializableSpaceEntity
	{

		const string Name = "Coursing Paths";

		readonly Spirit _spirit = spirit;

		async Task IHandleTokenAdded.HandleTokenAddedAsync( Space to, ITokenAddedArgs args ) {
			// Ongoing: After pieces are added or moved into the marked lands:

			// Pieces this effect moves don't trigger it again: sending each marked land's pieces to the other would
			// otherwise bounce them back and forth forever. (Kept in the action's scope, not on this token, because
			// after a restore the two marked lands may hold separate token instances.)
			ActionScope scope = ActionScope.Current;
			if( scope.ContainsKey( MovingKey ) ) return;

			// move those pieces directly to any 1 land.
			Space destination = await GetDestination( args );
			if(destination == to) return;

			scope.Log( new Log.Debug( $"{Name} moving {args.Count} {args.Added} from {args.To.Text} to {destination.Label}" ) );
			scope.SafeSetNullable<object>( MovingKey, true );
			try {
				await args.Added.On(to).MoveTo(destination,args.Count);
			} finally {
				scope.SafeSetNullable<object>( MovingKey, null );
			}
		}

		const string MovingKey = "CoursingPath:moving";

		// (without this the token is saved but cannot be loaded: any rollback of a game where it is in play would fail)
		JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag, ctx.IndexOf( _spirit ) );

		const string Tag = "CoursingPaths";

		[ModuleInitializer]
		internal static void RegisterSerialization()
			=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => new CoursingPaths( ctx.SpiritAt( (int)json[1]! ) ) );

		async Task<Space> GetDestination( ITokenAddedArgs args ) {
			ActionScope scope = ActionScope.Current;

			// Check for previously selected
			string key = $"CoursingPath:Move {args.To.Text} to";
			if(scope.ContainsKey(key)) return (Space)scope[key];

			// Pick brand new
			Space destination = await _spirit.SelectAlways(
				$"{Name}: Move {args.Count}{args.Added} from {args.To.Text} to:",
				ActionScope.Current.Spaces
			);
			scope[key] = destination;
			return destination;
		}
	}

}
