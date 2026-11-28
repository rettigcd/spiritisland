using SpiritIsland.Multiplayer;

namespace SpiritIsland.Tests.Multiplayer;

public class Lockstep_Tests {

	// Brings a Lockstep to the given step by finishing every step before it, seats in order.
	static Lockstep At( int spirits, SyncStep step ) {
		var l = new Lockstep( spirits );
		while( l.Step != step ) {
			if( l.Step == SyncStep.Invaders ) l.FinishInvaders();
			else for( int i = 0; i < spirits; ++i ) l.MarkDone( i );
		}
		return l;
	}

	static void AllDone( Lockstep l, params int[] order ) { foreach( int seat in order ) l.MarkDone( seat ); }

	[Fact]
	public void StartsInInit_NobodyDone_EveryoneWaitedOn() {
		var l = new Lockstep( 3 );
		l.Step.ShouldBe( SyncStep.Init );
		l.WaitingOn.ShouldBe( [0, 1, 2] );
		Enumerable.Range( 0, 3 ).ShouldAllBe( i => l.CanAct( i ) && !l.IsDone( i ) );
	}

	[Theory]
	[InlineData( 2 )]
	[InlineData( 3 )]
	[InlineData( 4 )]
	public void StepDoesNotMoveUntilTheLastSpiritIsDone( int spirits ) {
		var l = At( spirits, SyncStep.Growth );
		for( int i = 0; i < spirits - 1; ++i ) {
			l.MarkDone( i ).ShouldBeNull();
			l.Step.ShouldBe( SyncStep.Growth );
		}
		l.WaitingOn.ShouldBe( [spirits - 1] );
		l.MarkDone( spirits - 1 ).ShouldBe( new StepAdvance( SyncStep.Growth, SyncStep.Fast, false ) );
	}

	[Fact]
	public void SpiritsMayFinishInAnyOrder() {
		foreach( int[] order in new[] { new[] { 0, 1, 2 }, [2, 1, 0], [1, 0, 2], [1, 2, 0] } ) {
			var l = At( 3, SyncStep.Fast );
			AllDone( l, order );
			l.Step.ShouldBe( SyncStep.Invaders );
		}
	}

	[Fact]
	public void ADoneSpiritCannotActAndIsNotWaitedOn() {
		var l = At( 2, SyncStep.Fast );
		l.MarkDone( 1 );
		l.IsDone( 1 ).ShouldBeTrue();
		l.CanAct( 1 ).ShouldBeFalse();
		l.CanAct( 0 ).ShouldBeTrue();
		l.WaitingOn.ShouldBe( [0] );
	}

	[Fact]
	public void MarkingTheSameSpiritDoneTwiceIsAnError() {
		var l = At( 2, SyncStep.Fast );
		l.MarkDone( 0 );
		Should.Throw<InvalidOperationException>( () => l.MarkDone( 0 ) );
	}

	[Fact]
	public void DoneFlagsClearWhenTheStepMoves() {
		var l = At( 2, SyncStep.Growth );
		AllDone( l, 0, 1 );
		l.Step.ShouldBe( SyncStep.Fast );
		l.IsDone( 0 ).ShouldBeFalse();
		l.IsDone( 1 ).ShouldBeFalse();
		l.WaitingOn.ShouldBe( [0, 1] );
	}

	[Fact]
	public void TheRoundGoesInitGrowthFastInvadersSlowTimePassesThenGrowthAgain() {
		var l = new Lockstep( 2 );
		var seen = new List<SyncStep>();
		l.StepChanged += seen.Add;

		AllDone( l, 0, 1 ); // Init
		for( int round = 0; round < 2; ++round ) {
			AllDone( l, 0, 1 ); // Growth
			AllDone( l, 1, 0 ); // Fast
			l.FinishInvaders();
			AllDone( l, 0, 1 ); // Slow
			AllDone( l, 1, 0 ); // TimePasses
		}

		seen.ShouldBe( [
			SyncStep.Growth, SyncStep.Fast, SyncStep.Invaders, SyncStep.Slow, SyncStep.TimePasses, SyncStep.Growth,
			SyncStep.Fast, SyncStep.Invaders, SyncStep.Slow, SyncStep.TimePasses, SyncStep.Growth,
		] );
	}

