namespace SpiritIsland.JaggedEarth;

class ApplyDamage : SpiritAction {

	public ApplyDamage():base( "Apply Damage" ) { }

	public override async Task ActAsync( Spirit self ) {
		Space? space = await self.SelectAlways("Select land to apply 2 Damage.", self.Presence.Lands);
		if( space is null ) return; // no lands (e.g. the only one is in Absolute Stasis)
		await self.Target(space).DamageInvaders(2);
	}

}
