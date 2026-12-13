#nullable enable
namespace SpiritIsland.Tests.Serialization;

/// <summary>
/// Round-trips for Spirit.ToJson/RestoreFromJson and SpiritPresence.ToJson/RestoreFromJson.
/// RestoreFromJson always overlays onto a *freshly
/// reconstructed* Spirit of the same concrete type/config as the original (mirroring "construct
/// through the normal path, then overwrite fields" from Fear/Island/BlightCard) - GrowthTrack's
/// Groups/PickGroups structure, InnatePowers, and Mods are assumed identical from reconstruction
/// alone and aren't part of the JSON. GrowthTrack.Used *is* captured (see
/// RoundTrips_GrowthTrackUsedProgress below) - it's real per-round runtime state, not spirit-type
/// data. See the doc comment on Spirit.ToJson for the full list of what's deliberately not captured
/// and the known gaps (non-default TargetingSourceStrategy/PowerRangeCalc, non-Card/Innate/
/// GrowthAction action factories, CustomMementoValue).
/// </summary>
public class Spirit_Tests {

	static GameStateSerializationContext CtxFor( GameState gs ) => new( gs );

	[Fact]
	public void RoundTrips_BasicFields() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.Energy = 7;
		original.TempCardPlayBoost = 2;
		original.BonusDamage = 3;
		original.Elements[Element.Fire] = 4;
		original.Elements[Element.Moon] = 1;

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		target.Energy.ShouldBe( 7 );
		target.TempCardPlayBoost.ShouldBe( 2 );
		target.BonusDamage.ShouldBe( 3 );
		target.Elements[Element.Fire].ShouldBe( 4 );
		target.Elements[Element.Moon].ShouldBe( 1 );
	}

	[Fact]
	public void RoundTrips_HandInPlayDiscardPile() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		PowerCard card = original.Hand.Single();
		original.Hand.Remove( card );
		original.InPlay.Add( card );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		target.Hand.ShouldBeEmpty();
		target.InPlay.Select( c => c.Title ).ShouldBe( [ card.Title ] );
		target.DiscardPile.ShouldBeEmpty();
	}

	[Fact]
	public async Task RoundTrips_PresenceRevealedTracksDestroyedAndIncarnaEmpowered() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		await original.Presence.Energy.RevealAsync( original.Presence.Energy.Slots.ElementAt( 1 ) ); // 1 -> 2 revealed
		original.Presence.Destroyed.Count = 2;
		original.Presence.Incarna.Empowered = true;

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		target.Presence.Energy.Revealed.Count().ShouldBe( 2 );
		target.Presence.CardPlays.Revealed.Count().ShouldBe( 1 ); // untouched, still default
		target.Presence.Destroyed.Count.ShouldBe( 2 );
		target.Presence.Incarna.Empowered.ShouldBeTrue();
	}

	/// <summary>
	/// CompoundPresenceTrack (Starlight Seeks Its Form's Energy/CardPlays, 3 parts each) used to throw in
	/// SpiritPresence.ToJson/RestoreFromJson. Reveals part0's 2nd slot and part2's 1st slot specifically (Energy2/Track_Gain1Energy -
	/// neither has an OnRevealAsync decision, unlike the "NewGrowth" slots elsewhere on this track, which
	/// present a real Growth-choice prompt when revealed), leaving the 1-slot middle part untouched.
	/// Checking RevealOptions.Count() afterward (not just Revealed.Count()) proves restore tracked *which
	/// part* revealed, not just a combined total - a "just serialize the total" bug that dumped all 3
	/// reveals into one part would fully exhaust that part's own RevealOptions entry, changing the count.
	/// </summary>
	[Fact]
	public async Task RoundTrips_CompoundPresenceTrack_PerPartRevealedCounts() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new SpiritIsland.JaggedEarth.StarlightSeeksItsForm();
		// parts sized 4/1/2, starting revealed 1/0/0 - RevealOptions is [part0, part1, part2] in order.
		Track part0Slot = original.Presence.Energy.RevealOptions.ElementAt( 0 );
		Track part2Slot = original.Presence.Energy.RevealOptions.ElementAt( 2 );
		await original.Presence.Energy.RevealAsync( part0Slot );
		await original.Presence.Energy.RevealAsync( part2Slot );

		JsonObject json = original.ToJson( ctx );

		var target = new SpiritIsland.JaggedEarth.StarlightSeeksItsForm();
		target.RestoreFromJson( json, ctx );

		target.Presence.Energy.Revealed.Count().ShouldBe( 3 ); // 2 (part0) + 0 (part1) + 1 (part2)
		target.Presence.Energy.RevealOptions.Count().ShouldBe( 3 ); // none of the 3 parts got fully exhausted
		target.Presence.CardPlays.Revealed.Count().ShouldBe( 1 ); // untouched, still default
	}

	/// <summary>
	/// FinderTrack (Finder of Paths Unseen's Energy/CardPlays - a linked-slot graph, not a linear track)
	/// used to throw in SpiritPresence.ToJson/RestoreFromJson - same section as above. Revealing one more
	/// slot beyond the constructor's initial Energy0/Card1 reveals and comparing RevealOptions/
	/// ReturnableOptions counts (not just Revealed.Count()) proves the specific slot - and its cascading
	/// effect on linked neighbors - round-tripped correctly, not just an aggregate count.
	/// </summary>
	[Fact]
	public async Task RoundTrips_FinderTrack_PerSlotStates() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen();
		await original.Presence.Energy.RevealAsync( original.Presence.Energy.RevealOptions.First() );

		JsonObject json = original.ToJson( ctx );

		var target = new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen();
		target.RestoreFromJson( json, ctx );

		target.Presence.Energy.Revealed.Count().ShouldBe( original.Presence.Energy.Revealed.Count() );
		target.Presence.Energy.RevealOptions.Count().ShouldBe( original.Presence.Energy.RevealOptions.Count() );
		target.Presence.Energy.ReturnableOptions.Count().ShouldBe( original.Presence.Energy.ReturnableOptions.Count() );
		target.Presence.CardPlays.Revealed.Count().ShouldBe( 1 ); // untouched, still just the initial Card1
	}

	[Fact]
	public void RoundTrips_DefaultTargetingSourceStrategyAndPowerRangeCalc() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit(); // TargetingSourceStrategy/PowerRangeCalc are the defaults

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.TargetingSourceStrategy.ShouldNotBeSameAs( original.TargetingSourceStrategy ); // sanity: distinct instances pre-restore
		target.RestoreFromJson( json, ctx );

		target.TargetingSourceStrategy.ShouldBeOfType<DefaultPowerSourceStrategy>();
		target.PowerRangeCalc.ShouldBeSameAs( DefaultRangeCalculator.Singleton );
	}

	[Fact]
	public void RoundTrips_NonDefaultPowerRangeCalc_RangeExtender() {
		// An active temporary override
		// (not just the default singleton) used to throw here. RangeExtender is public, so this proves
		// the fix at the Spirit.ToJson/RestoreFromJson level directly, no reflection needed.
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit { PowerRangeCalc = new RangeExtender( 2, DefaultRangeCalculator.Singleton ) };

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		var restored = target.PowerRangeCalc.ShouldBeOfType<RangeExtender>();
		restored.Previous.ShouldBeSameAs( DefaultRangeCalculator.Singleton );
	}

	[Fact]
	public void RoundTrips_NonDefaultTargetingSourceStrategy_IncludeSerpentsIncarna() {
		// Same gap, ITargetingSourceStrategy side. IncludeSerpentsIncarna is internal (FeatherAndFlame),
		// so construct it via reflection - same convention as HookActionList_Tests's internal types.
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		Type type = typeof( SpiritIsland.FeatherAndFlame.FlamesFury ).Assembly.GetType( "SpiritIsland.FeatherAndFlame.LocusOfTheSerpentsRegard+IncludeSerpentsIncarna" )!;
		var strategy = (ITargetingSourceStrategy)Activator.CreateInstance(
			type, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, [ new DefaultPowerSourceStrategy(), gs.Spirit ], null
		)!;
		var original = new TestSpirit { TargetingSourceStrategy = strategy };

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		target.TargetingSourceStrategy.ShouldBeOfType( type );
	}

	[Fact]
	public void RoundTrips_AvailableAndUsedActions_PowerCardAndGrowthAction() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		PowerCard card = original.Hand.Single();
		IActionFactory growthAction = original.GrowthTrack.Groups[0].GrowthActionFactories[0];

		original.AddActionFactory( card );        // available
		original.AddActionFactory( growthAction ); // available
		original.MarkAsResolved( card );           // -> used

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		target.UsedActions.Select( a => a.Title ).ShouldBe( [ card.Title ] );
		target.AllActions.Select( a => a.Title ).ShouldContain( growthAction.Title );
		target.AllActions.OfType<PowerCard>().ShouldBeEmpty(); // the card was used, not left available
	}

	/// <summary>
	/// GrowthTrack.Used is genuine per-round runtime state (which GrowthGroups a spirit has already
	/// picked this Growth phase) - unlike Groups/PickGroups structure, it doesn't come back "for free"
	/// from reconstruction, so it needs its own JSON capture (GrowthTrack.ToJson/RestoreFromJson).
	/// Exercises 2 PickGroups so the [pickGroupIndex, groupIndex] position pairs aren't accidentally
	/// right due to only ever testing index 0.
	/// </summary>
	[Fact]
	public void RoundTrips_GrowthTrackUsedProgress() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.GrowthTrack = new GrowthTrack(
			new GrowthGroup( new ReclaimAll() ),
			new GrowthGroup( new GainEnergy( 2 ) )
		).Add( new PickGroups( 1, new GrowthGroup( new GainPowerCard() ) ) );
		original.GrowthTrack.PickGroups[0].Groups[1].Used = true; // 2nd group of the 1st PickGroups
		original.GrowthTrack.PickGroups[1].Groups[0].Used = true; // only group of the 2nd PickGroups

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.GrowthTrack = new GrowthTrack(
			new GrowthGroup( new ReclaimAll() ),
			new GrowthGroup( new GainEnergy( 2 ) )
		).Add( new PickGroups( 1, new GrowthGroup( new GainPowerCard() ) ) );
		target.GrowthTrack.PickGroups[0].Groups[0].Used = true; // should be cleared by RestoreFromJson

		target.RestoreFromJson( json, ctx );

		target.GrowthTrack.PickGroups[0].Groups[0].Used.ShouldBeFalse();
		target.GrowthTrack.PickGroups[0].Groups[1].Used.ShouldBeTrue();
		target.GrowthTrack.PickGroups[1].Groups[0].Used.ShouldBeTrue();
	}

	[Fact]
	public void RoundTrips_AvailableAction_FastSlowAction_WrappingPlayCardForCost() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.AddActionFactory( new FastSlowAction( new PlayCardForCost( Present.Done, tax: 1 ) ) );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		IActionFactory restored = target.AllActions.Single();
		restored.ShouldBeOfType<FastSlowAction>();
		var fastSlow = (FastSlowAction)restored;
		fastSlow.Cmd.ShouldBeOfType<PlayCardForCost>();
		restored.CouldActivateDuring( Phase.Fast, target ).ShouldBeTrue();
		restored.CouldActivateDuring( Phase.Slow, target ).ShouldBeTrue();
		restored.CouldActivateDuring( Phase.Growth, target ).ShouldBeFalse();

		// present/tax are private primary-constructor fields on PlayCardForCost with no public accessor -
		// ISerializableSelfCmd.ToJson() is the intended, stable window into them (unlike compiler-generated
		// backing field names, which aren't part of the contract), so assert through that instead of reflection.
		JsonArray restoredCmdJson = ( (ISerializableSelfCmd)fastSlow.Cmd ).ToJson( ctx );
		restoredCmdJson.ToJsonString().ShouldBe( ( (ISerializableSelfCmd)new PlayCardForCost( Present.Done, tax: 1 ) ).ToJson( ctx ).ToJsonString() );
	}

	[Fact]
	public void RoundTrips_AvailableAction_RepeatCardForCost_ExcludeSurvives() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.AddActionFactory( new RepeatCardForCost( "Some Excluded Card" ) );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		IActionFactory restored = target.AllActions.Single();
		restored.ShouldBeOfType<RepeatCardForCost>();
		restored.Title.ShouldBe( "Repeat Card for Cost" );
		restored.CouldActivateDuring( Phase.Fast, target ).ShouldBeTrue();
		restored.CouldActivateDuring( Phase.Growth, target ).ShouldBeFalse();

		JsonArray restoredJson = ( (ISerializableActionFactory)restored ).ToJson( ctx );
		restoredJson.ToJsonString().ShouldBe( ( (ISerializableActionFactory)new RepeatCardForCost( "Some Excluded Card" ) ).ToJson( ctx ).ToJsonString() );
	}

	[Fact]
	public void RoundTrips_AvailableAction_RepeatCheapestCardForCost() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.AddActionFactory( new RepeatCheapestCardForCost() );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		target.AllActions.Single().ShouldBeOfType<RepeatCheapestCardForCost>();
	}

	[Fact]
	public void RoundTrips_AvailableAction_RepeatSpecificCardForCost_ResolvesWrappedCard() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		PowerCard card = original.Hand.Single();
		original.AddActionFactory( new SpiritIsland.JaggedEarth.RepeatSpecificCardForCost( card ) );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		IActionFactory restored = target.AllActions.Single();
		restored.ShouldBeOfType<SpiritIsland.JaggedEarth.RepeatSpecificCardForCost>();

		JsonArray restoredJson = ( (ISerializableActionFactory)restored ).ToJson( ctx );
		restoredJson.ToJsonString().ShouldBe( ( (ISerializableActionFactory)new SpiritIsland.JaggedEarth.RepeatSpecificCardForCost( card ) ).ToJson( ctx ).ToJsonString() );
	}

	[Fact]
	public void RoundTrips_AvailableAction_RepeatCardForFree() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.AddActionFactory( new RepeatCardForFree( 3 ) );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		IActionFactory restored = target.AllActions.Single();
		restored.ShouldBeOfType<RepeatCardForFree>();
		restored.Title.ShouldBe( "Replay Card (max cost:3)" );
	}

	[Fact]
	public void RoundTrips_AvailableAction_RelentlessRepeater_ResolvesCardAndSpaceAndCost() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		PowerCard card = original.Hand.Single();
		SpaceSpec spec = gs.Board[5];
		Space space = gs.Tokens[spec];
		var relentlessRepeater = new SpiritIsland.NatureIncarnate.RelentlessRepeater( card, space );
		original.AddActionFactory( relentlessRepeater );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		IActionFactory restored = target.AllActions.Single();
		restored.ShouldBeOfType<SpiritIsland.NatureIncarnate.RelentlessRepeater>();
		// Title bakes in the current cost (card.Cost+1, incrementing per activation) - proves _cost
		// round-tripped, not just card/space identity.
		restored.Title.ShouldBe( $"Repeat {card.Title} on {spec.Label} for {card.Cost + 1} energy." );
	}

	[Fact]
	public void RoundTrips_AvailableAction_RelentlessRepeater_KeepsItsOrigins() {
		// A repeat is not targeted again, so the origin lands the power was first used from have to survive a save.
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		PowerCard card = original.Hand.Single();
		Space target = gs.Tokens[gs.Board[5]];
		var relentlessRepeater = new SpiritIsland.NatureIncarnate.RelentlessRepeater( card, target, [gs.Tokens[gs.Board[1]], gs.Tokens[gs.Board[6]]] );
		original.AddActionFactory( relentlessRepeater );

		JsonObject json = original.ToJson( ctx );
		var restored = new TestSpirit();
		restored.RestoreFromJson( json, ctx );

		var before = ( (ISerializableActionFactory)relentlessRepeater ).ToJson( ctx );
		var after = ( (ISerializableActionFactory)restored.AllActions.Single() ).ToJson( ctx );
		after.ToJsonString().ShouldBe( before.ToJsonString() );
		after[4]!.AsArray().Select( n => n!.GetValue<string>() ).ShouldBe( ["A1", "A6"] );
	}

	[Fact]
	public void ActionFactoryRegistry_ThrowsForUnregisteredTag() {
		var ctx = CtxFor( new SoloGameState() );
		Should.Throw<NotSupportedException>( () => ActionFactoryRegistry.Deserialize( new JsonArray( "NoSuchActionFactory" ), ctx ) );
	}

	[Fact]
	public void RoundTrips_AvailableAction_ResolveSlowDuringFast() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.AddActionFactory( new ResolveSlowDuringFast() );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		target.AllActions.Single().ShouldBeOfType<ResolveSlowDuringFast>();
	}

	[Fact]
	public void RoundTrips_AvailableAction_ResolveSlowDuringFast_OrViseVersa() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.AddActionFactory( new ResolveSlowDuringFast_OrViseVersa() );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		target.AllActions.Single().ShouldBeOfType<ResolveSlowDuringFast_OrViseVersa>();
	}

	[Fact]
	public void RoundTrips_AvailableAction_AdHocGrowthAction_NotInGrowthTrack() {
		// SharpFangs.SetupAction and Ocean/Volcano/FinderOfPathsUnseen's setup actions are all
		// GrowthActions built with .ToGrowth() and added directly via AddActionFactory during spirit
		// setup - never part of GrowthTrack.PickGroups, so the position-based "Growth" resolution can't
		// find them. Falls back to "GrowthCmd", resolving the wrapped Cmd via SelfCmdRegistry.
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		var growthAction = new AddBagPresenceToBeastLand().ToGrowth();
		original.AddActionFactory( growthAction );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		IActionFactory restored = target.AllActions.Single();
		restored.ShouldBeOfType<GrowthAction>();
		var restoredGrowth = (GrowthAction)restored;
		restoredGrowth.Cmd.ShouldBeOfType<AddBagPresenceToBeastLand>();
		restoredGrowth.Phase.ShouldBe( growthAction.Phase ); // Phase.Init, from ToGrowth()
	}

	[Fact]
	public void RoundTrips_AvailableAction_ReclaimN_KeepsItsCount() {
		// Gather the Scattered Light of Stars adds a one-off GrowthAction(ReclaimN(n)), which is not in the GrowthTrack.
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var original = new TestSpirit();
		original.AddActionFactory( new GrowthAction( new ReclaimN( 3 ) ) );

		JsonObject json = original.ToJson( ctx );

		var target = new TestSpirit();
		target.RestoreFromJson( json, ctx );

		var restored = (GrowthAction)target.AllActions.Single();
		restored.Cmd.ShouldBeOfType<ReclaimN>();
		restored.Cmd.Description.ShouldBe( "Reclaim(3)" );
	}

	[Fact]
	public void SelfCmdRegistry_ThrowsForUnregisteredIActOnSpirit() {
		var ctx = CtxFor( new SoloGameState() );
		Should.Throw<NotSupportedException>( () => SelfCmdRegistry.Serialize( SpiritAction.NoAction, ctx ) );
	}

	[Fact]
	public void RoundTrips_UsedInnatePower_RealSpirit() {
		var gs = new SoloGameState();
		var ctx = CtxFor( gs );

		var provider = new SpiritIsland.Basegame.GameComponentProvider();
		Spirit original = provider.MakeSpirit( SpiritIsland.Basegame.Shadows.Name )!;
		InnatePower innate = original.InnatePowers.First();
		original.MarkAsResolved( innate );

		JsonObject json = original.ToJson( ctx );

		Spirit target = provider.MakeSpirit( SpiritIsland.Basegame.Shadows.Name )!;
		target.RestoreFromJson( json, ctx );

		target.InnateWasUsed( target.InnatePowers.First( ip => ip.Title == innate.Title ) ).ShouldBeTrue();
	}

	[Fact]
	public void TargetingSourceStrategyRegistry_ThrowsForUnknownTag() {
		Should.Throw<KeyNotFoundException>( () => TargetingSourceStrategyRegistry.Deserialize( new JsonArray( "NoSuchStrategy" ), CtxFor( new SoloGameState() ) ) );
	}

	[Fact]
	public void RangeCalcRegistry_ThrowsForUnknownTag() {
		Should.Throw<KeyNotFoundException>( () => RangeCalcRegistry.Deserialize( new JsonArray( "NoSuchCalc" ), CtxFor( new SoloGameState() ) ) );
	}

	// -- CustomStateToJson/RestoreCustomStateFromJson - the 7 known CustomMementoValue overrides.
	// Deliberately independent of
	// CustomMementoValue itself - Mementos are slated for removal later.

	[Fact]
	public void RoundTrips_ShiftingMemoryOfAges_PreparedElements() {
		var ctx = CtxFor( new SoloGameState() );

		var original = new SpiritIsland.JaggedEarth.ShiftingMemoryOfAges();
		original.PreparedElementMgr.PreparedElements[Element.Moon] = 3;
		original.PreparedElementMgr.PreparedElements[Element.Fire] = 1;

		JsonObject json = original.ToJson( ctx );

		var target = new SpiritIsland.JaggedEarth.ShiftingMemoryOfAges();
		target.RestoreFromJson( json, ctx );

		target.PreparedElementMgr.PreparedElements[Element.Moon].ShouldBe( 3 );
		target.PreparedElementMgr.PreparedElements[Element.Fire].ShouldBe( 1 );
	}

	[Fact]
	public void RoundTrips_EmberEyedBehemoth_GrowthTrackTruncation() {
		var ctx = CtxFor( new SoloGameState() );

		var original = new SpiritIsland.NatureIncarnate.EmberEyedBehemoth();
		original.GrowthTrack = new( original.GrowthTrack.Groups.Take( 3 ).ToArray() ); // same truncation DoGrowth does
		original.Incarna.Empowered = true;

		JsonObject json = original.ToJson( ctx );

		var target = new SpiritIsland.NatureIncarnate.EmberEyedBehemoth();
		target.GrowthTrack.Groups.Length.ShouldBe( 4 ); // sanity - fresh construction still has all 4
		target.RestoreFromJson( json, ctx );

		target.GrowthTrack.Groups.Length.ShouldBe( 3 );
		target.Incarna.Empowered.ShouldBeTrue();
	}

	[Fact]
	public void RoundTrips_SerpentPresence_AbsorbedPresences() {
		var spiritA = new TestSpirit();
		var absorbed = new TestSpirit();
		var gs = new GameState( [ spiritA, absorbed ], [ Boards.A ], 0 );
		var ctx = CtxFor( gs );

		spiritA.Presence = new SpiritIsland.FeatherAndFlame.SerpentPresence( spiritA );
		( (SpiritIsland.FeatherAndFlame.SerpentPresence)spiritA.Presence ).AbsorbedPresences.Add( absorbed );

		JsonObject json = spiritA.ToJson( ctx );

		var target = new SpiritIsland.FeatherAndFlame.SerpentPresence( spiritA );
		spiritA.Presence = target;
		spiritA.RestoreFromJson( json, ctx );

		target.AbsorbedPresences.ShouldBe( [ absorbed ] );
	}

	[Fact]
	public void RoundTrips_DancesUpEarthquakes_ImpendingCards() {
		var ctx = CtxFor( new SoloGameState() );

		var original = new SpiritIsland.NatureIncarnate.DancesUpEarthquakes();
		PowerCard card = original.Hand.First();
		original.Hand.Remove( card );
		original.Impending.Add( card );
		original.ImpendingEnergy[card.Title] = 2;
		original.ImpendingEnergyPerRound = 1;
		original.BonusImpendingPlays = 1;

		JsonObject json = original.ToJson( ctx );

		var target = new SpiritIsland.NatureIncarnate.DancesUpEarthquakes();
		target.RestoreFromJson( json, ctx );

		target.Impending.Select( c => c.Title ).ShouldBe( [ card.Title ] );
		target.ImpendingEnergy[card.Title].ShouldBe( 2 );
		target.ImpendingEnergyPerRound.ShouldBe( 1 );
		target.BonusImpendingPlays.ShouldBe( 1 );
	}

	/// <summary> GatewayToken already round-trips as an ordinary board token (ISerializableSpaceEntity,
	/// placed on 2 spaces) - this proves the Spirit's own reference resolves to that same restored
	/// instance rather than a disconnected third one. </summary>
	[Fact]
	public void RoundTrips_FinderOfPathsUnseen_GatewayTokenResolvesToExistingInstance() {
		var gs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		gs.Initialize();
		var ctx = CtxFor( gs );
		var original = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)gs.Spirit;

		Space from = gs.Tokens[gs.Board[2]];
		Space to = gs.Tokens[gs.Board[4]];
		original.GatewayToken = new GatewayToken( original.Presence.Token, from, to );

		JsonObject tokensJson = gs.Tokens.ToJson( ctx );
		JsonObject spiritJson = original.ToJson( ctx );

		var restoredGs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		restoredGs.Initialize();
		var restoredCtx = CtxFor( restoredGs );
		Tokens_ForIsland.FromJson( restoredGs.Tokens, tokensJson, restoredCtx );
		var target = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)restoredGs.Spirit;
		target.RestoreFromJson( spiritJson, restoredCtx );

		GatewayToken restoredOnFrom = restoredGs.Tokens[restoredGs.Board[2]].OfType<GatewayToken>().Single();
		GatewayToken restoredOnTo = restoredGs.Tokens[restoredGs.Board[4]].OfType<GatewayToken>().Single();
		restoredOnFrom.ShouldBeSameAs( restoredOnTo ); // both spaces end up sharing the one live instance
		target.GatewayToken.ShouldBeSameAs( restoredOnFrom ); // spirit resolves to that same instance, not a fresh one
	}

	/// <summary> Another gateway can end on the land where Finder's own starts (self-play, Finder seed 128): the restore
	/// must pick Finder's own of the two, not fail on finding more than one. </summary>
	[Fact]
	public void RoundTrips_FinderOfPathsUnseen_GatewayWhoseLandHasAnotherGateway() {
		var gs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		gs.Initialize();
		var ctx = CtxFor( gs );
		var original = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)gs.Spirit;

		Space from = gs.Tokens[gs.Board[2]];
		_ = new GatewayToken( original.Presence.Token, gs.Tokens[gs.Board[3]], from ); // ends on "from"
		original.GatewayToken = new GatewayToken( original.Presence.Token, from, gs.Tokens[gs.Board[4]] );

		JsonObject tokensJson = gs.Tokens.ToJson( ctx );
		JsonObject spiritJson = original.ToJson( ctx );

		var restoredGs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		restoredGs.Initialize();
		var restoredCtx = CtxFor( restoredGs );
		Tokens_ForIsland.FromJson( restoredGs.Tokens, tokensJson, restoredCtx );
		var target = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)restoredGs.Spirit;
		target.RestoreFromJson( spiritJson, restoredCtx );

		restoredGs.Tokens[restoredGs.Board[2]].OfType<GatewayToken>().Count().ShouldBe( 2 ); // still two gateways, not one
		GatewayToken own = restoredGs.Tokens[restoredGs.Board[4]].OfType<GatewayToken>().Single();
		restoredGs.Tokens[restoredGs.Board[3]].OfType<GatewayToken>().Single().ShouldNotBeSameAs( own );
		target.GatewayToken.ShouldBeSameAs( own );
	}

	/// <summary> Two gateways can start on the same land: Finder's own is the one that goes where it went. </summary>
	[Fact]
	public void RoundTrips_FinderOfPathsUnseen_GatewaySharingItsStartWithAnother() {
		var gs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		gs.Initialize();
		var ctx = CtxFor( gs );
		var original = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)gs.Spirit;

		Space from = gs.Tokens[gs.Board[2]];
		_ = new GatewayToken( original.Presence.Token, from, gs.Tokens[gs.Board[3]] );
		original.GatewayToken = new GatewayToken( original.Presence.Token, from, gs.Tokens[gs.Board[4]] );

		JsonObject tokensJson = gs.Tokens.ToJson( ctx );
		JsonObject spiritJson = original.ToJson( ctx );

		var restoredGs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		restoredGs.Initialize();
		var restoredCtx = CtxFor( restoredGs );
		Tokens_ForIsland.FromJson( restoredGs.Tokens, tokensJson, restoredCtx );
		var target = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)restoredGs.Spirit;
		target.RestoreFromJson( spiritJson, restoredCtx );

		restoredGs.Tokens[restoredGs.Board[2]].OfType<GatewayToken>().Count().ShouldBe( 2 );
		target.GatewayToken.ShouldBeSameAs( restoredGs.Tokens[restoredGs.Board[4]].OfType<GatewayToken>().Single() );
	}

	/// <summary> A gateway removes itself from the board when presence at an end leaves, but the spirit still references it.
	/// That stale reference must not be saved (there is nothing to resolve it to on restore). </summary>
	[Fact]
	public void RoundTrips_FinderOfPathsUnseen_RemovedGatewayTokenIsSavedAsNone() {
		var gs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		gs.Initialize();
		var ctx = CtxFor( gs );
		var original = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)gs.Spirit;

		Space from = gs.Tokens[gs.Board[2]];
		Space to = gs.Tokens[gs.Board[4]];
		original.GatewayToken = new GatewayToken( original.Presence.Token, from, to );
		original.GatewayToken.RemoveSelf(); // the spirit still references it, but it is off the board

		JsonObject tokensJson = gs.Tokens.ToJson( ctx );
		JsonObject spiritJson = original.ToJson( ctx );

		var restoredGs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		restoredGs.Initialize();
		var restoredCtx = CtxFor( restoredGs );
		Tokens_ForIsland.FromJson( restoredGs.Tokens, tokensJson, restoredCtx );
		var target = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)restoredGs.Spirit;
		target.RestoreFromJson( spiritJson, restoredCtx );

		target.GatewayToken.ShouldBeNull();
	}

	/// <summary> Found by the self-play runner (Finder #151): a gateway with an end on a woven land, after the land was unwoven.
	/// That end no longer exists, so the gateway links nothing and is saved as none (saving used to throw). </summary>
	[Fact]
	public async Task FinderOfPathsUnseen_GatewayOnAnUnwovenLand_IsSavedAsNone() {
		var gs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		gs.Initialize();
		var finder = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)gs.Spirit;
		gs.Tokens[gs.Board[3]].Given_ClearAll();
		gs.Tokens[gs.Board[4]].Given_ClearAll();
		await SpiritIsland.JaggedEarth.WeaveTogetherTheFabricOfPlace.ActAsync( finder.Target( gs.Board[3] ) ).AwaitUser( user => {
			user.NextDecision.HasPrompt( "Join A3 to" ).Choose( "A4" );
		} );
		Space woven = gs.Spaces_Unfiltered.Single( s => s.Label == "A3:A4" );
		finder.GatewayToken = new GatewayToken( finder.Presence.Token, woven, gs.Tokens[gs.Board[1]] );
		await gs.TriggerTimePasses(); // unweaves A3:A4

		var ctx = CtxFor( gs );
		JsonObject spiritJson = finder.ToJson( ctx );

		var restoredGs = new SoloGameState( new SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen(), Boards.A );
		restoredGs.Initialize();
		var target = (SpiritIsland.FeatherAndFlame.FinderOfPathsUnseen)restoredGs.Spirit;
		target.RestoreFromJson( spiritJson, CtxFor( restoredGs ) );
		target.GatewayToken.ShouldBeNull();
	}

	[Fact]
	public void RoundTrips_FracturedDaysSplitTheSky_RandomizerPositionTimeAndDecks() {
		var gs = new SoloGameState( new SpiritIsland.JaggedEarth.FracturedDaysSplitTheSky() );
		gs.InitMinorDeck();
		gs.InitMajorDeck();
		gs.Initialize();
		var ctx = CtxFor( gs );
		var original = (SpiritIsland.JaggedEarth.FracturedDaysSplitTheSky)gs.Spirit;

		original.OneOrTwo(); // advance the randomizer's replay position past its initial 0
		original.OneOrTwo();

		JsonObject json = original.ToJson( ctx );

		var restoredGs = new SoloGameState( new SpiritIsland.JaggedEarth.FracturedDaysSplitTheSky() );
		restoredGs.InitMinorDeck();
		restoredGs.InitMajorDeck();
		restoredGs.Initialize();
		var restoredCtx = CtxFor( restoredGs );
		var target = (SpiritIsland.JaggedEarth.FracturedDaysSplitTheSky)restoredGs.Spirit;
		target.RestoreFromJson( json, restoredCtx );

		// Same seed (same ShuffleNumber=0 for both) + same replay position => identical next roll.
		target.OneOrTwo().ShouldBe( original.OneOrTwo() );
		target.DtnwMinor.Select( c => c.Title ).ShouldBe( original.DtnwMinor.Select( c => c.Title ) );
		target.DtnwMajor.Select( c => c.Title ).ShouldBe( original.DtnwMajor.Select( c => c.Title ) );
		target.Time.ShouldBe( original.Time );
	}

	/// <summary> InnatePowers/SpecialRules/GrowthTrack are simulated directly through public surface
	/// (matching what a real HealingCard.Claim() would produce) rather than via the internal HealingCard
	/// types themselves, which aren't visible outside SpiritIsland.NatureIncarnate. </summary>
	[Fact]
	public void RoundTrips_WoundedWatersBleeding_HealingStateAndClaimedCards() {
		var ctx = CtxFor( new SoloGameState() );

		var original = new SpiritIsland.NatureIncarnate.WoundedWatersBleeding();
		original.HealingMarkers[Element.Water] = 3;
		original.HealingMarkers[Element.Animal] = 1;
		original.AddSpecialRule( new SpecialRule( "Roiling Waters", "test" ) ); // simulates that card being claimed
		original.InnatePowers[1] = InnatePower.For( typeof( SpiritIsland.NatureIncarnate.CallToAFastnessOfRenewal ) ); // simulates Waters Renew claimed

		JsonObject json = original.ToJson( ctx );

		var target = new SpiritIsland.NatureIncarnate.WoundedWatersBleeding();
		target.GrowthTrack.Groups.Length.ShouldBe( 2 ); // sanity - fresh construction starts at 2
		target.RestoreFromJson( json, ctx );

		target.HealingMarkers[Element.Water].ShouldBe( 3 );
		target.HealingMarkers[Element.Animal].ShouldBe( 1 );
		target.SpecialRules.ShouldContain( r => r.Title == "Roiling Waters" );
		target.InnatePowers[1].Title.ShouldBe( SpiritIsland.NatureIncarnate.CallToAFastnessOfRenewal.Name );
		target.GrowthTrack.Groups.Length.ShouldBe( 3 ); // inferred from "any card claimed", not separately serialized
	}

	[Fact]
	public void Restoring_WoundedWatersBleeding_TakesAwayAHealingCardClaimedSince() {
		var ctx = CtxFor( new SoloGameState() );
		var unclaimed = new SpiritIsland.NatureIncarnate.WoundedWatersBleeding();
		JsonObject json = unclaimed.ToJson( ctx );

		// a spirit that has claimed Serene Waters and Waters Renew, and grown its third Growth option, since the save was made
		var target = new SpiritIsland.NatureIncarnate.WoundedWatersBleeding();
		target.AddSpecialRule( new SpecialRule( "Serene Waters", "test" ) );
		target.InnatePowers[1] = InnatePower.For( typeof( SpiritIsland.NatureIncarnate.CallToAFastnessOfRenewal ) );
		target.GrowthTrack = new( [.. target.GrowthTrack.Groups, new GrowthGroup( new GainEnergy( 1 ) )] );

		target.RestoreFromJson( json, ctx );

		target.SpecialRules.ShouldNotContain( r => r.Title == "Serene Waters" );
		target.HealingCardClaimed.ShouldBeFalse();
		target.InnatePowers[1].Title.ShouldBe( unclaimed.InnatePowers[1].Title );
		target.GrowthTrack.Groups.Length.ShouldBe( 2 );
	}

	[Fact]
	public void RoundTrips_WoundedWatersBleeding_WithItsThirdGrowthOptionUsed() {
		// (the third option only exists once a healing card is claimed: the save must be loaded onto a spirit that has it before its "used" mark)
		var ctx = CtxFor( new SoloGameState() );
		var original = new SpiritIsland.NatureIncarnate.WoundedWatersBleeding();
		original.AddSpecialRule( new SpecialRule( "Roiling Waters", "test" ) ); // a healing card claimed
		original.GrowthTrack = new( [.. original.GrowthTrack.Groups, new GrowthGroup( new GainEnergy( 3 ) )] );
		original.GrowthTrack.Groups[2].Used = true;
		JsonObject json = original.ToJson( ctx );

		var target = new SpiritIsland.NatureIncarnate.WoundedWatersBleeding();
		target.RestoreFromJson( json, ctx );

		target.GrowthTrack.Groups.Length.ShouldBe( 3 );
		target.GrowthTrack.Groups[2].Used.ShouldBeTrue();
		target.GrowthTrack.Groups[0].Used.ShouldBeFalse();
	}

	[Fact]
	public void RoundTrips_WoundedWatersBleeding_StopHealingRemovesSeekingPathRule() {
		var ctx = CtxFor( new SoloGameState() );

		var original = new SpiritIsland.NatureIncarnate.WoundedWatersBleeding();
		original.StopHealing();

		JsonObject json = original.ToJson( ctx );

		var target = new SpiritIsland.NatureIncarnate.WoundedWatersBleeding();
		target.SpecialRules.ShouldContain( r => r.Title == "Seeking a Path Towards Healing" ); // sanity - fresh construction has it
		target.RestoreFromJson( json, ctx );

		target.SpecialRules.ShouldNotContain( r => r.Title == "Seeking a Path Towards Healing" );
	}

}
