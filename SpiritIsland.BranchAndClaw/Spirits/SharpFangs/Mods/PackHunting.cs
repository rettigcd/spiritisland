namespace SpiritIsland.BranchAndClaw;

public class PackHunting : DefaultRangeCalculator {
	public const string Name = "Pack Hunting";
	const string Description = "Your Powers get +1 Range for targeting lands with Beasts.";
	static public SpecialRule Rule => new SpecialRule(Name, Description);

	// (not a temporary override: there is no Previous, so this uses the standard range rules as its base)
	public override TargetRoutes GetTargetingRoute(Space source, TargetCriteria tc) {
		TargetRoutes routes = base.GetTargetingRoute(source, tc);
		routes.AddRoutes(
			base.GetTargetingRoute(source, tc.ExtendRange(1))._routes
				.Where(x => x.target.Beasts.Any)
		);
		return routes;
	}

	#region Json

	// (without its own tag it would be saved as the default calculator, and a load would take the +1 range to Beasts away)
	public override JsonArray ToJson( ISerializationContext ctx ) => new JsonArray( Tag );

	const string Tag = "PackHunting";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> RangeCalcRegistry.Register( Tag, ( json, ctx ) => new PackHunting() );

	#endregion Json

}
