namespace SpiritIsland.FeatherAndFlame;


[InnatePower( "Lay Paths They Cannot Help But Walk" ), Fast]
[FromPresence( 0 )]
[RepeatIf("2 moon,4 air,3 water")]
public class LayPathsTheyCannotHelpButWalk {

	[InnateTier( "2 moon,2 air", "Push up to half (rounded down) of Invaders from target land. Do likewise for dahan, presence, and beast (each separately).", 0 )]
	static async public Task Option1( TargetSpaceCtx ctx ) {

		var source = ctx.SourceSelector;
		var quota = new Quota(); // (a selector takes one Quota: a group for each kind)

		// Push up to half( rounded down ) of Invaders from target land.
		AddHalf( quota, ctx.Space, Human.Invader );
		// Do likewise for dahan
		AddHalf( quota, ctx.Space, Human.Dahan );
		// Presence
		AddHalf( quota, ctx.Space, ctx.AllPresenceTokens );
		// and beast( each separately ).
		AddHalf( quota, ctx.Space, Token.Beast );

		await source.UseQuota( quota ).PushUpToN( ctx.Self );
	}

	static void AddHalf( Quota quota, Space space, params ITokenClass[] groups ) {
		if( groups.Length == 0 ) return; // (no presence tokens: nothing of that kind)
		int count = space.SumAny(groups) / 2; // half rounded down.
		quota.AddGroup( count, groups );
	}


	[InnateTier( "2 sun,2 air", "Push up to 1 Invader/dahan/presence/beast.", 1 )]
	static public Task Option2( TargetSpaceCtx ctx ) {
		return ctx.Push(1, Human.Invader.Concat( ctx.AllPresenceTokens ).Plus( Human.Dahan ) );
	}

}
