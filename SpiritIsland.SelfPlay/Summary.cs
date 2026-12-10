using System.Globalization;

namespace SpiritIsland.SelfPlay;

/// <summary> Aggregates only: what goes to the console. Per-game detail stays in the CSV. </summary>
public static class Summary {

	/// <summary> Wilson score interval for a binomial proportion (95% by default). </summary>
	public static (double Lo, double Hi) Wilson( int successes, int n, double z = 1.96 ) {
		if( n == 0 ) return (0, 1);
		double p = (double)successes / n, z2 = z * z;
		double centre = p + z2 / (2 * n);
		double half = z * Math.Sqrt( p * (1 - p) / n + z2 / (4.0 * n * n) );
		double denom = 1 + z2 / n;
		return (Math.Max( 0, (centre - half) / denom ), Math.Min( 1, (centre + half) / denom ));
	}

	public static (double Mean, double Sd) MeanSd( IEnumerable<double> values ) {
		double[] v = [.. values];
		if( v.Length == 0 ) return (0, 0);
		double mean = v.Average();
		double sd = v.Length < 2 ? 0 : Math.Sqrt( v.Sum( x => (x - mean) * (x - mean) ) / (v.Length - 1) );
		return (mean, sd);
	}

	/// <summary> A few lines per setup: games, win rate with its interval, score, survival, why games ended, cost. </summary>
	public static IEnumerable<string> Lines( IEnumerable<GameRecord> records ) {
		foreach( var group in records.GroupBy( r => r.Setup ) ) {
			GameRecord[] all = [.. group];
			GameRecord[] done = [.. all.Where( r => r.Finished )];
			int wins = done.Count( r => r.Won );
			var (lo, hi) = Wilson( wins, done.Length );
			var score = MeanSd( done.Select( r => (double)r.Score ) );
			var rounds = MeanSd( done.Select( r => (double)r.Rounds ) );
			var fear = MeanSd( done.Select( r => (double)r.FearCardsEarned ) );
			double decisionsPerGame = done.Length == 0 ? 0 : done.Average( r => r.Decisions );
			double branching = done.Sum( r => r.Decisions ) == 0 ? 0 : (double)done.Sum( r => r.OptionsOffered ) / done.Sum( r => r.Decisions );
			double msPerGame = all.Average( r => r.Ms );

			yield return group.Key.Label;
			yield return F( $"  games {all.Length} ({all.Length - done.Length} error/crash/timeout)   wins {wins} = {Pct( wins, done.Length )} [95%: {lo:P1} - {hi:P1}]" );
			yield return F( $"  score {score.Mean:0.0} sd {score.Sd:0.0}   rounds {rounds.Mean:0.0} sd {rounds.Sd:0.0}   fear cards {fear.Mean:0.0} sd {fear.Sd:0.0}" );
			yield return "  ended: " + string.Join( "; ", all.GroupBy( r => r.Finished ? CauseGroup( r.Cause ) : r.Result )
				.OrderByDescending( g => g.Count() ).Take( 4 ).Select( g => $"{g.Count()}x {Short( g.Key )}" ) );
			int searched = done.Sum( r => r.Searched );
			if( searched > 0 )
				yield return F( $"  choices that mattered: {(double)done.Sum( r => r.Mattered ) / searched:P0} of {searched}   best-worst spread {done.Sum( r => r.MeanSpread * r.Searched ) / searched:0.00} rounds" );
			yield return F( $"  cost {msPerGame:0} ms/game   decisions {decisionsPerGame:0}/game, {(rounds.Mean == 0 ? 0 : decisionsPerGame / rounds.Mean):0.0}/round, {branching:0.0} options each" );
		}
	}

	/// <summary> "Blighted Island-All Things Weaken" names the blight card; the card doesn't matter for why the game ended. </summary>
	public static string CauseGroup( string cause ) => cause.StartsWith( "Blighted Island" ) ? "Blighted Island" : cause;

	static string Pct( int k, int n ) => n == 0 ? "-" : ((double)k / n).ToString( "P1", CultureInfo.InvariantCulture );
	static string F( FormattableString s ) => s.ToString( CultureInfo.InvariantCulture );
	static string Short( string s ) => s.Length <= 60 ? s : s[..57] + "...";
}
