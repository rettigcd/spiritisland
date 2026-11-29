namespace SpiritIsland.NatureIncarnate;

public class WoundedWatersBleeding : Spirit, IHaveSecondaryElements {

	public const string Name = "Wounded Waters Bleeding";

	public override string SpiritName => Name;

	#region Special Rules
	static readonly SpecialRule SeekingPath_Rule = new SpecialRule( "Seeking a Path Towards Healing", "After playing cards: (a) Claim a Healing Marker matching whichever water/animal you have more of. (b) Claim a Healing card if you meet requirments, (c) destroy 1 presence or forget a power card." );
	public void AddSpecialRule(SpecialRule rule ) { SpecialRules = [..SpecialRules,rule]; }
	#endregion

	#region constructor / initilization

	public WoundedWatersBleeding() : base(
		spirit => new WoundedPresence(spirit)
		,new GrowthTrack(
			new GrowthGroup( new ReclaimAll(), new GainPowerCard(), new GainEnergy( 1 ) ),
			new GrowthGroup( new GainPowerCard(), new PlacePresence( 2 ) )
		)
		, PowerCard.ForDecorated(BoonOfCorruptedBlood.ActAsync)    // fast
		, PowerCard.ForDecorated(DrawToTheWatersEdge.ActAsync)     // fast
		, PowerCard.ForDecorated(BloodWaterAndBloodlust.ActAsync)  // slow
		, PowerCard.ForDecorated(WrackWithPainAndGrief.ActAsync)   // slow
	) {

		InnatePowers = [
			InnatePower.For(typeof(SwirlAndSpill)),
			InnatePower.For(typeof(SanguinaryTaint))
		];
		SpecialRules = [SeekingPath_Rule];
		_startingInnates = [.. InnatePowers];
	}

	/// <summary> The innate powers the spirit starts with (the very instances, so a used one is still found after a restore). </summary>
	readonly InnatePower[] _startingInnates;

	protected override void InitializeInternal( Board board, GameState gameState ) {
		// put 2 presence in a land with blight.
		Space blight = board.Spaces.ScopeTokens().First(t=>t.Blight.Any);
		blight.Init(Presence.Token,2);
		// put 2 presence and 1 blight in the highest numbered land with a town setup symbol
		Space town = board.Spaces.ScopeTokens().Last( t => t.HasAny(Human.Town) ); // not exactly correct. Should looks at sumbols, not actual towns
		town.Init( Presence.Token, 2 );
		town.Setup(Token.Blight,1);

		// start with 4 energy
		Energy = 4;
	}

	#endregion

	#region Seeking a Path Towards Healing

	protected override async Task SelectAndPlayCardsFromHand_Inner( int numberToPlay ) {
		await base.SelectAndPlayCardsFromHand_Inner( numberToPlay );
		await SeekAPathTowardsHealing();
	}

	public void StopHealing() { 
		_seekHealing = false;
		SpecialRules = SpecialRules.Where(x=>x!= SeekingPath_Rule).ToArray();
	}
	bool _seekHealing = true;

	async Task SeekAPathTowardsHealing() {
		if(!_seekHealing) return;
		await ClaimAHealingMarker();
		await ClaimAHealingCard();
		if(!_seekHealing) return;
		await DestroyPresenceOrForgetCard();
	}

	async Task ClaimAHealingMarker() {

		// !!! Instead of Asking separately, ask TOGETHER and let them pick (or not pick), Then just use .Get() without asking.
		int water = Elements[Element.Water];
		int animal = Elements[Element.Animal];
		if(animal == water - 1) // if animal is 1 behind
			animal = await Elements.CommitToCount(Element.Animal); // ask if they want to make it a tie
		else if( water == animal - 1 )
			water = await Elements.CommitToCount(Element.Water);

		var elementToSelect = water < animal ? Element.Animal
			: animal < water ? Element.Water
			: await this.SelectElementEx("Claim Healing Marker", new Element[] { Element.Water, Element.Animal} );
		HealingMarkers[elementToSelect]++;
	}

	async Task ClaimAHealingCard() {
		var options = HealingCards.Where(card=>card.MeetsRequirement(this) && !card.IsClaimed(this)).ToArray();
		if(options.Length == 0) return;
		var card = await Select(new A.TypedDecision<IHealingCard>("Claim Healing Card?", options, Present.Done));
		if(card == null) return;

		card.Claim(this);
		if(GrowthTrack.Groups.Length == 2) {
			GrowthTrack = new( [.. GrowthTrack.Groups, ThirdGrowthGroup] );
			ActionScope.Current.Log(new Log.LayoutChanged($"Third growth added to {Name}"));
		}

	}

	/// <summary> Factored out of ClaimAHealingCard so RestoreCustomStateFromJson can rebuild the exact
	/// same group without duplicating its definition. </summary>
	static GrowthGroup ThirdGrowthGroup => new(
		new PlacePresence(3),
		new GainEnergy(3),
		new AddDestroyedPresence( 1 )
	);

