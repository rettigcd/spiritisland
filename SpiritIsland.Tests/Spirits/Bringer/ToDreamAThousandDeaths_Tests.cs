namespace SpiritIsland.Tests.Spirits.BringerNS;

[Collection("BaseGame Spirits")]
[Trait("SpecialRule","ToDreamAThousandDeaths")]
public class ToDreamAThousandDeaths_Tests {

	readonly Board _board;
	readonly GameState _gameState;
	readonly Spirit _spirit;

	public ToDreamAThousandDeaths_Tests(){
		_spirit = new Bringer();
		_board = Boards.A;
		_gameState = new SoloGameState( _spirit, _board );
		_gameState.Initialize();

		// Disable destroying presence
		_gameState.DisableBlightEffect();

	}

	TargetSpaceCtx MakeFreshPowerCtx(ActionScope actionScope) {
		actionScope.Owner = _spirit;
		return _spirit.Target( _board[5] );
	}

	// 1: Raging Storm - 1 damage to each invader (slow)
	static readonly Func<TargetSpaceCtx,Task> OneDamageToEachAsync = RagingStorm.ActAsync;
	// 1 & 2: The Jungle Hugers - destroy all explorers and all towns
	static readonly Func<TargetSpaceCtx, Task> DestroyAllExplorersAndTownsAsync = TheJungleHungers.ActAsync;
	// 4, cleansing flood - 4 damage (+10 if you hvae 4 water)
	static readonly Func<TargetSpaceCtx, Task> FourDamage = CleansingFloods.ActAsync;

	[Theory]
	[InlineData( "damage" )]
	[InlineData( "destroy" )]
	public async Task DreamKilledExplorers_ArePushed(string method) {
		const int count = 2;

		var tokens = _board[5].ScopeSpace;

		// Given: 2 explorers
		tokens.Given_InitSummary("2E@1");

		List<string> log = [];

		// When: damaging / destroying each invader
		await using ActionScope scope = await ActionScope.StartSpiritAction(ActionCategory.Spirit_Power,_spirit);
		Func<TargetSpaceCtx,Task> powerCardActionAsync = (method switch { "damage" => OneDamageToEachAsync, "destroy" => DestroyAllExplorersAndTownsAsync, _ => throw new Exception(nameof(method)) });
		await powerCardActionAsync( MakeFreshPowerCtx( scope ) )
			.AwaitUser( user => {
				log.Add( IslandState() );
				// Then: dream-death allows User pushes them
				for(int i = 0; i < count; ++i ) {
					user.NextDecision.HasPrompt("Push E@1 to")
						//.HasFromOptions("E@1").ChooseFrom("E@1")
						//.HasToOptions("A1,A4,A6,A7,A8").ChooseFrom("A7");
						.HasOptions("A1,A4,A6,A7,A8").Choose("A7");
					log.Add(IslandState());
				}
			} ).ShouldComplete(method);

		// And: 0-fear
		Assert_GeneratedFear( 0 );

		log.Add(IslandState());

		//  and: explorer on destination
		var gs = GameState.Current;
		_board[7].Assert_HasInvaders( $"{count}E@1" );
		//  and: not at origin
		_board[5].Assert_HasInvaders("");
	}

	[Fact]
	public async Task NotMyPower_DestroysNormally() {
		var land = _board[5].ScopeSpace;
		land.Given_InitSummary("2E@1");

		// When: something other than Bringer's Powers destroys an explorer (e.g. a fear card)
		await using( ActionScope scope = await ActionScope.Start(ActionCategory.Fear) )
			await land.Destroy( land.HumanOfTag( Human.Explorer ).Single(), 1 ).ShouldComplete("destroy");

		// Then: it is destroyed, not pushed
		_board[5].Assert_HasInvaders("1E@1");
		Assert_GeneratedFear( 0 );
	}

	static string IslandState() {
		return GameState.Current.Spaces_Unfiltered.OrderBy(x=>x.Label)
			.Select( x=>x.ToString() )
			.Join(", ");
	}

