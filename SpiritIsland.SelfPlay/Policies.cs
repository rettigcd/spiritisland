using SpiritIsland.Agent;

namespace SpiritIsland.SelfPlay;

/// <summary>
/// Answers decisions, and nothing more: the runner owns the seed loop and the bookkeeping. One instance plays one game.
/// The game is passed so a policy may read the state; it must not call <see cref="AgentGame.Select"/> itself.
/// </summary>
public interface IPolicy {
	/// <returns>One of <paramref name="decision"/>'s options.</returns>
	string Choose( AgentGame game, DecisionSnapshot decision );
}

/// <summary> Makes a policy for one game. Policies are named on the command line. </summary>
public static class Policies {

	public static readonly string[] Names = ["random", "rules", "mc:<rollouts per option> (flat Monte Carlo, e.g. mc:20)"];

	public static IPolicy Create( string name, int agentSeed ) {
		if( name == "random" ) return new RandomPolicy( agentSeed );
		if( name == "rules" ) return new RulesPolicy( agentSeed );
		if( name.StartsWith( "mc:" ) && int.TryParse( name[3..], out int n ) && n > 0 ) return new FlatMonteCarloPolicy( agentSeed, n );
		throw new ArgumentException( $"Unknown policy '{name}'. Options: {string.Join( ", ", Names )}" );
	}
}

/// <summary> The baseline: uniform among the offered options. Same choices as <see cref="RandomAgent"/> for the same seed. </summary>
public sealed class RandomPolicy( int agentSeed ) : IPolicy {
	readonly Random _rnd = new( agentSeed );
	public string Choose( AgentGame game, DecisionSnapshot decision ) => decision.Options[_rnd.Next( decision.Options.Length )];
}
