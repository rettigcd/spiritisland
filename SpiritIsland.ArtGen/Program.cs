using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.Versioning;
using SpiritIsland;
using SpiritIsland.Basegame;
using SpiritIsland.BranchAndClaw;
using SpiritIsland.FeatherAndFlame;
using SpiritIsland.Horizons;
using SpiritIsland.JaggedEarth;
using SpiritIsland.NatureIncarnate;

[assembly: SupportedOSPlatform( "windows" )]

// Draws the images MAUI can't draw itself (it has no System.Drawing), using the same
// builders WinForms uses at runtime, and saves them into <repo>\artwork under the names
// MAUI looks up.
//
//   dotnet run --project SpiritIsland.ArtGen -- <command> [--overwrite | --only <names>] [--out <folder>]
//
//   growth            artwork\growth\growth_{growth action}.png        150x200
//   track             artwork\presence_track\track_{track code}.png     60x80
//   attributes        artwork\attributes\attr_{range or target}.png    75x25
//   presence          artwork\presence_tokens\presence_{spirit}.png
//   all               all four of the above
//   cards [names...]  whole power cards, for viewing only, into artwork-preview\ (gitignored).
//                     Names are card titles, class names or a set below; no names = every card.
//
// By default only MISSING images are drawn; existing files are kept, because some committed
// images were redrawn larger/bolder to read well in MAUI's smaller screen space, and the builders
// draw the WinForms versions. --overwrite redraws everything (and loses those MAUI versions);
// review the result with git diff before committing.
// --only <name>,<name> redraws just those files (e.g. --only growth_place_presence_4_inland.png), even if they exist.
// MAUI flattens all artwork folders, so names must be unique across them; each kind has its own
// prefix for that. As a safety check, a name already used in another folder is skipped and reported.
// --out <folder> saves into <folder>\artwork\... instead of the repo, e.g. to compare with the committed art.
// --new-art previews the replacement art in artwork-new\ (same folder layout and names as artwork\),
//   which is used instead of the same-named files in artwork\. Only for:
//     cards [names...]  saves into artwork-preview\new\, so old and new cards can be compared.
//     presence          draws presence tokens into artwork-new\presence_tokens\, only for spirits
//                       that have new spirit art in artwork-new\spirits\.

bool overwrite = args.Contains( "--overwrite" );
bool newArt = args.Contains( "--new-art" );
int outIndex = Array.IndexOf( args, "--out" );
string root = outIndex >= 0 && outIndex + 1 < args.Length ? Path.GetFullPath( args[outIndex + 1] ) : FindRepoRoot();
string newArtFolder = Path.Combine( FindRepoRoot(), "artwork-new" );
if(newArt) ResourceImages.UseArtOverride( newArtFolder );
int onlyIndex = Array.IndexOf( args, "--only" );
HashSet<string> only = new( onlyIndex >= 0 && onlyIndex + 1 < args.Length ? args[onlyIndex + 1].Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) : [], StringComparer.OrdinalIgnoreCase );
bool IsOptionValue( int i ) => (outIndex >= 0 && i == outIndex + 1) || (onlyIndex >= 0 && i == onlyIndex + 1);
string[] commands = [.. args.Where( ( a, i ) => !a.StartsWith( "--" ) && !IsOptionValue( i ) )];

if(commands.Length == 0 || commands[0] is "help" or "-h") {
	Console.WriteLine( "commands: growth | track | attributes | presence | all | cards [names...]   options: --overwrite, --only <names>, --out <folder>, --new-art" );
	Console.WriteLine( "card sets: " + string.Join( ", ", CardSets.Keys.Select( k => $"\"{k}\"" ) ) );
	return;
}

// file name => the artwork folder that holds it
var owners = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
string artwork = Path.Combine( root, newArt ? "artwork-new" : "artwork" );
if(newArt && commands[0] is not ("cards" or "presence")) {
	Console.Error.WriteLine( "--new-art only works with: cards, presence" ); Environment.ExitCode = 1; return;
}
if(Directory.Exists( artwork ))
	foreach(var file in Directory.GetFiles( artwork, "*", SearchOption.AllDirectories ))
		owners.TryAdd( Path.GetFileName( file ), Path.GetFileName( Path.GetDirectoryName( file )! ) );

switch(commands[0]) {
	case "growth": Growth(); break;
	case "track": Track(); break;
	case "attributes": Attributes(); break;
	case "presence": Presence(); break;
	case "all": Growth(); Track(); Attributes(); Presence(); break;
	case "cards": Cards( commands[1..] ); break;
	default: Console.Error.WriteLine( $"Unknown command '{commands[0]}'. Try: help" ); Environment.ExitCode = 1; break;
}

// ===== Generators =====

