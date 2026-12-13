namespace SpiritIsland.SelfPlay;

/// <summary>
/// "rules3": each spirit gets the extra rules (<see cref="RulesPolicy.Extras"/>) that played it best. Chosen by self-play
/// (docs/self-play/log.md, docs/self-play/rules-extras.md, 2026-12-10) in two passes on seeds 1-200: every combination of
/// the five older extras (track, reclaim, site, threat, elements), best mean payoff per spirit; then, per spirit, greedily
/// adding blight, pick, minor and major while each one helped. Checked on seeds 201-400 against rules2: invader cards out
/// 5.22 -> 5.80, wins 4 -> 15.
/// Then "energy", kept only where it won significantly more games than it lost on seeds 1-200 (5 spirits; wins 15 -> 17).
/// Then "costly", gated the same way (6 spirits; held-out payoff 6.04 -> 6.07).
/// Then "etrack", gated (15 spirits; held-out payoff 6.07 -> 6.62, wins 17 -> 53).
/// Then pruning, gated: each older extra dropped where that did significantly better (4 removals; held-out 6.62 -> 6.68). A spirit not listed gets every extra. Re-tune when the extras or the engine change.
/// </summary>
public static class SpiritProfiles {

	public static readonly IReadOnlyDictionary<string, string[]> Extras = new Dictionary<string, string[]> {
		["A Spread of Rampant Green"] = ["track", "reclaim", "threat", "elements", "blight", "pick", "minor", "etrack"],
		["Breath of Darkness Down Your Spine"] = ["track", "site", "blight", "pick", "minor"],
		["Bringer of Dreams and Nightmares"] = ["track", "reclaim", "threat", "elements", "blight"],
		["Dances Up Earthquakes"] = ["site", "elements", "blight", "pick", "minor", "impend"], // + impend: LookaheadPolicy.SpiritRulePrompts
		["Devouring Teeth Lurk Underfoot"] = ["track", "elements", "blight", "costly", "etrack"],
		["Downpour Drenches The World"] = ["track", "reclaim", "elements", "blight", "minor"],
		["Ember-Eyed Behemoth"] = ["track", "blight", "minor", "energy", "etrack"],
		["Eyes Watch from the Trees"] = ["track", "threat", "elements", "blight", "minor", "energy", "etrack"],
		["Fathomless Mud of the Swamp"] = ["track", "site", "threat", "elements", "blight", "etrack"],
		["Finder Of Paths Unseen"] = ["elements", "blight", "pick", "costly"],
		["Fractured Days Split the Sky"] = ["track", "site", "blight"],
		["Grinning Trickster Stirs Up Trouble"] = ["track", "reclaim", "elements", "blight", "minor", "etrack"],
		["Heart of the Wildfire"] = ["track", "reclaim", "elements", "blight", "pick", "bank"], // bank: 14 -> 21 of 30 (101-130), 12 -> 18 (131-160)
		["Hearth Vigil"] = ["track", "site", "blight", "energy", "etrack"],
		["Keeper of the Forbidden Wilds"] = ["track", "reclaim", "elements", "blight"],
		["Lightning's Swift Strike"] = ["track", "reclaim", "site", "elements", "blight", "pick", "minor", "costly"],
		["Lure of the Deep Wilderness"] = ["track", "reclaim", "elements", "blight", "pick", "energy"],
		["Many Minds Move as One"] = ["track", "reclaim", "site", "blight", "pick", "minor", "etrack"],
		["Ocean's Hungry Grasp"] = ["track", "reclaim", "threat", "elements", "blight"],
		["Relentless Gaze of the Sun"] = ["track", "reclaim", "site", "elements"],
		["Rising Heat of Stone and Sand"] = ["track", "reclaim", "threat", "elements", "blight", "minor"],
		["River Surges in Sunlight"] = ["track", "reclaim", "site", "blight"],
		["Serpent Slumbering Beneath the Island"] = ["track", "reclaim", "site", "blight", "minor"],
		["Shadows Flicker Like Flame"] = ["track", "elements", "blight", "energy"],
		["Sharp Fangs Behind the Leaves"] = ["track", "site", "threat", "blight", "etrack"],
		["Shifting Memory Of Ages"] = ["track", "reclaim", "elements", "blight", "pick", "major", "bank"], // bank: 3 -> 7 of 30 (101-130), 7 -> 12 (131-160)
		["Shroud of Silent Mist"] = ["track", "reclaim", "site", "threat", "elements", "blight", "pick", "minor", "etrack"],
		["Starlight Seeks Its Form"] = ["track", "elements", "blight", "pick"],
		["Stone's Unyielding Defiance"] = ["site", "blight", "costly", "etrack"],
		["Sun Bright Whirlwind"] = ["track", "site", "elements", "blight", "minor"],
		["Thunderspeaker"] = ["afford", "reclaim", "blight", "pick", "majorif"], // look:32, seeds 101-130: 27/30 (was 6; afford alone 19)
		["Towering Roots of the Jungle"] = ["track", "reclaim", "site", "elements", "blight", "pick", "etrack"],
		["Vengeance as a Burning Plague"] = ["afford", "site", "blight", "minor", "costly", "etrack"], // look:32: seeds 101-130 11 -> 20, 131-160 12 -> 14
		["Vital Strength of the Earth"] = ["track", "blight", "pick", "major", "cards", "afford", "dahan3", "defend", "stack", "newsite", "gather", "cycle"], // hand-tuned (spirits/vital-strength.md)
		["Volcano Looming High"] = ["reclaim", "threat", "blight", "costly", "etrack"],
		["Wandering Voice Keens Delirium"] = ["track", "reclaim", "site", "threat", "blight", "major"],
		["Wounded Waters Bleeding"] = ["track", "reclaim", "site", "threat", "elements", "blight", "minor"],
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
