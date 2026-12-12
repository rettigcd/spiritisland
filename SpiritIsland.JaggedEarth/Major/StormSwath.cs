namespace SpiritIsland.JaggedEarth;

public class StormSwath {

	[MajorCard("Storm-Swath",3,Element.Fire,Element.Air,Element.Water), Slow]
	[ExtendableRange(TargetFrom.SacredSite,1,"2 fire,3 air,2 water",1 )]
	[Instructions( "2 Fear. In both origin land and target land: 1 Damage to each Invader. -If you have- 2 Fire, 3 Air, 2 Water: +1 Fear. This Power has +1 Range. In a land adjacent to both origin and target, 1 Damage to each Invader. In lands where you did Damage, destroy 1 town." ), Artist( Artists.JorgeRamos )]
	public static async Task ActAsync(TargetSpaceCtx ctx ) {
		// 2 fear.
		await ctx.AddFear(2);

		// in both origin land and target land: 1 damage to each invader.
		Space origin = await FindOriginLand( ctx );
		await ctx.DamageEachInvader(1);
		await ctx.Target(origin).DamageEachInvader(1);

		// if you have 2 fire 3 air 2 water:
		if(await ctx.YouHave("2 fire,3 air,2 water" )) {
			// +1 fear.
			await ctx.AddFear(1);

			// This Power has +1 range. (see attribute)

			// in a land adjacent to both origin and target (if there is one)
			Space? thirdSpace = await SelectLandAdjacentToBoth( ctx, origin );

			// 1 damage to each invader.
			if( thirdSpace is not null )
				await ctx.Target( thirdSpace ).DamageEachInvader( 1 );

			// in lands where you did Damage, Destroy 1 town
			foreach(var space in new[] { ctx.Space, origin, thirdSpace }.OfType<Space>().Distinct())
				await ctx.Target( space ).Invaders.DestroyNOfClass( 1, Human.Town );
		}
	}

	static async Task<Space?> SelectLandAdjacentToBoth( TargetSpaceCtx ctx, Space origin ) {

		return await ctx.Self.SelectAlways(
			"Select land for 1 damge to each invader",
			ctx.Adjacent.Intersect( ctx.Target( origin ).Adjacent )
		);
	}

	// No origin left (e.g. Mists Shift and Flow moved the Sacred Site into the target land): the target is the origin.
	static async Task<Space> FindOriginLand( TargetSpaceCtx ctx ) {
		return await ctx.Self.SelectAlways( "Select Origin land", TargetSpaceAttribute.RequireTargettedSpace().Sources, true )
			?? ctx.Space;
	}

}