void Growth() {
	var run = new Run( "growth" );
	foreach(var action in AllSpirits().SelectMany( spirit => spirit.GrowthTrack.GrowthActions ))
		Emit( run, "growth_" + action.Description.ToResourceName( ".png" ), () => Draw( 150, 200, GrowthActionBuilder.GetGrowthPaintable( action ) ) );
	Report( run );
}

void Track() {
	var run = new Run( "presence_track" );
	foreach(var slot in AllSpirits().SelectMany( spirit => spirit.Presence.Energy.Slots.Concat( spirit.Presence.CardPlays.Slots ) ))
		Emit( run, "track_" + slot.Code.ToResourceName( ".png" ), () => Draw( 60, 80, new ImgRect( slot.Icon ?? throw new InvalidOperationException( "track slot has no icon" ) ) ) );
	Report( run );
}

void Attributes() {
	// MAUI shows a card's or innate's range and target as two images: attr_{range}.png and attr_{target}.png.
	var run = new Run( "attributes" );
	IPowerActionFactory[] powers = [.. AllCards(), .. AllSpirits().SelectMany( s => s.InnatePowers )];
	foreach(var power in powers) {
		Emit( run, "attr_" + power.RangeText.ToResourceName( ".png" ), () => Draw( 75, 25, PowerHeaderDrawer.Col2_SourceRange( power.RangeText ) ) );
		Emit( run, "attr_" + power.TargetFilter.ToResourceName( ".png" ), () => Draw( 75, 25, PowerHeaderDrawer.Col3_Target( power.TargetFilter ) ) );
	}
	Report( run );
}

void Presence() {
	var run = new Run( "presence_tokens" );
	bool HasNewArt( Spirit spirit ) => File.Exists( Path.Combine( newArtFolder, "spirits", $"spirit_{spirit.SpiritName.ToResourceName()}.jpg" ) );
	foreach(var spirit in AllSpirits().Where( s => !newArt || HasNewArt( s ) ))
		Emit( run, "presence_" + spirit.SpiritName.ToResourceName( ".png" ), () => SpiritMarkerBuilder.BuildSpiritMarker( spirit, Img.Token_Presence, ResourceImages.Singleton ) );
	Report( run );
}

void Cards( string[] names ) {
	PowerCard[] cards = names.Length == 0 ? AllCards() : [.. names.SelectMany( FindCards )];
	string folder = Path.Combine( root, "artwork-preview", newArt ? "new" : "" );
	int saved = cards.Count( card => TrySave( Path.Combine( folder, card.Title + ".png" ), () => PowerCardImageBuilder.Build( card, ResourceImages.Singleton ) ) );
	Console.WriteLine( $"cards: saved {saved} of {cards.Length} to {folder}" );
}

// ===== Helpers =====

/// <summary> Draws one image into the run's folder, unless it's already there (or already in another artwork folder). </summary>
void Emit( Run run, string name, Func<Bitmap> build ) {
	if(!run.Names.Add( name )) return; // several spirits/cards share it
	if(owners.TryGetValue( name, out string? owner ) && owner != run.Folder) { run.Shared.Add( $"{name} ({owner})" ); return; }
	string path = Path.Combine( artwork, run.Folder, name );
	if(only.Count > 0 ? !only.Contains( name ) : File.Exists( path ) && !overwrite) { run.Kept++; return; }
	bool existed = File.Exists( path );
	if(!TrySave( path, build )) run.Failed.Add( name );
	else if(existed) run.Redrawn++;
	else run.Added.Add( name );
}

static Bitmap Draw( int width, int height, IPaintableRect paintable ) {
	var image = new Bitmap( width, height );
	using var graphics = Graphics.FromImage( image );
	graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
	graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
	paintable.Paint( graphics, new Rectangle( 0, 0, width, height ) );
	return image;
}

/// <summary> Builds and saves one image. If the builder throws, reports it and leaves any existing file alone. </summary>
static bool TrySave( string path, Func<Bitmap> build ) {
	try {
		using Bitmap image = build();
		ImageDiskCache.SaveBmp( image, path, ImageFormat.Png );
		return true;
	} catch(Exception ex) {
		Console.Error.WriteLine( $"  FAILED {Path.GetFileName( path )}: {ex.GetType().Name}: {ex.Message}" );
		return false;
	}
}

