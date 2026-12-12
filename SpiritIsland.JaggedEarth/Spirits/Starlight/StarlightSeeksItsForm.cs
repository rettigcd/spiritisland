namespace SpiritIsland.JaggedEarth;

// UI - draw more than 2 innates 

public class StarlightSeeksItsForm : Spirit {

	#region Presence Track Slot Generators

	static readonly IconDescriptor Plus1Coin = new IconDescriptor {
		BackgroundImg = Img.Coin,
		Text = "+1"
	};

	// Both tracks have "Gain 1 Energy" and "Pick element" slots, and both can be offered at once: their names say which
	// track, because picks are matched by option text (the same text twice took the wrong slot after a restore).
	const string EnergyTrack = " (energy track)", CardTrack = " (card track)";

	static Track Track_Gain1Energy( string track ) => new Track( "Gain 1 Energy" + track ) {
		Icon = new IconDescriptor { Super = Plus1Coin },
		OnRevealAsync = (_,spirit) => {
			spirit.Energy++;
			return Task.CompletedTask;
		}
	};

	const string PickElementName = "Pick element";
	static Track Track_PickElement( string track ) => new Track( PickElementName + track ) {
		Icon = new IconDescriptor {
			BackgroundImg = Img.Coin,
			ContentImg = Img.Starlight_AssignElement
		},
		OnRevealAsync = AssignNewElementToTrack
	};

	// New instances per spirit (properties, not static fields): revealing a slot changes it (e.g. NewGrowth3 gets an element),
	// and a shared instance carried one game's element into every other Starlight in the process. Found by the self-play runner.
	static Track NewGrowth1 => new Track( "so1" ) {  
		Icon = new IconDescriptor { BackgroundImg = Img.Starlight_GrowthOption1 },
		OnRevealAsync = async (track,spirit) => {
			await PickNewGrowthAsync( spirit, "so1" );
		}
	};
	static Track NewGrowth2 => new Track( "so2" ) {  
		Icon = new IconDescriptor { BackgroundImg = Img.Starlight_GrowthOption2 },
		OnRevealAsync = async (track,spirit) => {
			await PickNewGrowthAsync( spirit, "so2" );
		}
	};
	static Track NewGrowth3 => new Track( "so3" ) {
		Icon = new IconDescriptor {
			ContentImg = Img.Starlight_AssignElement,
			Super = Plus1Coin,
			BigSub = new IconDescriptor { BackgroundImg = Img.Starlight_GrowthOption3 },
		},
		OnRevealAsync = async (track,spirit) => {
			spirit.Energy++;
			await AssignNewElementToTrack( track, spirit );
			await PickNewGrowthAsync( spirit, "so3" );
		}
	};
	static Track NewGrowth4 => new Track( "so4" ) {  
		Icon = new IconDescriptor { 
			BigSub = new IconDescriptor{ BackgroundImg = Img.Starlight_GrowthOption4 },
			Super = Plus1Coin,
		},
		OnRevealAsync = async (track,spirit) => {
			spirit.Energy++;
			await PickNewGrowthAsync( spirit, "so4" );
		}
	};

	#endregion

	public const string Name = "Starlight Seeks Its Form";

	public override string SpiritName => Name;

	static readonly SpecialRule GrowthBegetsGrowth = new SpecialRule(
		"Growth Begets Growth",
		"4 of your presence tracks unlock growth options. Upon emptying such a track, pick one of tis two Growth choices to be immediately available.  The other stays unavailable for the rest of the game. After you add presence from a space marged +1, gain 1 Energy."
	);

	static readonly SpecialRule SlowlyCoalescingNature = new SpecialRule(
		"Slowly Coalescing Nature",
		"After revealing a snowflake, place 1 Element Marger of your choice on it.  That element is permanent and is constantly available."
	);

	public StarlightSeeksItsForm():base(
		spirit => new SpiritPresence( spirit,
			new CompoundPresenceTrack(
				new PresenceTrack( Track.Energy1, Track.Energy2, Track_PickElement( EnergyTrack ), Track.Energy4),
				new PresenceTrack( 0, NewGrowth1 ),
				new PresenceTrack( 0, Track_Gain1Energy( EnergyTrack ), NewGrowth3 )
			),
			new CompoundPresenceTrack(
				new PresenceTrack( Track.Card2, Track_PickElement( CardTrack ), Track_PickElement( CardTrack ), Track.Card3 ),
				new PresenceTrack( 0, NewGrowth2 ),
				new PresenceTrack( 0, Track_Gain1Energy( CardTrack ), NewGrowth4 )
			)
		)
		,new GrowthTrack( 3,
			new GrowthGroup( new ReclaimN() ),
			new GrowthGroup( new PlacePresence( 0 ) ),
			new GrowthGroup( new GainEnergy( 1 ) ),
			new GrowthGroup( new MovePresence( 3 ) )
		)
		,PowerCard.ForDecorated(BoonOfReimagining.ActAsync)
		,PowerCard.ForDecorated(GatherTheScatteredLightOfStars.ActAsync)
		,PowerCard.ForDecorated(PeaceOfTheNighttimeSky.ActAsync)
		,PowerCard.ForDecorated(ShapeTheSelfAnew.ActAsync)
	) {
		InnatePowers = [
			InnatePower.For(typeof(AirMovesEarthEndures)),
			InnatePower.For(typeof(FireBurnsWaterSoothes)),
			InnatePower.For(typeof(SiderealGuidance)),
			InnatePower.For(typeof(WoodSeeksGrowthHumansSeekFreedom)),
			InnatePower.For(typeof(StarsBlazeInTheDaytimeSky))
		];
		SpecialRules = [GrowthBegetsGrowth, SlowlyCoalescingNature];
		_builtGrowthGroups = GrowthTrack.PickGroups.Single().Groups.Length;
	}

