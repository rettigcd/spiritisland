namespace SpiritIsland.BranchAndClaw;

public class GuardianSerpents {

	[MinorCard( "Guardian Serpents", 1, Element.Sun, Element.Moon, Element.Earth, Element.Animal ),Fast,AnySpirit]
	[Instructions( "Add 1 Beasts in one of target Spirit's lands. If target Spirit has a SacredSite in that land: Defend 4 there." ), Artist( Artists.MoroRogers )]
	static public async Task ActAsync( TargetSpiritCtx ctx ) {

		// Add 1 beast in one of target spirits lands
		Space? space = await ctx.Other.SelectAlways("Select land to add beast (+defend 4 for SS)", ctx.Other.Presence.Lands);
		if( space is null ) return; // target Spirit has no lands (e.g. its only one is in Absolute Stasis)
		await space.Beasts.AddAsync(1);

		// if target spirit has a SS in that land, defend 4 there
		if( ctx.Other.Presence.IsSacredSite(space) )
			ctx.Self.Target(space).Defend(4);
	}

}