void Report( Run run ) {
	string dir = Path.Combine( artwork, run.Folder );
	string[] unused = Directory.Exists( dir ) ? [.. Directory.GetFiles( dir ).Select( f => Path.GetFileName( f ) ).Where( f => !run.Names.Contains( f ) ).Order()] : [];
	Console.WriteLine( $"{run.Folder}: {run.Added.Count} new, {run.Redrawn} redrawn, {run.Kept} kept, {run.Failed.Count} failed" );
	void List( string label, IEnumerable<string> items ) { if(items.Any()) Console.WriteLine( $"  {label}: {string.Join( ", ", items )}" ); }
	List( "new", run.Added );
	List( "failed (builder can't draw it; existing file kept)", run.Failed );
	List( "skipped, name already in another folder", run.Shared );
	List( "in the folder but not asked for by any spirit or card", unused );
}

static string FindRepoRoot() {
	for(var dir = new DirectoryInfo( AppContext.BaseDirectory ); dir is not null; dir = dir.Parent)
		if(File.Exists( Path.Combine( dir.FullName, "SpiritIsland.sln" ) ))
			return dir.FullName;
	throw new InvalidOperationException( "Can't find the repo root (the folder holding SpiritIsland.sln). Use --out <folder>." );
}

// ===== Game content =====

static Assembly[] Editions() => [
	typeof( RiverSurges ).Assembly,
	typeof( SharpFangs ).Assembly,
	typeof( ShiftingMemoryOfAges ).Assembly,
	typeof( DownpourDrenchesTheWorld ).Assembly,
	typeof( ToweringRootsOfTheJungle ).Assembly,
	typeof( DevouringTeethLurkUnderfoot ).Assembly,
];

static Spirit[] AllSpirits() => [.. Editions()
	.SelectMany( a => a.GetTypes() )
	.Where( t => t.IsAssignableTo( typeof( Spirit ) ) && !t.IsAbstract && t.GetConstructor( Type.EmptyTypes ) is not null )
	.Select( t => (Spirit)Activator.CreateInstance( t )! )];

static PowerCard[] AllCards() {
	static bool IsCard( Type type ) => type.GetMethods().Any( m => m.GetCustomAttributes<MajorCardAttribute>().Any() || m.GetCustomAttributes<MinorCardAttribute>().Any() );
	return [.. Editions().SelectMany( a => a.GetTypes() ).Where( IsCard ).Select( PowerCard.For )
		.Concat( AllSpirits().SelectMany( s => s.Hand ) )];
}

static IEnumerable<PowerCard> FindCards( string name ) {
	if(CardSets.TryGetValue( name, out Type[]? set ))
		return set.Select( PowerCard.For );
	var found = AllCards().Where( c => c.Title.Equals( name, StringComparison.OrdinalIgnoreCase ) || c.GetType().Name.Equals( name, StringComparison.OrdinalIgnoreCase ) || c.Title.ToResourceName() == name.ToResourceName() ).ToArray();
	if(found.Length == 0) Console.Error.WriteLine( $"No card or set named '{name}'." );
	return found;
}

/// <summary> What one generator did to its artwork folder. </summary>
class Run( string folder ) {
	public string Folder => folder;
	public HashSet<string> Names = [];
	public List<string> Added = [], Failed = [], Shared = [];
	public int Kept, Redrawn;
}

partial class Program {
	/// <summary> Cards that exercise particular header layouts. </summary>
	static readonly Dictionary<string, Type[]> CardSets = new() {
		["2 icons"] = [typeof( ADreadfulTideOfScurryingFlesh ), typeof( BargainOfCoursingPaths ), typeof( FleshrotFever ), typeof( AcceleratedRot )],
		["no terrain"] = [typeof( AbsoluteStasis )], // "Not Ocean"
		["ss + range"] = [typeof( AsphyxiatingSmoke ), typeof( QuickenTheEarthsStruggles )],
		["another spirit"] = [typeof( AbsorbEssence )],
		["any spirit"] = [typeof( BlazingRenewal )],
		["single target"] = [typeof( BargainsOfPowerAndProtection )],
		["explorers"] = [typeof( BlindingGlare )],
		["source filter"] = [typeof( CleansingFloods ), typeof( TigersHunting ), typeof( TheJungleHungers )], // TheJungleHungers: icon on terrain
		["bw icon + presence"] = [typeof( BloodWaterAndBloodlust ), typeof( CallToVigilance ), typeof( CoordinatedRaid )], // icons side by side
		["misc"] = [
			typeof( BombardWithBouldersAndStingingSeeds ), // 2 source criteria
			typeof( ReachFromTheInfiniteDarkness ), // YOURSELF
			typeof( SoftlyBeckonEverInward ), // INLAND
			typeof( ThreateningFlames ), // Blight + Invaders
			typeof( TreesRadiateCelestialBrilliance ), // Blight icon is too small
		],
		["coastal"] = [typeof( SeaMonsters ), typeof( CallOfTheDeeps ), typeof( PlagueShipsSailToDistantPorts )], // coastal or wetland / COASTAL / coastal city
	};
}
