namespace SpiritIsland.JaggedEarth;

public class CallToGuard{ 
	const string Name = "Call to Guard";

	[MinorCard(Name,0,Element.Sun,Element.Air,Element.Earth), Fast, FromPresence(1)]
	[Instructions( "Gather up to 1 Dahan. Then, if Dahan are present, either: Defend 1 per Dahan. -or- After Invaders are added or moved to target land, 1 Damage to each added or moved Invader." ), Artist( Artists.KatGuevara )]
	static public async Task ActAsync( TargetSpaceCtx ctx ){
		// Gather up to 1 Dahan.
		await ctx.GatherUpToNDahan( 1 );

		// Then, if Dahan are present, either:
		if(ctx.Dahan.Any)
			await ctx.SelectActionOption( 
				Cmd.Defend1PerDahan, 
				DamageAddedOrMovedInvaders
			);
	}

	static SpaceAction DamageAddedOrMovedInvaders => new SpaceAction(
		"After Invaders are added or moved to target land, 1 Damage to each added or moved Invader"
		, (ctx) => ctx.Space.Adjust( new DamageNewInvaders(), 1 )
	);

	public class DamageNewInvaders : BaseModEntity, IHandleTokenAdded, IEndWhenTimePasses, ISerializableSpaceEntity {
		// Only Invaders (Blight, Dahan, Beasts... added here are not damaged), and each one that arrived.
		public async Task HandleTokenAddedAsync( Space to, ITokenAddedArgs args ) {
			if( !args.Added.HasTag( TokenCategory.Invader ) ) return;
			if( args.Reason == AddReason.AsReplacement ) return; // already here: e.g. an Invader losing Strife mid-Ravage (as Keep Watch for New Incursions)
			HumanToken added = args.Added.AsHuman();
			for( int i = 0; i < args.Count && 0 < to[added]; ++i )
				await to.Invaders.ApplyDamageTo1( 1, added );
		}

		JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

		const string Tag = "DamageNewInvaders";

		[ModuleInitializer]
		internal static void RegisterSerialization()
			=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => new DamageNewInvaders() );
	}
}