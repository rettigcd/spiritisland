namespace SpiritIsland.Maui;

static public class Img_Extensions {

	public static ImageSource ImgSource( this Img img ) {

		string filename = img switch {
			Img.Dahan    => "piece_dahan.png",
			Img.Town     => "piece_town.png",
			Img.City     => "piece_city.png",
			Img.Explorer => "piece_explorer.png",
			Img.Blight   => "piece_blight.png",
			Img.Disease  => "piece_disease.png",
			Img.Beast    => "piece_beast.png",
			Img.Vitality => "piece_vitality.png",
			Img.Deeps    => "piece_deeps.png",
			Img.Badlands => "piece_badlands.png",
			Img.Wilds    => "piece_wilds.png",
			Img.Defend   => "piece_defend.png",
			Img.Isolate  => "piece_isolate.png",

			// Elements
			Img.Icon_Air     => "element_air.png",
			Img.Icon_Animal  => "element_animal.png",
			Img.Icon_Earth   => "element_earth.png",
			Img.Icon_Fire    => "element_fire.png",
			Img.Icon_Moon    => "element_moon.png",
			Img.Icon_Plant   => "element_plant.png",
			Img.Icon_Sun     => "element_sun.png",
			Img.Icon_Water   => "element_water.png",

			Img.Token_Air    => "element_token_air.png",
			Img.Token_Animal => "element_token_animal.png",
			Img.Token_Earth  => "element_token_earth.png",
			Img.Token_Fire   => "element_token_fire.png",
			Img.Token_Moon   => "element_token_moon.png",
			Img.Token_Plant  => "element_token_plant.png",
			Img.Token_Sun    => "element_token_sun.png",
			Img.Token_Water  => "element_token_water.png",

			// Terrain
			Img.Icon_Ocean   => "icon_terrain_ocean.png",
			Img.Icon_Mountain=> "icon_terrain_mountain.png",
			Img.Icon_Wetland => "icon_terrain_wetland.png",
			Img.Icon_Sands   => "icon_terrain_sands.png",
			Img.Icon_Jungle  => "icon_terrain_jungle.png",

			Img.Token_Any => "element_token_any.png",
			_ => "piece_vitality.png" // ERROR - see if this ever happens.
		};
		return ImageCache.FromFile( filename );
	}

}