	async Task DestroyPresenceOrForgetCard() {
		await Cmd.Pick1(
			Cmd.DestroyPresence(),
			Cmd.ForgetPowerCard
		).ActAsync(this);
	}

	readonly IHealingCard[] HealingCards = [
		new RoilingWaters(),
		new SereneWaters(),
		new WatersRenew(),
		new WatersTasteOfRuin()
	];

	CountDictionary<Element> IHaveSecondaryElements.SecondaryElements => HealingMarkers;
	public CountDictionary<Element> HealingMarkers = [];
	public bool HealingCardClaimed => HealingCards.Any(c=>c.IsClaimed(this));

	#endregion Seeking a Path Towards Healing

	#region Memento

	protected override object? CustomMementoValue {
		get => new SavedCustomProps( this );
		set => ((SavedCustomProps?)value)!.Restore( this );
	}

	class SavedCustomProps( WoundedWatersBleeding spirit ) {
		public void Restore( WoundedWatersBleeding spirit ) {
			spirit.HealingMarkers[Element.Water] = _healingWatersMarkers;
			spirit.HealingMarkers[Element.Animal] = _healingAnimalMarkers;
			spirit.InnatePowers = _innates;
			spirit.SpecialRules = _rules;
			spirit._seekHealing = _seekHealing;
		}
		readonly int _healingWatersMarkers = spirit.HealingMarkers[Element.Water];
		readonly int _healingAnimalMarkers = spirit.HealingMarkers[Element.Animal];
		readonly InnatePower[] _innates = (InnatePower[])spirit.InnatePowers.Clone();
		readonly SpecialRule[] _rules = spirit.SpecialRules;
		readonly bool _seekHealing = spirit._seekHealing;
	}

	/// <summary>
	/// [ healingWaterMarkers, healingAnimalMarkers, seekHealing, claimedCardNames ]. InnatePowers/
	/// SpecialRules/GrowthTrack aren't serialized directly - each healing card's Claim() effect on them
	/// is small, fixed, and fully determined by *which cards are claimed* (RoilingWaters/SereneWaters
	/// each add one known SpecialRule; WatersRenew/WatersTasteOfRuin each replace one known InnatePower;
	/// any claim at all grows GrowthTrack from 2 to 3 groups), so restoring just replays those specific
	/// state changes - not the full Claim() (which also adds an island Mod that Tokens_ForIsland.FromJson
	/// already restores separately; replaying Claim() would double it).
	/// </summary>
	protected override JsonNode? CustomStateToJson( ISerializationContext ctx ) => new JsonArray(
		HealingMarkers[Element.Water], HealingMarkers[Element.Animal], _seekHealing,
		new JsonArray( HealingCards.Where( c => c.IsClaimed( this ) ).Select( c => (JsonNode)c.Text ).ToArray() )
	);

	protected override void RestoreCustomStateFromJson( JsonNode? json, ISerializationContext ctx ) {
		// Start from the spirit as it begins: restoring onto a game that has claimed a healing card since (a rewind, or looking at an action and
		// undoing it) must not leave that card claimed. What the saved game has claimed is put back below.
		InnatePowers = [.. _startingInnates];
		SpecialRules = [SeekingPath_Rule];
		if(GrowthTrack.Groups.Length == 3)
			GrowthTrack = new( [.. GrowthTrack.Groups.Take( 2 )] );

		var array = (JsonArray)json!;
		HealingMarkers[Element.Water] = array[0]!.GetValue<int>();
		HealingMarkers[Element.Animal] = array[1]!.GetValue<int>();
		_seekHealing = array[2]!.GetValue<bool>();
		if(!_seekHealing)
			SpecialRules = SpecialRules.Where( x => x != SeekingPath_Rule ).ToArray();

		var claimedNames = ( (JsonArray)array[3]! ).Select( n => n!.GetValue<string>() ).ToHashSet();
		if(claimedNames.Count == 0) return;

		// Replay just the state-change half of each claimed card's Claim() - not the whole thing, which
		// also adds an island Mod that Tokens_ForIsland.FromJson already restores separately.
		foreach(IHealingCard card in HealingCards.Where( c => claimedNames.Contains( c.Text ) )) {
			switch(card) {
				case RoilingWaters: AddSpecialRule( RoilingWaters.Rule ); break;
				case SereneWaters: AddSpecialRule( SereneWaters.Rule ); break;
				case WatersRenew: InnatePowers[1] = InnatePower.For( typeof( CallToAFastnessOfRenewal ) ); break;
				case WatersTasteOfRuin: InnatePowers[0] = InnatePower.For( typeof( AfflictWithBloodThirst ) ); break;
			}
		}

		if(GrowthTrack.Groups.Length == 2)
			GrowthTrack = new( [.. GrowthTrack.Groups, ThirdGrowthGroup] );
	}

	#endregion Memento

}