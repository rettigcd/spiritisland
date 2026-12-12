namespace SpiritIsland.JaggedEarth;

public class MeltEarthIntoQuicksand {
	const string Name = "Melt Earth Into Quicksand";

	[MajorCard(Name,4,Element.Moon,Element.Water,Element.Earth), Fast, FromPresence(1, [Filter.Sands, Filter.Wetland] )]
	[Instructions( "1 Fear. 2 Damage. Isolate target land. After Invaders / Dahan are Moved into target land, Destroy them.  -If you have- 2 Moon, 4 Water, 2 Earth: +4 Damage. Add 1 Badlands. Add 1 Wilds." ), Artist( Artists.LucasDurham )]
	public static async Task ActAsync(TargetSpaceCtx ctx ) {
		// 1 fear.
		await ctx.AddFear(1);

		// 2 damamge.
		await ctx.DamageInvaders(2);

		// Isolate target land.
		ctx.Isolate();

		// After invaders / dahan are Moved into target land, Destroy them.
		ctx.Space.Adjust( new Quicksand(), 1 );

		// if you have 2 moon, 4 water, 2 earth:
		if( await ctx.YouHave("2 moon,4 water,2 earth" )) {
			// +4 damamge,
			await ctx.DamageInvaders(4);
			// Add 1 badland.
			await ctx.Badlands.AddAsync(1);
			// Add 1 wilds
			await ctx.Wilds.AddAsync(1);

		}

	}

	public class Quicksand : BaseModEntity, IHandleTokenAdded, IEndWhenTimePasses, ISerializableSpaceEntity {
		public async Task HandleTokenAddedAsync( Space to, ITokenAddedArgs args ) {
			if( args.Reason != AddReason.MovedTo ) return; // "Moved into": not built, explored or added
			if( args.Added is not HumanToken added || !added.HasAny(TokenCategory.Invader,TokenCategory.Dahan) ) return;

			// What arrived may already have changed (e.g. Hearth fortifies arriving Dahan): destroy as many of its class.
			int remaining = args.Count;
			foreach( HumanToken token in to.HumanOfTag( added.HumanClass ).OrderByDescending( t => t == added ).ThenByDescending( t => t.FullHealth ) ) {
				int count = Math.Min( remaining, to[token] );
				if( count <= 0 ) continue;
				await to.Destroy( token, count );
				remaining -= count;
				if( remaining == 0 ) break;
			}
		}

		JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

		const string Tag = "Quicksand";

		[ModuleInitializer]
		internal static void RegisterSerialization()
			=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => new Quicksand() );
	}
}