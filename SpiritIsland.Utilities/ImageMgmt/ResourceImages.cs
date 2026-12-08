using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace SpiritIsland;

/// <summary>
/// Used by IPaintableImageRect to get the images it needs to paint.
/// </summary>
public interface ImgSource {
	Bitmap GetImg(Img img);
}

/// <summary> Used by ImageSpec to pull resources </summary>
/// <remarks> Allows creating a Cache-version </remarks>
public interface ResourceImageSource : ImgSource {
	bool CalleeShouldDisposeOfResource { get; }
	Bitmap GetTrackSlot( IconDescriptor icon );
	Bitmap GetTokenImage( IToken token );
	Bitmap GetPowerCard( PowerCard card );
}

public partial class ResourceImages 
	: ResourceImageSource
	, PowerCardResources
	, InvaderCardResources
	, FearCardResources
	, IconResources
{

	static public readonly ResourceImages Singleton = new ResourceImages();

	readonly Assembly _assembly;

	ResourceImages() {
		_assembly = typeof(ResourceImages).Assembly; // System.Reflection.Assembly.GetExecutingAssembly();
		Fonts = new PrivateFontCollection();
		LoadFont( "leaguegothic-regular-webfont.ttf" );
		LoadFont( "playsir-regular.otf" );
	}

	bool ResourceImageSource.CalleeShouldDisposeOfResource => true;

	#region Fonts

	readonly PrivateFontCollection Fonts;

	public Font UseGameFont( float fontHeight ) => new Font( Fonts.Families[0], Math.Max(4,fontHeight), GraphicsUnit.Pixel );

	void LoadFont(string file) {
		string resource = "SpiritIsland.Utilities." + file;
		using Stream? fontStream = _assembly.GetManifestResourceStream( resource ) 
			?? throw new ArgumentException($"No font stream found for {file}");

		// read the fond data into a buffer
		byte[] fontdata = new byte[fontStream.Length];
		fontStream.Read( fontdata, 0, (int)fontStream.Length );

		// copy the bytes to the unsafe memory block
		IntPtr data = Marshal.AllocCoTaskMem( (int)fontStream.Length );
		Marshal.Copy( fontdata, 0, data, (int)fontStream.Length );

		// pass the font to the font collection
		Fonts.AddMemoryFont( data, (int)fontStream.Length );
		// free up the unsafe memory
		Marshal.FreeCoTaskMem( data );
	}

	#endregion

#pragma warning disable CA1822 // Mark members as static
	/// <summary> Spirit illustration, artwork\spirits\spirit_{name}.jpg. </summary>
	public Bitmap LoadSpiritImage( string spiritText ) => GetResourceImage( $"spirit_{spiritText.ToResourceName()}.jpg" );
#pragma warning restore CA1822 // Mark members as static

	/// <summary> Card back for the Major or Minor power deck. </summary>
	public Bitmap DeckBack( bool major ) => GetResourceImage( major ? "card_major_back.png" : "card_minor_back.png" );

	public Bitmap AdversaryFlag( string advName ) => GetResourceImage( $"flag_{advName.ToResourceName()}.png" );
	public Bitmap FearCardBack()                    => GetResourceImage( "card_fear_back.png" );
	public Bitmap TerrorLevel( int terrorLevel )    => GetResourceImage( terrorLevel switch {
		1 => "icon_terror_level_one.png",
		2 => "icon_terror_level_two.png",
		3 => "icon_terror_level_three.png",
		_ => throw new ArgumentOutOfRangeException( nameof( terrorLevel ), terrorLevel, null )
	} );

	public Bitmap GetImg( Img img ) => img switch {
		Img.Gray_Fear => ModCache.Grays(this).GetImage(Img.Fear), 
		_ => GetResourceImage( ToResource( img ) )
	};

	/// <summary> Backgrounds for Fear Cards </summary>
	public Bitmap CardTexture( string texture )		=> GetResourceImage( texture );

	#region Caching

	public Bitmap GetInvaderCard( InvaderCard card ) {
		return card.Flipped
			? Front( card )
			: Back( card.InvaderStage );

		Bitmap Front( InvaderCard card ) {
			string key = $"invaders\\{card.Code}.png";
			if(_cache.Contains( key )) return _cache.Get( key );

			Bitmap image = InvaderCardBuilder.BuildInvaderCard( card, this );
			_cache.Add( key, image );
			return image;
		}

		Bitmap Back( int stage ) {
			string key = $"invaders\\back_{stage}.png";
			if(_cache.Contains( key )) return _cache.Get( key );

			Bitmap image = InvaderCardBuilder.BuildInvaderCardBack( stage, this );
			_cache.Add( key, image );
			return image;
		}

	}

	public Bitmap GetFearCard( IFearCard card ) {

		const bool saveSpace = false;
		string key = $"fear\\{card.Text}." + (saveSpace ? "jpg" : "png");
		if(_cache.Contains( key )) 
			return _cache.Get( key );

		Bitmap img = FearCardImageBuilder.Build( card, this );
		_cache.Add( key, img );
		return img;
	}

	public Bitmap GetMiscAction( string name ) {
		string key = "misc_action\\" + name + ".png";
		if(_cache.Contains( key )) return _cache.Get( key );

		Bitmap bitmap = name switch {
			CommandBeasts.Stage2 => CmdBeastBuilder.ForStage(2),
			CommandBeasts.Stage3 => CmdBeastBuilder.ForStage(3),
			_ => new Bitmap( 200, 300 )
		};

		// save
		_cache.Add( key, bitmap );
		return bitmap;
	}

	public Bitmap GetBlightCard( BlightCard card ) {
		string key = "blight\\" + card.Name + ".png";
		if(_cache.Contains( key )) return _cache.Get( key );

		Bitmap bitmap = BlightCardBuilder.BuildBlighted( card );

		// save
		_cache.Add( key, bitmap );
		return bitmap;
	}

	public Bitmap GetHealthBlightCard() {
		string key = "blight\\healthy.png";
		if(_cache.Contains( key )) return _cache.Get( key );

		Bitmap bitmap = BlightCardBuilder.BuildHealthy();

		// save
		_cache.Add( key, bitmap );
		return bitmap;
	}

	public Bitmap GetTrackSlot( IconDescriptor icon ) {

		static string GetCacheKey( IconDescriptor icon ) {
			var items = new List<string>();
			if(!string.IsNullOrEmpty( icon.Text )) items.Add( icon.Text );
			if(icon.BackgroundImg != default) items.Add( icon.BackgroundImg.ToString() );

			if(icon.ContentImg != default) items.Add( "1-" + icon.ContentImg.ToString() );
			if(icon.ContentImg2 != default) items.Add( "2-" + icon.ContentImg2.ToString() );
			if(icon.Super != default) items.Add( "Sup(" + GetCacheKey( icon.Super ) + ")" );
			if(icon.Sub != default) items.Add( "Sub(" + GetCacheKey( icon.Sub ) + ")" );
			if(icon.BigSub != default) items.Add( "(" + GetCacheKey( icon.BigSub ) + ")" );
			return string.Join( " ", items );
		}

		// "track_slot" not "track": slots cached in the old folder were drawn before element-only slots filled the slot.
		string key = "track_slot\\" + GetCacheKey( icon ) + ".png";
		if(_cache.Contains( key )) return _cache.Get( key );

		Bitmap bitmap = IconDrawer.BuildTrackSlot( icon, this );

		_cache.Add( key, bitmap );
		return bitmap;
	}

	public Bitmap GetInnateOption( IDrawableInnateTier innateOption, SizeF rowSize, int desiredRowSize = 0 ) {

		string key = "innateOptions\\" + innateOption.Text.Replace( ' ', '_' ).Replace( '/', '_' ).Replace( '.', '_' ) + ".png";
		if(_cache.Contains( key )) {
			var image = _cache.Get( key );
			// To get max resolution, Image should be as wide as rowSize - caller can scale it down
			if(desiredRowSize <= image.Width) return image;
			// Image is narrower than ro
			image.Dispose(); // too small - regenerate
		}

		(float emSize, int width) = (desiredRowSize <= 0)
			? (18f,(int)(18*rowSize.Width))
			: (desiredRowSize/rowSize.Width,desiredRowSize);

		Bitmap bitmap = BuildInnateOption( innateOption, emSize, new Size(width,(int)(emSize * rowSize.Height) ));

		_cache.Add( key, bitmap );
		return bitmap;
	}

	public Bitmap GetGeneralInstructions( string description, SizeF relRowSize, int minRowWidth = 0 ) {

		// if we have minRowWidth
		( float textEmSize, int desiredRowWidth ) = 0 < minRowWidth
			// use it
			? (minRowWidth / relRowSize.Width, minRowWidth)
			// otherwise, use 18 as our default textEm
			: (18f,(int)(18f*relRowSize.Width));

		string key = Build_GI_Key( description );
		if(_cache.Contains( key )) {
			var image = _cache.Get( key );
			if(desiredRowWidth <= image.Width) return image; // if image is wide enough, use it
			image.Dispose(); // cached image is too small - regenerate larger
		}

		int desiredRowHeight = (int)(textEmSize * relRowSize.Height);
		Bitmap bitmap = BuildGeneralInstructions( description, textEmSize, new Size(desiredRowWidth,desiredRowHeight) );
		_cache.Add( key, bitmap );
		return bitmap;
	}

	static string Build_GI_Key( string description ) {
		string shortened = (description.Length <= 50 ) ? description : description[..50];

		return "innateOptions\\gi_" 
			// + shortened.Replace( ' ', '_' ) 
			+ CleanupGI().Replace( shortened, "_" )
			+ ".png";

	}

	public Bitmap GetPowerCard( PowerCard card ) {
		string key = $"PowerCard\\{card.Title}.png";
		// Rebuild if the card's artwork was replaced after the card was cached.
		DateTime? cardBuilt = _cache.LastWriteTime( key );
		if(cardBuilt is not null && !(TryArtPath( PowerCardArtFile( card ), out string artPath ) && File.GetLastWriteTimeUtc( artPath ) > cardBuilt))
			return _cache.Get( key );

		Bitmap image = PowerCardImageBuilder.Build( card, this ); // don't dispose, we are returning it
		_cache.Add( key, image );
		return image;
	}


	public Bitmap GetSpiritMarker( Spirit spirit, Img img ) {
		ImageDiskCache _cache = new ImageDiskCache();
		string key = $"SpiritMarkers\\{spirit.SpiritName}-{img}.png";
		if(_cache.Contains( key )) return _cache.Get( key );
		Bitmap image = SpiritMarkerBuilder.BuildSpiritMarker( spirit, img, this );
		_cache.Add( key, image );
		return image;
	}

	#endregion Caching

	#region interface PowerCardResources

	/// <summary> The card's illustration, artwork\powers\{Title}.png. A card without one gets a blank picture. </summary>
	Image PowerCardResources.GetPowerCardArt( PowerCard card )
		=> TryArtPath( PowerCardArtFile( card ), out string path ) ? LoadArt( path )
		: new Bitmap( 24, 24, System.Drawing.Imaging.PixelFormat.Format32bppPArgb );

	static string PowerCardArtFile( PowerCard card ) => card.Title + ".png";

	Bitmap PowerCardResources.GetPhaseCost( Phase phase ) => GetResourceImage( $"card_cost_{phase.ToString().ToLower()}.png" );

	#endregion interface PowerCardResources

	#region interface InvaderCardResources

	/// <summary> Images for drawing Invader cards. </summary>
	public Bitmap InvaderCardImage( string backOrEscalation ) => GetResourceImage( backOrEscalation );

	public Font UseInvaderFont( float fontHeight ) => new Font( Fonts.Families[1], fontHeight, GraphicsUnit.Pixel );

	#endregion interface InvaderCardResources

	public Brush UseSpaceBrush( SpaceSpec space ) {
		Terrain terrain
			= space.IsWetland ? Terrain.Wetland
			: space.IsJungle ? Terrain.Jungle
			: space.IsMountain ? Terrain.Mountain
			: space.IsSand ? Terrain.Sands
			: (space.IsOcean || space.IsDestroyed) ? Terrain.Ocean
			: Terrain.None; // throw new ArgumentException( $"No terrain found for {space.Text}", nameof( space ) );
		return UseTerrainBrush( terrain );
	}

	public Brush UseTerrainBrush( Terrain terrain ) {
		string terrainName = terrain switch {
			Terrain.Wetland  => "wetlands",
			Terrain.Jungle   => "jungle",
			Terrain.Mountain => "mountains",
			Terrain.Sands    => "sand",
			Terrain.Ocean    => "ocean",
			Terrain.None     => "none",
			_ => throw new ArgumentException( $"{terrain} not mapped" ),
		};
		using Bitmap image = GetResourceImage( $"terrain_{terrainName}.jpg" );
		return new TextureBrush( image );
	}

	public Bitmap GetTokenImage( IToken token ) {

		return token is SpiritPresenceToken presenceToken ? GetSpiritMarker( presenceToken.Self, Img.Token_Presence )
			: token is HumanToken ht ? HumanTokenBuilder.Build( ht )
			: token.GetType().Name == "ManyMindsBeast" ? GetManyMindsBeast( "many-minds-beast.png", token.Img, 60, 40 )
			: token.GetType().Name == "MarkedBeast" ? GetManyMindsBeast( "marked-beast.png", token.Img, 240, 20 )
			: GetImg( token.Img );
	}

	static Bitmap BuildGeneralInstructions( string description, float textEmSize, Size rowSize ) {
		Bitmap bitmap;
		{
			using var tempBitmap = new Bitmap( rowSize.Width, rowSize.Width ); // Height is wrong
			using Graphics graphics = Graphics.FromImage( tempBitmap );
			graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;

			var config = new ConfigWrappingLayout {
				EmSize = textEmSize,
				ElementDimension = (int)(textEmSize * 2.4f),
				IconDimension = (int)(textEmSize * 1.8f),
				HorizontalAlignment = Align.Near
			};

			var layout = new WrappingLayout( config, rowSize, graphics );
			layout.Append( description, FontStyle.Regular );
			layout.FinalizeBounds();
			layout.Paint( graphics );

			bitmap = tempBitmap.Clone( new Rectangle( new Point( 0, 0 ), layout.Size ), tempBitmap.PixelFormat );

		}

		return bitmap;
	}

	static Bitmap BuildInnateOption( IDrawableInnateTier innateOption, float emSize, Size rowSize ) {



		using Bitmap tempBitmap = new Bitmap( rowSize.Width, rowSize.Width * 2 ); // Height is wrong
		using Graphics graphics = Graphics.FromImage( tempBitmap );
		graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic; // $$$$$ add to power cards.

		var config = new ConfigWrappingLayout {
			EmSize = emSize,
			ElementDimension = (int)(emSize * 2.4f),
			IconDimension = (int)(emSize * 1.8f),
			HorizontalAlignment = Align.Near,
			Indent = rowSize.Height / 2,
		};
		// Elements Thresholds
		var layout = new WrappingLayout( config, rowSize, graphics );

		// top overhand margin
		layout.AddIconRowOverflowHeight(); // create top buffer for over hanging enlarged tokens

		// Elements in bold
		layout.Append( innateOption.ThresholdString, FontStyle.Bold );

		// Tab
		layout.Tab( 2, FontStyle.Bold );

		// Text
		layout.Append( innateOption.Description, FontStyle.Regular );

		layout.AddIconRowOverflowHeight(); // create bottom buffer for over hanging enlarged tokens

		layout.FinalizeBounds();

		layout.Paint( graphics );

		return tempBitmap.Clone( new Rectangle( new Point( 0, 0 ), layout.Size ), tempBitmap.PixelFormat );

	}


	#region private

	Bitmap GetManyMindsBeast(string key,Img baseImg, int hue, int saturation) {
		if(_cache.Contains(key)) return _cache.Get(key);

		Bitmap img = GetImg(baseImg);
		using Graphics graphics = Graphics.FromImage( img );

		new PixelAdjustment(new HslColorAdjuster(new HSL( hue, saturation,50)).GetNewColor).Adjust(img);

		_cache.Add(key,img);
		return img;
	}

	#region Artwork files

	/// <summary> Loads an art file by name from artwork\ next to the app. Throws FileNotFoundException if there isn't one. </summary>
	Bitmap GetResourceImage( string? filename ) {
		if(filename is null) return new Bitmap( 1, 1 );
		return TryArtPath( filename, out string path ) ? LoadArt( path )
			: throw new FileNotFoundException( $"No artwork file named '{filename}' under {ArtworkRoot}.", filename );
	}

	/// <summary> All art is copied next to the app as artwork\{folder}\{file} (see the csproj). </summary>
	static string ArtworkRoot => Path.Combine( AppContext.BaseDirectory, "artwork" );

	/// <summary> Every art file, by file name alone; names are unique across the artwork folders. </summary>
	static readonly Lazy<Dictionary<string, string>> _artFiles = new( () => Directory.Exists( ArtworkRoot )
		? Directory.EnumerateFiles( ArtworkRoot, "*", SearchOption.AllDirectories ).ToDictionary( f => Path.GetFileName( f ), StringComparer.OrdinalIgnoreCase )
		: new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase ) );

	static bool TryArtPath( string filename, out string path ) => _artFiles.Value.TryGetValue( filename, out path! );

	/// <summary>
	/// Uses the files in <paramref name="folder"/> (any subfolder) instead of same-named files in artwork\.
	/// ArtGen --new-art uses this to preview replacement art from artwork-new\ without touching artwork\.
	/// </summary>
	public static void UseArtOverride( string folder ) {
		foreach(string file in Directory.EnumerateFiles( folder, "*", SearchOption.AllDirectories ))
			_artFiles.Value[Path.GetFileName( file )] = file;
	}

	/// <summary> Reads the file into memory, so it isn't locked and can be replaced while the app runs. </summary>
	static Bitmap LoadArt( string path ) => new Bitmap( new MemoryStream( File.ReadAllBytes( path ) ) );

	#endregion Artwork files

	static string? ToResource( Img image ) => image switch {

		Img.Starlight_AssignElement => "icon_assign_element.png",

		Img.CardPlay      => "icon_card_play.png",
		Img.CardPlayPlusN => "icon_card_bonus_play.png",
		Img.GainCard      => "icon_card_gain_one.png",
		Img.ImpendingCard => "icon_card_impending.png",
		Img.Discard1      => "icon_card_discard_one.png",
		Img.Discard2      => "icon_card_discard_two.png",


		Img.Reclaim1 => "icon_reclaim_one.png",
		Img.ReclaimAll => "icon_reclaim_all.png",
		Img.ReclaimHalf => "icon_reclaim_half.png",
		Img.PlusOneRange => "icon_plus_one_range.png",
		Img.Deck_Major => "icon_major.png",
		Img.MovePresence => "icon_move_presence.png",

		Img.Pushfromocean => "icon_push_from_ocean.png",
		Img.GatherToOcean => "icon_gather_to_ocean.png",
		Img.Damage_2 => "icon_damage_two.png",
		Img.Oneenergyfire => "icon_one_energy_fire.png",

		Img.Land_Gather_Beasts  => "icon_land_gather_beasts.png",
		Img.Land_Gather_Blight  => "icon_land_gather_blight.png",
		Img.Land_Gather_Dahan   => "icon_land_gather_dahan.png",
		Img.Land_Push_Town_City => "icon_land_push_town_city.png",
		Img.Land_Push_Incarna   => "icon_land_push_incarna.png",
		Img.Land_Push_Dahan     => "icon_land_push_dahan.png",

		Img.GainEnergyEqualToCardPlays => "icon_gain_energy_equal_to_card_plays.png",
		Img.RangeArrow => "icon_range.png",
		Img.MoveArrow => "icon_move.png",

		Img.Stone_Minor => "icon_minor.png",
		Img.ShiftingMemory_PrepareEl => "icon_prepare_element.png",
		Img.ShiftingMemory_Discard2Prep => "icon_discard_elements_for_card_play.png",
		Img.Starlight_GrowthOption1 => "icon_starlight_option_one.png",
		Img.Starlight_GrowthOption2 => "icon_starlight_option_two.png",
		Img.Starlight_GrowthOption3 => "icon_starlight_option_three.png",
		Img.Starlight_GrowthOption4 => "icon_starlight_option_four.png",
		Img.FracturedDays_Gain2Time => "icon_gain_two_time.png",
		Img.FracturedDays_Gain1Timex2 => "icon_gain_one_time_twice.png",
		Img.FracturedDays_Gain1Timex3 => "icon_gain_one_time_thrice.png",
		Img.FracturedDays_DrawDtnw => "icon_days_that_never_were.png",


		Img.Coin         => "piece_coin.png",
		Img.Token_Sun    => "element_token_sun.png",
		Img.Token_Moon   => "element_token_moon.png",
		Img.Token_Fire   => "element_token_fire.png",
		Img.Token_Air    => "element_token_air.png",
		Img.Token_Water  => "element_token_water.png",
		Img.Token_Plant  => "element_token_plant.png",
		Img.Token_Earth  => "element_token_earth.png",
		Img.Token_Animal => "element_token_animal.png",
		Img.Token_Any    => "element_token_any.png",

		Img.City     => "piece_city.png",
		Img.Town     => "piece_town.png",
		Img.Explorer => "piece_explorer.png",
		Img.Dahan    => "piece_dahan.png",
		Img.Dahan_Solid => "piece_dahan_solid.png",
		Img.Deeps    => "piece_deeps.png",
		Img.Blight   => "piece_blight.png",
		Img.Beast    => "piece_beast.png",
		Img.Wilds    => "piece_wilds.png",
		Img.Disease  => "piece_disease.png",
		Img.Strife   => "piece_strife.png",
		Img.Badlands => "piece_badlands.png",
		Img.Vitality => "piece_vitality.png",
		Img.Quake    => "piece_quake.png",
		Img.Defend   => "piece_defend.png",
		Img.Isolate  => "piece_isolate.png",

		Img.Token_Presence => "piece_presence.png",

		Img.Icon_Sun    => "element_sun.png",
		Img.Icon_Moon   => "element_moon.png",
		Img.Icon_Fire   => "element_fire.png",
		Img.Icon_Air    => "element_air.png",
		Img.Icon_Water  => "element_water.png",
		Img.Icon_Plant  => "element_plant.png",
		Img.Icon_Earth  => "element_earth.png",
		Img.Icon_Animal => "element_animal.png",

		Img.TerrorLevel1 => "icon_terror_level_one.png",
		Img.TerrorLevel2 => "icon_terror_level_two.png",
		Img.TerrorLevel3 => "icon_terror_level_three.png",

		Img.Icon_Dahan              => "icon_dahan.png",
		Img.Icon_Invaders           => "icon_invaders.png",
		Img.Icon_Coastal            => "icon_coastal.png",
		Img.Icon_PresenceOrWilds    => "icon_wilds_or_presence.png",
		Img.Icon_NoBlight           => "icon_no_blight.png",
		Img.Icon_TownCityOrBlight   => "icon_town_city_or_blight.png",
		Img.Icon_Blight             => "icon_blight.png",
		Img.Icon_Beast              => "icon_beast.png",
		Img.Icon_Vitality           => "icon_vitality.png",
		Img.Icon_Quake              => "icon_quake.png",
		Img.Icon_Fear               => "icon_fear.png",
		Img.OpenTheWays             => "icon_open_the_ways.png",
		Img.Icon_Wilds              => "icon_wilds.png",
		Img.Icon_Fast               => "icon_fast.png",
		Img.Icon_Presence           => "icon_presence.png",
		Img.Icon_Sacredsite         => "icon_sacred_site.png",
		Img.Icon_Slow               => "icon_slow.png",
		Img.Icon_Disease            => "icon_disease.png",
		Img.Icon_Strife             => "icon_strife.png",
		Img.Icon_Badlands           => "icon_badlands.png",
		Img.Icon_DestroyedPresence  => "icon_destroyed_presence.png",
		Img.Icon_City               => "icon_city.png",
		Img.Icon_Town               => "icon_town.png",
		Img.Icon_Explorer           => "icon_explorer.png",
		Img.Icon_Checkmark          => "icon_checkmark.png",
		Img.Icon_Play               => "icon_play.png",

		Img.Icon_Sands				=> "icon_terrain_sands.png",
		Img.Icon_Mountain			=> "icon_terrain_mountain.png",
		Img.Icon_Jungle				=> "icon_terrain_jungle.png",
		Img.Icon_Wetland			=> "icon_terrain_wetland.png",
		Img.Icon_Ocean              => "icon_terrain_ocean.png",

		Img.DestroyedX              => "icon_destroyed_x.png",

		Img.Icon_Spirit             => "icon_spirit.png",

		Img.OrCurlyBefore => "icon_or_curly.png",
		Img.OrCurlyAfter => "icon_or_curly_flipped.png",

		Img.Icon_Incarna             => "icon_incarna.png",
		Img.BoDDYS_Incarna           => "incarna_boddys.png",
		Img.BoDDYS_Incarna_Empowered => "incarna_boddys_empowered.png",
		Img.EEB_Incarna              => "incarna_eeb.png",
		Img.EEB_Incarna_Empowered    => "incarna_eeb_empowered.png",
		Img.L_Incarna                => "incarna_l.png",
		Img.S_Incarna                => "incarna_s.png",
		Img.S_Incarna_Empowered      => "incarna_s_empowered.png",
		Img.Ts_Incarna               => "incarna_t.png",
		Img.TRotJ_Incarna            => "incarna_trotj.png",
		Img.TRotJ_Incarna_Empowered  => "incarna_trotj_empowered.png",
		Img.WVKD_Incarna             => "incarna_wvkd.png",
		Img.WVKD_Incarna_Empowered   => "incarna_wvkd_empowered.png",

		Img.Fear                     => "piece_fear.png",

		Img.Hourglass				=> "icon_hourglass.png",
		Img.ArtistPalette			=> "icon_artist_palette.png",
		Img.NoRange					=> "icon_no_range.png",
		Img.NoX						=> "icon_no_x.png",


	Img.Icon_EndlessDark => "icon_endless_dark.png",

		Img.None => null,
		_ => throw new System.ArgumentOutOfRangeException( nameof( image ), image.ToString() ),
	};

	readonly ImageDiskCache _cache = new ImageDiskCache();

	[GeneratedRegex( @"[\s:'\.,]+" )]
	private static partial Regex CleanupGI();

	#endregion

}


// public class RowInfo {
// 	public float EmSize;
// 	public int Width;
// 	public int Height;
// 	public Size Size => new Size(Width,Height);
// }