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

	public static readonly string[] Names = ["random", "rules", "rules2 (rules, plus aim at the lands the face-up Ravage/Build cards match)", "rules2+track+reclaim+site+threat+elements+gather (extra rules, any subset)", "rules3[+extra...] (rules2 with each spirit's own extras, plus any given)", "mc:<rollouts per option>[:rules|rules2|rules3] (flat Monte Carlo, rollouts random or by the rules; e.g. mc:20, mc:10:rules)", "sh:<n>[:rules] (the same budget spent by successive halving)", "eng:<n>[:<inner>] (rounds 1-4: engine decisions by n rollouts each maximizing the power score; otherwise inner, rules3 by default)", "look:<n>[:<inner>[:<phases>]] (each choice by n short continuations past the next Invader phase(s), scored by a board evaluation)"];

	public static IPolicy Create( string name, int agentSeed ) {
		if( name == "random" ) return new RandomPolicy( agentSeed );
		string[] parts = name.Split( '+' ); // rules|rules2|rules3[+extra...]
		if( parts[0] is "rules" or "rules2" or "rules3" ) {
			var extras = parts.Skip( 1 ).ToHashSet();
			if( extras.FirstOrDefault( e => !RulesPolicy.Extras.Contains( e ) ) is { } bad )
				throw new ArgumentException( $"Unknown rule '{bad}'. Extras: {string.Join( ", ", RulesPolicy.Extras )}" );
			return parts[0] == "rules3"
				? new RulesPolicy( agentSeed, threatAware: true, extras, perSpirit: true ) // the spirit's own extras, plus these
				: new RulesPolicy( agentSeed, threatAware: parts[0] == "rules2", extras );
		}
		string[] mc = name.Split( ':' ); // mc|sh:<rollouts per option>[:<rollout policy>]
		if( mc[0] == "look" && mc.Length is >= 2 and <= 4 && int.TryParse( mc[1], out int ln ) && ln > 0 )
			return new LookaheadPolicy( agentSeed, ln, mc.Length >= 3 ? mc[2] : "rules3", mc.Length == 4 ? int.Parse( mc[3] ) : 1 );
		if( mc[0] == "eng" && mc.Length is 2 or 3 && int.TryParse( mc[1], out int en ) && en > 0 )
			return new EnginePolicy( agentSeed, en, mc.Length == 3 ? mc[2] : "rules3" );
		if( mc[0] is "mc" or "sh" && mc.Length is 2 or 3 && int.TryParse( mc[1], out int n ) && n > 0 )
			return new FlatMonteCarloPolicy( agentSeed, n, mc.Length == 3 ? mc[2] : "random" ) { Halving = mc[0] == "sh" };
		throw new ArgumentException( $"Unknown policy '{name}'. Options: {string.Join( ", ", Names )}" );
	}
}

/// <summary> The baseline: uniform among the offered options. Same choices as <see cref="RandomAgent"/> for the same seed. </summary>
public sealed class RandomPolicy( int agentSeed ) : IPolicy {
	readonly Random _rnd = new( agentSeed );
	public string Choose( AgentGame game, DecisionSnapshot decision ) => decision.Options[_rnd.Next( decision.Options.Length )];
}