	[Fact]
	public void OnlyTheMoveOutOfTimePassesStartsANewRound() {
		var l = new Lockstep( 2 );
		var advances = new List<StepAdvance>();
		void Finish() { l.MarkDone( 0 ); advances.Add( l.MarkDone( 1 )! ); }

		Finish(); // Init
		for( int round = 0; round < 2; ++round ) {
			Finish(); // Growth
			Finish(); // Fast
			advances.Add( l.FinishInvaders() );
			Finish(); // Slow
			Finish(); // TimePasses
		}

		advances.Count( a => a.NewRound ).ShouldBe( 2 );
		advances.Where( a => a.NewRound ).ShouldAllBe( a => a.From == SyncStep.TimePasses && a.To == SyncStep.Growth );
	}

	[Fact]
	public void InvadersAreSeatZeroOnly_EveryoneElseWaits() {
		var l = At( 3, SyncStep.Invaders );
		l.CanAct( 0 ).ShouldBeTrue();
		l.CanAct( 1 ).ShouldBeFalse();
		l.CanAct( 2 ).ShouldBeFalse();
		l.WaitingOn.ShouldBe( [0] );
	}

	[Fact]
	public void InvadersHaveNoDoneFlags() {
		var l = At( 2, SyncStep.Invaders );
		Should.Throw<InvalidOperationException>( () => l.MarkDone( 0 ) );
	}

	[Fact]
	public void FinishInvadersOutsideTheInvaderPhaseIsAnError() {
		Should.Throw<InvalidOperationException>( () => At( 2, SyncStep.Fast ).FinishInvaders() );
	}

	[Fact]
	public void FinishingInvadersMovesEveryoneToSlow_NobodyDone() {
		var l = At( 2, SyncStep.Invaders );
		l.FinishInvaders().ShouldBe( new StepAdvance( SyncStep.Invaders, SyncStep.Slow, false ) );
		l.WaitingOn.ShouldBe( [0, 1] );
	}

	[Fact]
	public void SpiritDoneIsRaisedForEachSpirit_BeforeTheStepChanges() {
		var l = At( 2, SyncStep.Fast );
		var events = new List<string>();
		l.SpiritDone += seat => events.Add( "done" + seat );
		l.StepChanged += step => events.Add( step.ToString() );
		AllDone( l, 1, 0 );
		events.ShouldBe( ["done1", "done0", "Invaders"] );
	}

	[Fact]
	public void ASoloSpiritMovesStraightThrough() {
		var l = new Lockstep( 1 );
		l.MarkDone( 0 )!.To.ShouldBe( SyncStep.Growth );
		l.MarkDone( 0 )!.To.ShouldBe( SyncStep.Fast );
	}

	[Fact]
	public void SeatsAreRangeChecked() {
		var l = new Lockstep( 2 );
		Should.Throw<ArgumentOutOfRangeException>( () => l.MarkDone( 2 ) );
		Should.Throw<ArgumentOutOfRangeException>( () => l.IsDone( -1 ) );
		Should.Throw<ArgumentOutOfRangeException>( () => new Lockstep( 0 ) );
	}

	[Fact]
	public void SlowEndsInTimePasses_NotInGrowth_AndThatMoveIsNotANewRound() {
		var l = At( 2, SyncStep.Slow );
		AllDone( l, 0 );
		l.Step.ShouldBe( SyncStep.Slow );

		l.MarkDone( 1 ).ShouldBe( new StepAdvance( SyncStep.Slow, SyncStep.TimePasses, false ) );
		l.WaitingOn.ShouldBe( [0, 1] );
	}

	[Fact]
	public void TimePassesWaitsForEverySpirit_ThenTheRoundStartsAgain() {
		var l = At( 3, SyncStep.TimePasses );

		l.MarkDone( 2 ).ShouldBeNull();
		l.MarkDone( 0 ).ShouldBeNull();
		l.Step.ShouldBe( SyncStep.TimePasses );
		l.WaitingOn.ShouldBe( [1] );

		l.MarkDone( 1 ).ShouldBe( new StepAdvance( SyncStep.TimePasses, SyncStep.Growth, true ) );
		l.WaitingOn.ShouldBe( [0, 1, 2] );
	}

	[Fact]
	public void ASpiritInTimePasses_CanActUntilItIsDone() {
		var l = At( 2, SyncStep.TimePasses );
		l.CanAct( 0 ).ShouldBeTrue();
		l.MarkDone( 0 );
		l.CanAct( 0 ).ShouldBeFalse();
		l.CanAct( 1 ).ShouldBeTrue();
	}
}
