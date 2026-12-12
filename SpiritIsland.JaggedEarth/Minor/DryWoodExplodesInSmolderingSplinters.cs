namespace SpiritIsland.JaggedEarth;

public class DryWoodExplodesInSmolderingSplinters {

	public const string Name = "Dry Wood Explodes in Smoldering Splinters";

	[MinorCard(DryWoodExplodesInSmolderingSplinters.Name,1,Element.Fire,Element.Air,Element.Plant),FastFor1Energy,FromPresence(0,Filter.NotWetland)]
	[Instructions( "You may spend 1 Energy to make this Power Fast. 2 Fear. 1 Damage." ), Artist( Artists.JorgeRamos )]
	static public async Task ActAsync( TargetSpaceCtx ctx ){
		// You may spend 1 Energy to make this Power Fast.
		// (Only when it was played: a card another power resolves on the spot, e.g. Let's See What Happens, isn't in play,
		// can't wait for Slow, and its speed doesn't matter.)
		PowerCard? played = ctx.Self.InPlay.FirstOrDefault( x => x.Title == DryWoodExplodesInSmolderingSplinters.Name );
		if( GameState.Current.Phase == Phase.Fast && played is not null ) {
			if(ctx.Self.Energy < 1
				|| ! await ctx.Self.UserSelectsFirstText($"Make '{DryWoodExplodesInSmolderingSplinters.Name}' fast?", "Yes, Pay 1 energy", "Nevermind, I'll wait" )
			) {
				ctx.Self.AddActionFactory(played);
				return;
			}
				
			--ctx.Self.Energy;
		}

		// 2 Fear.
		await ctx.AddFear(2);

		// 1 Damage
		await ctx.DamageInvaders(1);
	}

	[AttributeUsage(AttributeTargets.Method|AttributeTargets.Class)]
	public class FastFor1EnergyAttribute : SpeedAttribute, ISpeedBehavior {
		public FastFor1EnergyAttribute():base(Phase.Slow) {}
//		public Phase DisplaySpeed { get; }

		public override bool CouldBeActiveFor( Phase requestSpeed, Spirit spirit ) {
			return DisplaySpeed.IsOneOf( requestSpeed, Phase.FastOrSlow )
				|| 0 < spirit.Energy && requestSpeed == Phase.Fast;
		}

	}


}