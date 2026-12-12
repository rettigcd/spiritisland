namespace SpiritIsland.JaggedEarth;

// UI - draw more than 2 innates 

public class StarlightSeeksItsForm : Spirit {

	#region Presence Track Slot Generators

	static readonly IconDescriptor Plus1Coin = new IconDescriptor {
		BackgroundImg = Img.Coin,
		Text = "+1"
	};

	static Track Track_Gain1Energy => new Track( "Gain 1 Energy" ) {
		Icon = new IconDescriptor { Super = Plus1Coin },
		OnRevealAsync = (_,spirit) => {
			spirit.Energy++;
			return Task.CompletedTask;
		}
	};

	const string PickElementName = "Pick element";
	static Track Track_PickElement { 
		get {
			return new Track( PickElementName ) {
				Icon = new IconDescriptor {
					BackgroundImg = Img.Coin,
					ContentImg = Img.Starlight_AssignElement
				},
				OnRevealAsync = async (track,spirit) => {
					Element el = await spirit.SelectElementEx( "Select permanent element for this slot.", ElementList.AllElements );
					track.Elements = [ el ];
					spirit.Elements[el]++;
					track.Icon!.ContentImg = el.GetTokenImg();
				}
			};
		}
	}

	// New instances per spirit (properties, not static fields): revealing a slot changes it (e.g. NewGrowth3 gets an element),
	// and a shared instance carried one game's element into every other Starlight in the process. Found by the self-play runner.
	static Track NewGrowth1 => new Track( "so1" ) {  
		Icon = new IconDescriptor { BackgroundImg = Img.Starlight_GrowthOption1 },
		OnRevealAsync = async (track,spirit) => {
			await new PickNewGrowthOption(
				new GrowthGroup( new ReclaimHalf() ),
				new GrowthGroup( new GainPowerCard(), new MovePresence( 1 ) )
			).ActivateAsync( spirit );
		}
	};
	static Track NewGrowth2 => new Track( "so2" ) {  
		Icon = new IconDescriptor { BackgroundImg = Img.Starlight_GrowthOption2 },
		OnRevealAsync = async (track,spirit) => {
			await new PickNewGrowthOption(
				new GrowthGroup( new GainEnergy( 3 ) ),
				new GrowthGroup( new PlayExtraCardThisTurn( 1 ), new MovePresence( 2 ) )
			).ActivateAsync( spirit );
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
			await AssignNewElementToTrack( spirit, track );
			await new PickNewGrowthOption(
				new GrowthGroup( new ReclaimAll() ),
				new GrowthGroup( new GainPowerCard(), new GainEnergy( 1 ) )
			).ActivateAsync( spirit );
		}
	};
	static Track NewGrowth4 => new Track( "so4" ) {  
		Icon = new IconDescriptor { 
			BigSub = new IconDescriptor{ BackgroundImg = Img.Starlight_GrowthOption4 },
			Super = Plus1Coin,
		},
		OnRevealAsync = async (track,spirit) => {
			spirit.Energy++;
			await new PickNewGrowthOption(
				new GrowthGroup( new ApplyDamage() ),
				new GrowthGroup( new PlayExtraCardThisTurn( 1 ), new MakePowerFast() )
			).ActivateAsync( spirit );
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
				new PresenceTrack( Track.Energy1, Track.Energy2, Track_PickElement, Track.Energy4),
				new PresenceTrack( 0, NewGrowth1 ),
				new PresenceTrack( 0, Track_Gain1Energy, NewGrowth3 )
			),
			new CompoundPresenceTrack(
				new PresenceTrack( Track.Card2, Track_PickElement, Track_PickElement, Track.Card3 ),
				new PresenceTrack( 0, NewGrowth2 ),
				new PresenceTrack( 0, Track_Gain1Energy, NewGrowth4 )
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
	}

	static async Task AssignNewElementToTrack( Spirit self, Track track ) {
		var el = await self.SelectElementEx( "Select permanent element for this slot.", ElementList.AllElements );
		track.Elements = [ el ];
		self.Elements[el]++;
		track.Icon!.ContentImg = el.GetTokenImg();
	}

	protected override void InitializeInternal( Board board, GameState gameState ) {
		// Put presence in land with blight
		board.Spaces.ScopeTokens().First(s => s.Blight.Any).Setup(Presence.Token, 1);
	}

}
