namespace SpiritIsland.SelfPlay;

/// <summary>
/// "rules3": each spirit gets the extra rules (<see cref="RulesPolicy.Extras"/>) that played it best. Chosen by self-play
/// (docs/self-play/log.md, 2026-12-10): every combination of the four extras, all spirits, seeds 1-200; the best mean payoff
/// per spirit, then checked on seeds 201-400 against rules2 (5.27 -> 5.55 invader cards; all four extras for everyone: 5.49).
/// A spirit not listed gets all four. Re-tune when the extras or the engine change.
/// </summary>
public static class SpiritProfiles {

	public static readonly IReadOnlyDictionary<string, string[]> Extras = new Dictionary<string, string[]> {
		["A Spread of Rampant Green"] = ["track", "reclaim", "threat"],
		["Breath of Darkness Down Your Spine"] = ["track", "site"],
		["Bringer of Dreams and Nightmares"] = ["reclaim", "threat"],
		["Dances Up Earthquakes"] = ["site"],
		["Devouring Teeth Lurk Underfoot"] = ["track", "threat"],
		["Downpour Drenches The World"] = ["track"],
		["Ember-Eyed Behemoth"] = ["track"],
		["Eyes Watch from the Trees"] = ["track"],
		["Fathomless Mud of the Swamp"] = ["track"],
		["Finder Of Paths Unseen"] = ["reclaim"],
		["Fractured Days Split the Sky"] = ["track", "site"],
		["Grinning Trickster Stirs Up Trouble"] = ["track", "reclaim", "site"],
		["Heart of the Wildfire"] = ["track"],
		["Hearth Vigil"] = ["track", "site"],
		["Keeper of the Forbidden Wilds"] = ["track", "reclaim"],
		["Lightning's Swift Strike"] = ["track", "reclaim"],
		["Lure of the Deep Wilderness"] = ["track", "reclaim", "threat"],
		["Many Minds Move as One"] = ["track", "reclaim", "site"],
		["Ocean's Hungry Grasp"] = ["track", "reclaim"],
		["Relentless Gaze of the Sun"] = ["track", "reclaim"],
		["Rising Heat of Stone and Sand"] = ["track", "reclaim", "threat"],
		["River Surges in Sunlight"] = ["track", "reclaim", "site"],
		["Serpent Slumbering Beneath the Island"] = ["track", "reclaim", "site"],
		["Shadows Flicker Like Flame"] = ["track"],
		["Sharp Fangs Behind the Leaves"] = ["track", "site", "threat"],
		["Shifting Memory Of Ages"] = ["track"],
		["Shroud of Silent Mist"] = ["track", "reclaim"],
		["Starlight Seeks Its Form"] = ["track"],
		["Stone's Unyielding Defiance"] = ["site", "threat"],
		["Sun Bright Whirlwind"] = ["track", "site"],
		["Thunderspeaker"] = ["track", "reclaim"],
		["Towering Roots of the Jungle"] = ["track", "reclaim"],
		["Vengeance as a Burning Plague"] = ["track", "site"],
		["Vital Strength of the Earth"] = ["track"],
		["Volcano Looming High"] = ["track", "reclaim", "threat"],
		["Wandering Voice Keens Delirium"] = ["track", "reclaim", "site", "threat"],
		["Wounded Waters Bleeding"] = ["track", "site"],
	};

	public static IReadOnlySet<string> For( string spiritName )
		=> ( Override.TryGetValue( spiritName, out string[]? o ) ? o
			: Extras.TryGetValue( spiritName, out string[]? extras ) ? extras
			: RulesPolicy.Extras ).ToHashSet();

	/// <summary> For tuning without a rebuild: a JSON file of { spirit: "rules2+extra+..." } named by this variable
	/// (inherited by worker processes) replaces the table for the spirits it lists. </summary>
	public const string OverrideEnvVar = "SELFPLAY_PROFILES";

	static readonly Dictionary<string, string[]> Override = LoadOverride();

	static Dictionary<string, string[]> LoadOverride() {
		string? path = Environment.GetEnvironmentVariable( OverrideEnvVar );
		if( string.IsNullOrEmpty( path ) ) return [];
		var json = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>( File.ReadAllText( path ) ) ?? [];
		return json.ToDictionary( p => p.Key, p => p.Value.Split( '+' ).Skip( 1 ).ToArray() );
	}
}
