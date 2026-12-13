namespace SpiritIsland.BranchAndClaw;

public partial class SweepIntoTheSea {

	[MajorCard( "Sweep Into the Sea", 4, Element.Sun, Element.Air, Element.Water ), Slow, FromPresence( 2 )]
	[Instructions( "Push all Explorer and Town one land towards the nearest Ocean. -or- If target land is Coastal, destroy all Explorer and Town. -If you have- 3 Sun, 2 Water: Repeat on an adjacent land." ), Artist( Artists.JoshuaWright )]
	static public async Task ActAsync( TargetSpaceCtx ctx ) {
		if( ctx.IsCoastal ) {
			await ctx.Invaders.DestroyAll(Human.Explorer_Town);
		} else {
			Space? closerSpace = await SelectSpaceCloserToTheOcean(ctx);
			if(closerSpace is null) return; // must be in stasis or disconnected somehow
			await PushAllTokensTo(ctx, closerSpace, Human.Explorer_Town);
		}
	}

	static async Task<Space?> SelectSpaceCloserToTheOcean( TargetSpaceCtx ctx ) {
		var oceans = GameState.Current.Island.Boards.Select( b => b.Ocean.ScopeSpace );
		var distanceFromOceans = new DistanceFromOceanCalculator()
			.SetTargets( oceans )
			.Calculate();
		if( !distanceFromOceans.TryGet( ctx.Space, out int curDistance ) ) return null; // no way to an Ocean (e.g. the Endless Dark)

		return await ctx.Self.Select( 
			"Push explorer/town towards ocean", 
			ctx.Space.Adjacent.Where( tokens => distanceFromOceans.TryGet( tokens, out int d ) && d < curDistance ), 
			Present.Always 
		);
	}

	static async Task PushAllTokensTo( TargetSpaceCtx ctx, Space destination, params HumanTokenClass[] groups ) {
		// !!! This is supposed to be Push! not a Move - does it make a difference?
		// The pieces there now, each once: one sent straight back (Bargain of Coursing Paths' mark on the destination) is not
		// pushed again, or this never ends.
		var pieces = ctx.Space.HumanOfAnyTag( groups ).Select( token => (token, count: ctx.Space[token]) ).ToArray();
		foreach(var (token, count) in pieces) {
			int stillThere = Math.Min( count, ctx.Space[token] );
			if(0 < stillThere)
				await token.On(ctx.Space).MoveTo(destination, stillThere);
		}
	}

	#region DistanceFromOceanCalculator

	class DistanceFromOceanCalculator {

		readonly Queue<Space> spacesLessThanLimit = new();
		readonly Dictionary<Space, int> shortestDistances = [];

		public DistanceFromOceanCalculator SetTargets( IEnumerable<Space> targets ) {
			foreach(var target in targets) {
				shortestDistances.Add( target, 0 );
				spacesLessThanLimit.Enqueue( target );
			}
			return this;
		}

		public DistanceFromOceanCalculator Calculate() {
			while(spacesLessThanLimit.Count > 0) {
				// get next
				var cur = spacesLessThanLimit.Dequeue(); // Instead of just getting next, we could select the lowest value first

				// add neighbors to dictionary and evaluated its neighbors
				int neighborDist = shortestDistances[cur] + 1;
				foreach(var a in cur.Adjacent) {
					if(!shortestDistances.TryGetValue( a, out int shortedDistance ) || neighborDist < shortedDistance) {
						shortedDistance = neighborDist;
						shortestDistances[a] = shortedDistance;
						spacesLessThanLimit.Enqueue( a );
					}
				}
			}
			return this;
		}

		public bool TryGet( Space space, out int distance ) => shortestDistances.TryGetValue( space, out distance );

	}
	#endregion DistanceFromOceanCalculator

}