using SpiritIsland.Invaders.Ravage;

namespace SpiritIsland;

static public class SitOutRavage {

	/// <summary>
	/// User Selects which tokens to sit out. And sits them out for *this-action* only.
	/// </summary>
	static public async Task SelectFightersAndSitThemOut( this SourceSelector sourceSelector, Spirit spirit, Present present = Present.Done ) {
		CountDictionary<HumanToken> sitOuts = [];
		HashSet<SpaceSpec> targetSpaces = [];

		IAsyncEnumerable<SpaceToken> selectedTokens = sourceSelector
			.ConfigOnlySelectEachOnce()
			.GetEnumerator( spirit, Prompt.RemainingParts( "For Ravage, Sit Out" ), present );

		await foreach(var st in selectedTokens) {
			targetSpaces.Add(st.Space.SpaceSpec);
			++sitOuts[st.Token.AsHuman()];
		}

		switch(targetSpaces.Count) {
			case 0: 
				return;
			case 1:
				SitOutThisRavageAction( targetSpaces.Single().ScopeSpace, sitOuts );
				return;
			default: 
				throw new InvalidOperationException( "SelectFightersAndSitThemOut is only designed to work on 1 space at a time but this is targetting: " + string.Join( ",", targetSpaces ) );
		}

	}

	static public void AllSitOutThisRavageAction( Space space, HumanTokenClass tokenClass) {
		var humans = space.HumanOfTag(tokenClass)
			.ToDictionary(x => x, x => space[x])
			.ToCountDict();
		SitOutThisRavageAction(space,humans);
	}

	/// <summary>
	/// Sits out pre-selected tokens from the Count-Dictionary
	/// </summary>
	static public void SitOutThisRavageAction( Space space, CountDictionary<HumanToken> sitOuts ) {
		foreach(var pair in sitOuts)
			DontParticipateInRavageThisAction( space, pair.Key, pair.Value );
	}

	/// <summary>
	/// Marks 1 Token Type as not-participating (and queues up restore at end of acction
	/// </summary>
	static void DontParticipateInRavageThisAction( Space space, HumanToken humanToken, int countToNotParticipate ) {
		HumanToken sittingOut = SitOut( humanToken );
		if( sittingOut == humanToken ) return; // already sitting out (e.g. picked again by a second Ravage in the same action)
		space.Humans( countToNotParticipate, humanToken ).Adjust( _ => sittingOut ); // migrates group to new token type
		ActionScope.Current.AtEndOfThisAction( scope => {
			// Restore only those still here and unchanged: some may have been removed, or changed, since.
			int stillSittingOut = System.Math.Min( countToNotParticipate, space[sittingOut] );
			if( 0 < stillSittingOut )
				space.Humans( stillSittingOut, sittingOut ).Adjust( _ => humanToken );
		} );
	}
	static HumanToken SitOut(HumanToken humanToken) => humanToken.SetRavageSide( RavageSide.None );

}