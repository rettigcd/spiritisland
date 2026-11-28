using SpiritIsland.JaggedEarth;

namespace SpiritIsland.Tests.Multiplayer;

/// <summary>
/// The Invader phase for several spirits: a card's Ravage, Build or Explore can be resolved one land at a time with the same result
/// as all at once, and the prompts that used to go to seat 0 go to the spirit whose board it is.
/// </summary>
public class InvaderPhase_Tests {

	static GameState NewGame() => new GameConfiguration().ConfigSpirits( VitalStrength.Name, RiverSurges.Name ).ConfigBoards( "A", "B" ).BuildGame();

	/// <summary>
	/// A Jungle card in the slot and 1 Explorer on every Jungle land, resolved either all at once or one land at a time (BeginCard, each land,
	/// the end). Returns the whole game's state afterwards.
	/// </summary>
	static Task<string> Resolve( string slotLabel, bool oneLandAtATime ) => Task.Run( async () => {
		GameState gs = NewGame();
		ActionScope.Initialize( gs.RootScope );
		InvaderSlot slot = slotLabel switch {
			"Ravage" => gs.InvaderDeck.Ravage,
			"Build" => gs.InvaderDeck.Build,
			_ => gs.InvaderDeck.Explore,
		};
		InvaderCard card = InvaderCard.Stage1( Terrain.Jungle );
		slot.Cards.Clear();
		slot.Cards.Add( card );
		foreach( Space land in ActionScope.Current.Spaces.Where( card.MatchesCard ) )
			land.Given_HasTokens( "1E@1" );

		if( oneLandAtATime ) {
			LandSteps steps = slot.BeginCard( card, gs ) ?? throw new InvalidOperationException( "the slot's engine should be steppable" );
			foreach( Space land in steps.Lands )
				await steps.DoLandAsync( land );
			await steps.EndAsync();
			await slot.CompleteAsync( gs );
		} else
			await slot.Execute( gs );
		return gs.ToJson( new GameStateSerializationContext( gs ) ).ToJsonString();
	} );

	[Theory]
	[InlineData( "Ravage" )]
	[InlineData( "Build" )]
	[InlineData( "Explore" )]
	public async Task ACardResolvedOneLandAtATime_GivesTheSameGameAsAllAtOnce( string slot ) {
		string whole = await Resolve( slot, oneLandAtATime: false );

		string byLand = await Resolve( slot, oneLandAtATime: true );

		byLand.ShouldBe( whole );
	}

	[Fact]
	public async Task ASkippedCard_HasNoLandsToResolve() {
		await Task.Run( () => {
			GameState gs = NewGame();
			ActionScope.Initialize( gs.RootScope );
			gs.InvaderDeck.Build.SkipNextNormal();

			LandSteps? steps = gs.InvaderDeck.Build.BeginCard( InvaderCard.Stage1( Terrain.Jungle ), gs );

			steps.ShouldNotBeNull();
			steps.Lands.ShouldBeEmpty();
		} );
	}

	[Fact]
	public async Task AnEngineThatReplacesActivateCard_IsNotSteppedByLand() {
		await Task.Run( () => {
			GameState gs = NewGame();
			ActionScope.Initialize( gs.RootScope );
			gs.InvaderDeck.Ravage.Engine = new RavageEngineThatReplacesActivateCard();

			gs.InvaderDeck.Ravage.BeginCard( InvaderCard.Stage1( Terrain.Jungle ), gs ).ShouldBeNull();
		} );
	}

	class RavageEngineThatReplacesActivateCard : RavageEngine {
		public override Task ActivateCard( InvaderCard card ) => Task.CompletedTask;
	}

	[Fact]
	public async Task TheBlightCascade_IsAskedOfTheSpiritOfTheBoardTheBlightIsOn() {
		var (gs, first, second) = TwoSpiritGame.New();
		Space landOnSecondsBoard = gs.Island.Boards[1].Spaces.ScopeTokens().First( s => !s.SpaceSpec.IsOcean );
		landOnSecondsBoard.Init( Token.Blight, 1 ); // already blighted: another Blight cascades

		await TwoSpiritGame.Play( first, () => landOnSecondsBoard.Blight.AddAsync( 1 ),
			user => user.NextDecision.HasPromptPrefix( "Cascade blight from" ).ChooseFirst(),
			answers: second ); // not seat 0
	}

	[Fact]
	public async Task TheSkipBoardQuestion_IsAskedOfTheSpiritThatPlayedTheCard() {
		var (gs, first, second) = TwoSpiritGame.New();
		var skip = new InvadersSkip1Board( second );
		bool skipped = true;

		await TwoSpiritGame.Play( first, async () => skipped = await skip.Skip( gs.Island.Boards[0].Spaces.ScopeTokens().First() ),
			user => user.NextDecision.HasPrompt( "Select Board to skip all Invader actions" ).Choose( gs.Island.Boards[1].Name ),
			answers: second );

		skipped.ShouldBeFalse(); // board B is skipped, this land is on board A
	}

	[Fact]
	public void TheSpiritThatChoosesTheBoardToSkip_IsSaved() {
		var (gs, _, second) = TwoSpiritGame.New();
		var ctx = new GameStateSerializationContext( gs );

		JsonArray json = SpaceEntitySerialization.Serialize( new InvadersSkip1Board( second ), ctx );
		var restored = (InvadersSkip1Board)SpaceEntitySerialization.Deserialize( json, ctx );

		json[2]!.GetValue<int>().ShouldBe( 1 );
		SpaceEntitySerialization.Serialize( restored, ctx ).ToJsonString().ShouldBe( json.ToJsonString() );
	}

	[Fact]
	public void ASaveFromBeforeTheChooserWasSaved_StillLoads() {
		var (gs, _, _) = TwoSpiritGame.New();
		var ctx = new GameStateSerializationContext( gs );

		var restored = (InvadersSkip1Board)SpaceEntitySerialization.Deserialize( new JsonArray( "InvadersSkip1Board", null ), ctx );

		SpaceEntitySerialization.Serialize( restored, ctx )[2].ShouldBeNull();
	}
}
