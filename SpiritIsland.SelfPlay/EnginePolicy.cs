using System.Text.Json.Nodes;
using SpiritIsland.Agent;

namespace SpiritIsland.SelfPlay;

/// <summary>
/// "eng:&lt;n&gt;[:&lt;inner&gt;]", plan step 9: tests whether maximizing the engine early wins games. In the first
/// <see cref="PowerMeter.Rounds"/> rounds, each engine decision (growth, presence track, card play, card draw) is decided by
/// <paramref name="rolloutsPerOption"/> rollouts per option that stop at the end of those rounds and score the
/// <see cref="PowerMeter"/> power score of the whole game so far. Every other decision, and everything later, is the inner
/// policy's (rules3 by default), which also plays the rollouts. Presence options are compared per track slot (the land is
/// then the inner policy's choice).
/// </summary>
public sealed class EnginePolicy( int seed, int rolloutsPerOption, string inner = "rules3" ) : IPolicy {

	readonly Random _rnd = new( seed );
	readonly IPolicy _inner = Policies.Create( inner, seed );
	readonly PowerMeter _meter = new();
	public string Inner { get; } = inner;

	public string Choose( AgentGame game, DecisionSnapshot decision ) {
		GameState gs = game.GameState;
		_meter.Observe( gs );
		if( gs.RoundNumber > PowerMeter.Rounds || !OpeningSearch.IsEngineDecision( decision.Prompt ) || decision.Options.Length < 2 )
			return _inner.Choose( game, decision );

		var groups = decision.Options.GroupBy( OpeningSearch.Abstract ).Select( g => g.ToArray() ).ToArray();
		if( groups.Length < 2 ) return _inner.Choose( game, decision );
		JsonObject save = game.Save();
		string[] best = groups.MaxBy( g => Enumerable.Range( 0, rolloutsPerOption )
			.Average( _ => FlatMonteCarloPolicy.Rollout( (JsonObject)save.DeepClone(), g[0], _rnd.Next(), Inner, _meter, powers: true ) ) )!;
		return best.Length == 1 ? best[0] : _inner.Choose( game, decision with { Options = best } );
	}
}