	[Fact]
	public async Task KillingTown_GeneratesFear_PushesIt() {
		const int count = 2;
		var pushDestination = _board[5];
		var targetSpace = _board[4];

		// generate 2 fear per town destroyed,
		// pushes town

		// Given: 2 towns on target
		targetSpace.Given_HasTokens($"{count}T@2");
		//   And: spirit can target the target space (JungleHungers requires presence in jungle at range-1
		_spirit.Given_IsOn(_board[3]); // so 
		//   And: nothing on PUSH-Destinatoin
		pushDestination.Given_ClearTokens();

		// When: destroying towns
		await _spirit.When_ResolvingCard<TheJungleHungers>( user => {
			user.NextDecision.Choose(targetSpace.Label);
			// Then: dream-death allows User pushes them
			for( int i = 0; i < count; ++i )
				user.NextDecision.HasPrompt("Push T@2 to")
					// .HasFromOptions("T@2 on A4").ChooseFrom("T@2 on A4")
					// .HasToOptions("A1,A2,A3,A5").ChooseTo("A5");
					.HasOptions("A1,A2,A3,A5").Choose("A5");
		});

		// And:4-fear
		Assert_GeneratedFear( count * 2 );
		// And: town on destination
		pushDestination.ScopeSpace.Summary.ShouldBe( $"{count}T@2" );
		// And: not at origin
		targetSpace.Assert_HasInvaders("");

	}

	[Fact]
	public async Task DreamDamageResetsEachPower() {

		// Given: 2 explorers
		_board[5].Given_HasTokens("1C@3");
		// ctx.Tokens.AdjustDefault( Human.City, 1 );

		// When: 3 separate actinos cause 1 damage
		async Task Run3Async() {
			await Run_OneDamageToEachAsync();
			await Run_OneDamageToEachAsync();
			await Run_OneDamageToEachAsync();
		}
		await Run3Async().ShouldComplete("run-3");

		// And: 0-fear
		Assert_GeneratedFear( 0 ); // city never destroyed
	}

	async Task Run_OneDamageToEachAsync() {
		await using var actionScope = await ActionScope.StartSpiritAction(ActionCategory.Spirit_Power,_spirit);
		await OneDamageToEachAsync( MakeFreshPowerCtx( actionScope ) );
	}

	[Fact]
	public async Task ConsecutivePowersCanDreamKillMultipletimes() {

		// Given: 1 very-damaged city
		var tokens = _board[5].ScopeSpace;
		tokens.Setup( StdTokens.City1, 1 );

		// When: 3 separate actinos cause 1 damage
		// EACH power gets a fresh ctx so INVADERS can reset
		await Run_OneDamageToEachAsync();
		await Run_OneDamageToEachAsync();
		await Run_OneDamageToEachAsync();

		// And: 0-fear
		Assert_GeneratedFear( 3*5 ); // city never destroyed
		// City still there
		tokens[ StdTokens.City1 ].ShouldBe(1);
	}

	[Fact]
	public async Task MaxKillOnce() {

		var log = GameState.Current.LogAsStringList();

		var tokens = _board[5].ScopeSpace;

		// Given: 1 very-damaged city
		tokens.Setup( StdTokens.City1, 1 );

		{
			await using ActionScope scope = await ActionScope.StartSpiritAction(ActionCategory.Spirit_Power,_spirit);

			// When: doing 4 points of damage
			await FourDamage( MakeFreshPowerCtx( scope ) )
				.AwaitUser( user=> {
					user.NextDecision.HasPrompt( "Damage (4 remaining)" ).HasOptions( "C@1" ).Choose( "C@1" );
				} ).ShouldComplete("4 damage");

			// Then: 0-fear
			Assert_GeneratedFear( 1 * 5 ); // city only destroyed once

			// Current implementation - Destroyed City is removed until end of action.
		}

		// But: after scope done, original is restored
		tokens[StdTokens.City1].ShouldBe( 1 );

	}

	static void Assert_GeneratedFear( int expectedFearCount ) {
		var fear = GameState.Current.Fear;
		int actualGeneratedFear = fear.EarnedFear + 4 * fear.ActivatedCards.Count;
		actualGeneratedFear.ShouldBe(expectedFearCount,"fear countis wrong");
	}

	[Fact]
	public void ViolenceAspect_OverridesDreamFear_OnlyOnItsOwnSpirit() {
		// Given: 2 separate Bringers
		var plain = new Bringer();
		var violent = new Bringer();

		// When: Violence applied to only 1 of them
		new Violence().ModSpirit( violent );

		// Then: only that spirit's own DreamMod is overridden ...
		violent.DreamMod.DreamFear[0].ShouldBe( 1 );
		violent.DreamMod.DreamFear[1].ShouldBe( 3 );
		//  ... the other Bringer (and any future one) is unaffected - not a process-wide static.
		plain.DreamMod.DreamFear[0].ShouldBe( 0 );
		plain.DreamMod.DreamFear[1].ShouldBe( 2 );
	}

}
