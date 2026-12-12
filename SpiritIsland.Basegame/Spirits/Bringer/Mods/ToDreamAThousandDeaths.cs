namespace SpiritIsland.Basegame;


// When doing Damage, Track initial state + Damage
public class ToDreamAThousandDeaths(Spirit spirit) : BaseModEntity, IHandleInvaderDamaged, IModifyRemovingToken, ISerializableSpaceEntity {

	// Spirit-scoped (not static): Violence.ModSpirit overrides this on the Bringer instance being built,
	// and each Bringer's own DreamMod must hold its own override rather than a value shared process-wide.
	public int[] DreamFear = [0, 2, 5];

	public const string Name = "To Dream a Thousand Deaths";
	const string Description = "Your Powers never cause Damage, nor can they Destroy anything other than your own Presence. When your Powers would Destroy Invaders, instead generate 0/2/5 Fear and Pushes Explorers/Towns";
	static public SpecialRule Rule => new( Name, Description );

	// Track invader damage
	void IHandleInvaderDamaged.HandleDamage(HumanToken before, HumanToken after, Space space) {
		if( spirit.ActionIsMyPower ) {
			var dreamDamageLog = space.OfType<DreamingDamageLog>().FirstOrDefault();
			if( dreamDamageLog is null ) {
				dreamDamageLog = new DreamingDamageLog();
				space.Adjust(dreamDamageLog, 1);
				ActionScope.Current.AtEndOfThisAction(scope => { 
					dreamDamageLog.RollBackAll(space);
					space.Adjust(dreamDamageLog,0); 
				} ); 
			}
			dreamDamageLog.Record(before,after);
		}
	}

	// When an invader is destroyed, roll back the damage and push them instead.
	async Task IModifyRemovingToken.ModifyRemovingAsync(RemovingTokenArgs args) {
		if( args.Reason == RemoveReason.Destroyed && args.From is Space space && args.Token is HumanToken humanToDestroy
			&& spirit.ActionIsMyPower // "When your Powers would Destroy": not fear cards, Ravage, other spirits...
		) {

			// Verify that the things we are removing, are actually on the space, so that logic below is easier to verify/think about.
			int available = space[args.Token];
			if( available < args.Count )
				throw new InvalidOperationException($"Can't remove {args.Count} when there are only {available} of them.");

			var dreamDamageLog = space.OfType<DreamingDamageLog>().FirstOrDefault();

			// not from damage
			while( 0 < args.Count ) {

				if( dreamDamageLog is not null )
					humanToDestroy = dreamDamageLog.RollbackDamage(humanToDestroy, space);

				// Don't destroy
				--args.Count;

				// push it
				if(humanToDestroy.HasAny(Human.Explorer_Town))
					// Explorers Towns => Push
					await humanToDestroy.On(space).PushAsync(spirit);
				else {
					// City (or Dahan) => hide it and restore it at end of round so we can't destroy it twice.
					HumanToken hidden = humanToDestroy; // (this iteration's: the loop variable changes before the action ends)
					space.Adjust(hidden,-1); // remove it for now so it can't be selected again
					// Back undamaged if the damage had already killed it: a Dahan's damage isn't in the dream log, and a
					// destroyed piece can't be put on a space (found by the self-play runner).
					HumanToken restored = hidden.IsDestroyed ? hidden.AddDamage( -hidden.Damage ) : hidden;
					ActionScope.Current.AtEndOfThisAction(scope=>space.Adjust(restored,1)); // restore it at end of round.
					// !! this prevents actions doing other things to the city like adding strife to it, etc.
				}

				// fear
				int fear = humanToDestroy.HasTag(Human.City) ? DreamFear[2]
					: humanToDestroy.HasTag(Human.Town) ? DreamFear[1]
					: DreamFear[0];
				await space.AddFear(fear);
			}

		}
	}

	JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag, ctx.IndexOf( spirit ) );

	const string Tag = "ToDreamAThousandDeaths";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => {
			// Bringer already constructs and holds its own DreamMod (with DreamFear set correctly by
			// whatever replayed its aspect selection) - reuse that instance rather than building a second,
			// disconnected one whose DreamFear would silently revert to the un-aspected default.
			Bringer bringer = (Bringer)ctx.SpiritAt( (int)json[1]! );
			return bringer.DreamMod;
		} );
}


/// <summary>
/// Records damage on one particular space, then rolls it back at end of round.
/// </summary>
class DreamingDamageLog : BaseModEntity, IEndWhenTimePasses, ISerializableSpaceEntity {

	public void Record(HumanToken original,HumanToken damaged) {
		Transition? endingOn = _appliedDamage.FirstOrDefault(x=>x.damaged == original);
		if(endingOn is null)
			_appliedDamage.Add(new Transition { original = original, damaged = damaged });
		else
			endingOn.damaged = damaged;
	}

	public HumanToken RollbackDamage(HumanToken orig, Space space) {
		var transition = _appliedDamage.FirstOrDefault(x => x.damaged == orig);
		if( transition is not null ) {
			// remove rollback
			_appliedDamage.Remove(transition);
			transition.RollBack(space);
			orig = transition.original;
		}
		return orig;
	}

	public void RollBackAll(Space space) {
		foreach( var transition in _appliedDamage )
			if( 0 < space[transition.damaged] )
				transition.RollBack(space);
		_appliedDamage.Clear();
	}

	#region private

	class Transition {
		public required HumanToken original;
		public required HumanToken damaged;
		public void RollBack(Space space) {
			space.Adjust(damaged, -1);
			space.Adjust(original, 1);
		}
	}

	readonly List<Transition> _appliedDamage = [];

	#endregion

	JsonArray ISerializableSpaceEntity.ToJson( ISerializationContext ctx ) => new JsonArray( Tag, new JsonArray(
		_appliedDamage.Select( t => (JsonNode)new JsonArray( ctx.SerializeHumanToken( t.original ), ctx.SerializeHumanToken( t.damaged ) ) ).ToArray()
	) );

	const string Tag = "DreamingDamageLog";

	[ModuleInitializer]
	internal static void RegisterSerialization()
		=> SpaceEntitySerialization.Register( Tag, ( json, ctx ) => {
			var result = new DreamingDamageLog();
			foreach( JsonNode? entry in json[1]!.AsArray() ) {
				JsonArray pair = entry!.AsArray();
				result._appliedDamage.Add( new Transition {
					original = ctx.DeserializeHumanToken( pair[0]! ),
					damaged = ctx.DeserializeHumanToken( pair[1]! )
				} );
			}
			return result;
		} );

}
