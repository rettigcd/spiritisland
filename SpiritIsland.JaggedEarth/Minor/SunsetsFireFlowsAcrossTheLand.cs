namespace SpiritIsland.JaggedEarth;

public class SunsetsFireFlowsAcrossTheLand{

	[MinorCard("Sunset's Fire Flows Across the Land",1,Element.Sun,Element.Moon,Element.Fire,Element.Water),Slow,FromSacredSite(1)]
	[Instructions( "1 Fear. 1 Damage. You may pay 1 Energy to deal 1 Damage in an adjacent land." ), Artist( Artists.MoroRogers )]
	static public async Task ActAsync(TargetSpaceCtx ctx){
		// 1 fear.
		await ctx.AddFear(1);
		// 1 damage.
		await ctx.DamageInvaders(1);

		// You may pay 1 Energy to deal 1 Damage in an adjacent land.
		// (only offered when an adjacent land has an Invader to damage)
		var adjInvaders = ctx.Adjacent
			.SelectMany( adjState => adjState.InvaderTokens().On(adjState) )
			.ToArray();
		if( 1 <= ctx.Self.Energy && 0 < adjInvaders.Length && await ctx.Self.UserSelectsFirstText("Pay 1 energy to deal 1 Damage in an adjacent land?", "Yes, pay 1 energy for 1 damage", "No, thank you" )) {
			ctx.Self.Energy--;

			var adjInvader = await ctx.Self.SelectAlways( "Select invader for 1 damage", adjInvaders );
			await ctx.Target(adjInvader.Space).Invaders.ApplyDamageTo1(1, adjInvader.Token.AsHuman());
		}
	}

}