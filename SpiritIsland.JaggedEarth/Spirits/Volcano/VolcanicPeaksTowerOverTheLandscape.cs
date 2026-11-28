namespace SpiritIsland.JaggedEarth;

public class VolcanicPeaksTowerOverTheLandscape( Spirit _self ) : DefaultRangeCalculator {

	public const string Name = "Volcanic Peaks Tower Over the Landscape";
	static public SpecialRule Rule => new SpecialRule( Name, "Your Power Cards gain +1 range if you have 3 or more presence in the origin land." );

	public override TargetRoutes GetTargetingRoute(Space source, TargetCriteria tc) {
		if( tc is not InnateTargetCriteria && 3 <= _self.Presence.CountOn(source) )
			tc = tc.ExtendRange(1);
		return base.GetTargetingRoute(source, tc);
	}

	#region Json

	// (without its own tag it would be saved as the default calculator, and a load would take the spirit's +1 range away)
	public override JsonArray ToJson( ISerializationContext ctx ) => new JsonArray( Tag, ctx.IndexOf( _self ) );

	const string Tag = "VolcanicPeaksTowerOverTheLandscape";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> RangeCalcRegistry.Register( Tag, ( json, ctx ) => new VolcanicPeaksTowerOverTheLandscape( ctx.SpiritAt( json[1]!.GetValue<int>() ) ) );

	#endregion Json

	// This class could be used on All Innates to identify them as innates.
	public class InnateTargetCriteria( int range, Spirit spirit, params string[] filters ) 
		: TargetCriteria( range, spirit, filters ) 
	{}

}