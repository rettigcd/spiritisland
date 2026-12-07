namespace SpiritIsland.Maui;

/// <summary>
/// Only shows the Token, but must know its location to generate the correct input command.
/// </summary>
public class TokenLocationModel : ObservableModel, IOptionModel {

	#region Control-facing Observable Properties

	// Display the Token
	public int Count                  { get => _count;       private set => SetProp(ref _count, value);      } int _count;
	public bool IsSacredSite          { get => _isSS;        private set => SetProp(ref _isSS, value);       } bool _isSS;

	public int StrifeCount            { get; }
	public ImageSource TokenImage     { get; }
	public string Damage              { get; }

	// NOT used by TokenLocationView but IS USED by collection in SpiritPanel
	public ImageSource? TrackImage { get; }

	#endregion Control-facing Observable Properties

	#region OptionView imp

	public OptionState State { 
		get => _state; 
		set { SetProp(ref _state, value); InputTransparent = value == OptionState.Default; }
		} OptionState _state = OptionState.Default;

	public bool InputTransparent { 
		get=>_inputTransparent; 
		private set => SetProp(ref _inputTransparent, value);
	} bool _inputTransparent = true;

	public IOption Option => TokenLocation;

	public Action<IOption,bool>? SelectOptionCallback { set; get; }

	public void Select(bool submit=false) => SelectOptionCallback?.Invoke(Option, submit);

	#endregion

	#region constructor

	public TokenLocationModel(ITokenLocation tokenOn) {
		ArgumentNullException.ThrowIfNull(tokenOn, nameof(tokenOn));
		TokenLocation = tokenOn;

		// Separate Strife
		var token = tokenOn.Token;
		if ( token is HumanToken ht ) {
			StrifeCount = ht.StrifeCount;
			TokenImage = GetImgImage(ht.Img);
		} else
			TokenImage = token is SpiritPresenceToken presenceToken
				? ImageCache.FromFile("presence_" + presenceToken.Self.SpiritName.ToResourceName(".png"))
				: GetImgImage(token.Img);
		Damage = tokenOn.Token.Badge;

		// Not used by the TokenLocationView, but IS used by collection in the SpiritPanel
		if(tokenOn.Location is Track track)
			TrackImage = ImageCache.FromFile("track_" + track.Code.ToResourceName(".png"));

		RefreshCountAndSS();
	}

	#endregion constructor

	public void RefreshCountAndSS() {
		Count = TokenLocation.Count;
		IsSacredSite = TokenLocation.IsSacredSite;
	}

	#region private static ImageSource

	static ImageSource GetImgImage(Img img) {
		string filename = img switch {
			Img.Dahan => "piece_dahan.png",
			Img.Town => "piece_town.png",
			Img.City => "piece_city.png",
			Img.Explorer => "piece_explorer.png",
			Img.Blight => "piece_blight.png",
			Img.Disease => "piece_disease.png",
			Img.Beast => "piece_beast.png",
			Img.Vitality => "piece_vitality.png",
			Img.Deeps => "piece_deeps.png",
			Img.Badlands => "piece_badlands.png",
			Img.Isolate => "piece_isolate.png",
			Img.Wilds => "piece_wilds.png",
			Img.Defend => "piece_defend.png",
			Img.Token_Any => "element_token_any.png",

			// incarna
			Img.BoDDYS_Incarna           => "incarna_boddys.png",
			Img.BoDDYS_Incarna_Empowered => "incarna_boddys_empowered.png",
			Img.EEB_Incarna              => "incarna_eeb.png",
			Img.EEB_Incarna_Empowered    => "incarna_eeb_empowered.png",
			Img.L_Incarna                => "incarna_l.png",
			Img.S_Incarna                => "incarna_s.png",
			Img.S_Incarna_Empowered      => "incarna_s_empowered.png",
			Img.TRotJ_Incarna            => "incarna_trotj.png",
			Img.TRotJ_Incarna_Empowered  => "incarna_trotj_empowered.png",
			Img.Ts_Incarna                => "incarna_t.png",
			Img.WVKD_Incarna             => "incarna_wvkd.png",
			Img.WVKD_Incarna_Empowered   => "incarna_wvkd_empowered.png",

			Img.Dahan_Solid              => "piece_dahan_solid.png",

			_ => "piece_vitality.png" // ERROR - see if this ever happens.
		};
		return ImageCache.FromFile(filename);
	}

	#endregion private static ImageSource

	public readonly ITokenLocation TokenLocation;
}