	/// <summary> The two Growth choices a slot unlocks (Growth Begets Growth). </summary>
	static GrowthGroup[] NewGrowthOptions( string slot ) => slot switch {
		"so1" => [new GrowthGroup( new ReclaimHalf() ), new GrowthGroup( new GainPowerCard(), new MovePresence( 1 ) )],
		"so2" => [new GrowthGroup( new GainEnergy( 3 ) ), new GrowthGroup( new PlayExtraCardThisTurn( 1 ), new MovePresence( 2 ) )],
		"so3" => [new GrowthGroup( new ReclaimAll() ), new GrowthGroup( new GainPowerCard(), new GainEnergy( 1 ) )],
		"so4" => [new GrowthGroup( new ApplyDamage() ), new GrowthGroup( new PlayExtraCardThisTurn( 1 ), new MakePowerFast() )],
		_ => throw new ArgumentOutOfRangeException( nameof( slot ), slot ),
	};

	static async Task PickNewGrowthAsync( Spirit self, string slot ) {
		GrowthGroup[] options = NewGrowthOptions( slot );
		GrowthGroup option = await self.SelectAlways( "Select New Growth Option", options );
		self.GrowthTrack.PickGroups.Single().Add( option ); // only works with spirits with a single pick-group
		if( self is StarlightSeeksItsForm starlight ) starlight._pickedGrowth.Add( (slot, Array.IndexOf( options, option )) );
		ActionScope.Current.Log( new SpiritIsland.Log.LayoutChanged( $"Starlight adds Growth Option {option}" ) );
	}

	/// <summary> The Growth choices the slots have unlocked so far, in order: (slot, which of its two). </summary>
	readonly List<(string Slot, int Option)> _pickedGrowth = [];

	static async Task AssignNewElementToTrack( Track track, Spirit self ) {
		var el = await self.SelectElementEx( "Select permanent element for this slot.", ElementList.AllElements );
		track.Elements = [ el ];
		self.Elements[el]++;
		track.Icon!.ContentImg = el.GetTokenImg();
	}

	#region Json

	/// <summary>
	/// What revealing slots changed beyond the tracks themselves: the Growth choices unlocked (in order, as the growth
	/// track's saved "used" flags index them) and the element picked for each element slot. Rebuilding the spirit doesn't
	/// redo these, so without them a restored Starlight lost its new Growth and its permanent elements.
	/// </summary>
	protected override JsonNode? CustomStateToJson( ISerializationContext ctx ) => new JsonObject {
		["growth"] = new JsonArray( _pickedGrowth.Select( p => (JsonNode)new JsonArray( p.Slot, p.Option ) ).ToArray() ),
		["elements"] = new JsonArray( AllSlots.Select( ( t, i ) => (t, i) )
			.Where( x => IsElementSlot( x.t ) && x.t.Elements.Length == 1 )
			.Select( x => (JsonNode)new JsonArray( x.i, x.t.Elements[0].ToString() ) ).ToArray() ),
	};

	protected override void RestoreCustomStateFromJson( JsonNode? json, ISerializationContext ctx ) {
		if( json is not JsonObject state ) return;
		// (the save may be loaded onto a game that has unlocked more: start again from the spirit as built)
		GrowthTrack.PickGroups.Single().KeepFirst( _builtGrowthGroups );
		_pickedGrowth.Clear();
		foreach( Track slot in AllSlots.Where( IsElementSlot ) ) {
			slot.Elements = [];
			slot.Icon!.ContentImg = Img.Starlight_AssignElement;
		}
		foreach( JsonNode? n in (JsonArray)state["growth"]! ) {
			var pick = (JsonArray)n!;
			string slot = pick[0]!.GetValue<string>();
			int option = pick[1]!.GetValue<int>();
			GrowthTrack.PickGroups.Single().Add( NewGrowthOptions( slot )[option] );
			_pickedGrowth.Add( (slot, option) );
		}
		Track[] slots = AllSlots;
		foreach( JsonNode? n in (JsonArray)state["elements"]! ) {
			var pick = (JsonArray)n!;
			Track track = slots[pick[0]!.GetValue<int>()];
			Element el = Enum.Parse<Element>( pick[1]!.GetValue<string>() );
			track.Elements = [el];
			track.Icon!.ContentImg = el.GetTokenImg();
		}
	}

	Track[] AllSlots => [.. Presence.Energy.Slots, .. Presence.CardPlays.Slots];

	static bool IsElementSlot( Track t ) => t.Code.StartsWith( PickElementName ) || t.Code == "so3";

	/// <summary> How many Growth choices the spirit starts with, before any slot unlocks more. </summary>
	readonly int _builtGrowthGroups;

	#endregion

	protected override void InitializeInternal( Board board, GameState gameState ) {
		// Put presence in land with blight
		board.Spaces.ScopeTokens().First(s => s.Blight.Any).Setup(Presence.Token, 1);
	}

}
