using SpiritIsland.Log;
using SpiritIsland.WinForms.Panels.Island;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SpiritIsland.WinForms;

/*
	== Painting / Options => Drawing & Hotspot  process ==
	1) NewDecisionArrived - parse options record which type we have
	2) Draw_Static part of island
	3) DecorateSpace => DrawRow => Record where Tokens cards, etc are located
	4) Other controls draw themselves and record location
	5) DrawHotspots => foreeach Option => Find location and draw it.
*/

public partial class IslandControl : Control {

	#region constructor / Init

	public IslandControl() {
		InitializeComponent();

		SetStyle( ControlStyles.AllPaintingInWmPaint
			| ControlStyles.UserPaint
			| ControlStyles.OptimizedDoubleBuffer
			| ControlStyles.ResizeRedraw, true
		);
		_ctx = new SharedCtx( this );
		_islandPanel = new IslandPanel( _ctx );
		_focusPanel = _islandPanel;
	}

	public void Init( GameState gameState, AdversaryConfig adversary ) {

		// Dispose old spirit tokens

		// Setup New
		_ctx.GameState = gameState;
		_ctx._spirit = gameState.Spirits.Single();
		_ctx._adversary = adversary;

		_spiritPanel = new SpiritPanel( _ctx );
		_growthPanel = new GrowthPanel( _ctx );
		_statusPanel = new StatusPanel( _ctx );

		// Cards
		_playerDeckPanels = new IPanel[_ctx._spirit.Decks.Length];
		Color[] panelColors = [Color.DarkSalmon, Color.DarkSeaGreen, Color.DarkGray, Color.SaddleBrown, Color.Bisque];
		for(int i = 0; i< _ctx._spirit.Decks.Length;++i)
			_playerDeckPanels[i] = new CardDeckPanel( _ctx, this, i, panelColors[i] );
		_drawCardPanel = new OtherCardsPanel( _ctx );
		_allPanels = [.._playerDeckPanels, _islandPanel, _spiritPanel, _growthPanel, _statusPanel, _drawCardPanel ];

		GameLayout_Invalidate();
		_regionLayout = null; // trigger setting bounds in newly created panels
	}

	#endregion constructor / Init

	#region Calc Layout

	IPanel[] _allPanels;

	// Essentially Calculated at beginning of each Paint
	RegionLayoutClass RegionLayout => _regionLayout ??= CalcLayoutFromFocusPanel();

	RegionLayoutClass CalcLayoutFromFocusPanel() {
		var regionLayout = FocusPanel.GetLayout( ClientRectangle );
		foreach(IPanel panel in _allPanels)
			panel.AssignBounds( regionLayout );
		return regionLayout;
	}

	RegionLayoutClass _regionLayout; // depends ONLY on the window/client, NOT on the game
	public Rectangle OptionBounds => RegionLayout.OptionRect;

	#endregion Calc Layout

	protected override void OnPaint( PaintEventArgs pe ) {
		base.OnPaint( pe );

		_optionRects.Clear(); // Clear this at beginning so any of the DrawX methods can add to it

		if(_ctx.GameState is null) return;

		var regionLayout = RegionLayout; // lazy-set bounds

		// =====  Panels =====
		foreach(IPanel panel in _allPanels.OrderBy(x=>x.ZIndex))
			try {
				panel.Paint( pe.Graphics );
			}
			catch(Exception e) {
				pe.Graphics.DrawString(e.ToString(),SystemFonts.DefaultFont,Brushes.Red,panel.Bounds.Location);
			}

		// Pop-ups - draw last, because they are pop-ups and should be on top.
		DrawDeckPopUp( pe.Graphics, regionLayout );
		DrawElementsPopUp( pe.Graphics, regionLayout );
//		DrawAckPopUp( pe.Graphics, regionLayout );

		if(_ctx._debug)
			regionLayout.DrawRects( pe.Graphics );

		//if(options_Ack is not null)
		//	_optionRects.Add( options_Ack, regionLayout.AckPopupRect );

		// seems to run about 11 MB
		if( 20*MB < ImageSpec.ImageCache.MemoryUsage)
			ImageSpec.ImageCache.Clear();


	}
	const int MB = 1000000;

	public void GameState_NewLogEntry( ILogEntry obj ) {
		if(obj is Log.Phase)
			Invalidate();

		if(obj is LayoutChanged)
			GameLayout_Invalidate();
	}

	void DrawElementsPopUp( Graphics graphics, RegionLayoutClass regionLayout ) {
		if(decision_Element is null) return;

		var elementOptions = decision_Element.ElementOptions;
		int count = elementOptions.Length;

		RectangleF bounds = regionLayout.ElementPopUpBounds( count );

		// recalculate this incase bounds got squished
		float actualMargin = 1 < count ? (count * bounds.Height - bounds.Width) / (count - 1) : bounds.Height * .05f;

		// Background
		graphics.FillRectangle( PopupBackgroundBrush, bounds );
		ButtonBorderStyle bs = ButtonBorderStyle.Outset;
		int borderWidth = (int)(actualMargin / 2);
		ControlPaint.DrawBorder( graphics, bounds.ToInts(),
			PopupBorderColor, borderWidth, bs,
			PopupBorderColor, borderWidth, bs,
			PopupBorderColor, borderWidth, bs,
			PopupBorderColor, borderWidth, bs
		);

		// Draw Elements
		float contentSize = bounds.Height - actualMargin * 2;
		float x = bounds.X + actualMargin;
		float y = bounds.Y + actualMargin;
		foreach(var elementOption in elementOptions) {
			RectangleF rect = new RectangleF( x, y, contentSize, contentSize );

			if(elementOption.IsFocus) {
				float lineWidth = contentSize*.05f;
				using Pen focusPen = new Pen(Color.Red, lineWidth );
				graphics.DrawLine(focusPen,rect.Left,rect.Bottom,rect.Right,rect.Bottom);
			}

			using Bitmap img = ResourceImages.Singleton.GetImg( elementOption.Item.GetTokenImg() );
			graphics.DrawImage( img, rect );
			_optionRects.Add( elementOption, rect );

			x += (contentSize + actualMargin);
		}

	}

	void DrawDeckPopUp( Graphics graphics, RegionLayoutClass regionLayout ) {
		if(decision_DeckToDrawFrom is null) return;

		// calc layout
		Rectangle bounds = regionLayout.MinorMajorDeckSelectionPopup;
		Rectangle innerDeckBounds = bounds.InflateBy( -bounds.Height / 20 );

		var cardWidth = innerDeckBounds.Height * 3 / 4;
		var minorRect = new Rectangle( innerDeckBounds.X, innerDeckBounds.Y, cardWidth, innerDeckBounds.Height );
		var majorRect = new Rectangle( innerDeckBounds.Right - cardWidth, innerDeckBounds.Y, cardWidth, innerDeckBounds.Height );

		// Hotspots
		// !! we are assuming minor is first...
		_optionRects.Add( decision_DeckToDrawFrom.Options[0], minorRect );
		_optionRects.Add( decision_DeckToDrawFrom.Options[1], majorRect );

		graphics.FillRectangle( PopupBackgroundBrush, bounds );
		using var minorImage = ResourceImages.Singleton.DeckBack( major: false );
		using var majorImage = ResourceImages.Singleton.DeckBack( major: true );
		graphics.DrawImage( minorImage, minorRect );
		graphics.DrawImage( majorImage, majorRect );
	}

//	void DrawAckPopUp( Graphics graphics, RegionLayoutClass regionLayout ) {
//		if(options_Ack is null) return;

		//using Image img = GetAckPopupImage();
		//if(img == null) return;

		//// draw img
		//_ackRect = regionLayout.AckPopupRect.FitBoth( img.Size );
		//graphics.DrawImage( img, _ackRect );

		//// Draw Ack
		//int AckHeight = (int)(regionLayout.AckPopupRect.Height*.051f);
		//Rectangle labelRect = new Rectangle(_ackRect.X+20,_ackRect.Bottom- AckHeight, _ackRect.Width-40, AckHeight );
		//graphics.FillRectangle(Brushes.White, labelRect);
		//using var font = ResourceImages.Singleton.UseGameFont(24);
		//graphics.DrawStringCenter("Acknowledge", font, Brushes.Black, labelRect);

//	}
//	Rectangle _ackRect; // holds the collapsed area

	//Bitmap GetAckPopupImage() {
	//	if(options_Ack is not null) {
	//		var item = options_Ack.Item;
	//		if(item is IFearCard fearCard)
	//			return ResourceImages.Singleton.GetFearCard( fearCard );
	//		else if(item is IBlightCard blightCard)
	//			return ResourceImages.Singleton.GetBlightCard( blightCard );
	//		else if(item is CommandBeasts cb)
	//			return ResourceImages.Singleton.GetMiscAction( cb.Name );
	//	}
	//	return null;
	//}

	protected override void OnSizeChanged( EventArgs e ) {
		base.OnSizeChanged( e );
		// Invalidate layout - when lazy-calculated, notifies Panels
		_regionLayout = null;
	}

	/// <summary>
	/// Invalidtes pieces that are Game-Dependent, then triggers Game/Window layout invalidation
	/// </summary>
	void GameLayout_Invalidate() {
		foreach(var panel in _allPanels)
			panel.OnGameLayoutChanged();
		Invalidate();
	}

	protected override void OnClick( EventArgs e ) {
		var clientCoords = PointToClient( Control.MousePosition );

		// Options not inside Panels
		IOption FindOptionUnderPoint( Point clientCoords ) => _optionRects.Keys.FirstOrDefault( key => _optionRects[key].Contains( clientCoords ) );
		IOption option = FindOptionUnderPoint( clientCoords );
		if(option != null) {
			OptionSelected?.Invoke( option );
			return;
		}

		// Options Inside panels or other generic actions
		IClickable action = GetClickableAction( clientCoords );
		if(action != null) {
			action.Click();
			return;
		}

		// Switch Panels
		if(_allPanels == null) return;
		IPanel panel = _allPanels
			.OrderByDescending(x=>x.ZIndex)
			.Where( x => x.Bounds.Contains( clientCoords ) )
			.FirstOrDefault();
		if(panel != null)
			FocusPanel = panel;
	}

	IClickable GetClickableAction( Point clientCoords ) {
		IClickable action = _allPanels
			?.Where( x => x.Bounds.Contains( clientCoords ) )
			.OrderByDescending( x=>x.ZIndex )
			.Select( x => x.GetClickableAction( clientCoords ) )
			.FirstOrDefault( x => x != null );



		//if(action == null && options_Ack is not null && _ackRect.Contains( clientCoords ))
		//	action = new GenericClickable( ()=> SelectOption(options_Ack) );

		if(action == null){
			IOption option = _optionRects.Keys.FirstOrDefault( key => _optionRects[key].Contains( clientCoords ) );
			if(option != null)
				action = new GenericClickable( () => SelectOption(option) );
		}

		return action;
	}

	protected override void OnMouseMove( MouseEventArgs e ) {
		base.OnMouseMove( e );

		Point clientCoords = this.PointToClient( Control.MousePosition );
		bool inCircle = GetClickableAction( clientCoords ) != null;

		Cursor = inCircle ? Cursors.Hand : Cursors.Default;

	}

	#region User Action Events - Notify main form

	public event Action<IOption> OptionSelected;

	/// <summary>
	/// Callback for when an option is Selected
	/// </summary>
	public void SelectOption( IOption option ) {

		if( HandleMovePart( ref option ) ) return;

		OptionSelected?.Invoke( option );
	}

	#endregion

	/// <summary>
	/// If this is a move, captures it and replaces Decision with Step 1 - Select Source
	/// </summary>
	void SetupNewMove( ref IDecision decision ) {

		_moveOptions = null;
		if(decision is not A.MoveDecision) return;

		_moveOptions = decision.Options.OfType<Move>().ToArray();
		_moveIsOptional = decision.Options.Any( x => x == TextOption.Done );
		_moveSource = null;

		// Swap out Move for Part 1:Select-Source
		var st = new A.SpaceTokenDecision(
			decision.Prompt,
			_moveOptions.Select( s => (SpaceToken)s.Source ).Distinct(),
			_moveIsOptional ? Present.Done : Present.Always
		);
		var destinations = _moveOptions.Select(s=>(Space)s.Destination).Distinct().ToArray();
		if(destinations.Length==1)
			st.PointArrowTo( destinations[0].SpaceSpec );
		decision = st;

	}

	bool HandleMovePart( ref IOption option ) {
	
		if(_moveOptions is null) return false;

		// Is Part 1 => Setup Part 2
		if(option is SpaceToken source) {
			// If only 1 destination - Auto-select it now (can't use Present.AutoSelectSingle because that is Engine-Side)
			Space[] destinationOptions = _moveOptions.Where( s => s.Source == source ).Select( s => (Space)s.Destination ).Distinct().ToArray();
			if(destinationOptions.Length == 1) {
				option = _moveOptions.Single( s => s.Source == source && s.Destination == destinationOptions[0] );
				return false;
			}

			// Setup TO choice
			_moveSource = source;
			Move[] saveMoves = _moveOptions; // save
			OptionProvider_OptionsChanged( 
				new A.SpaceDecision( 
					"Move to", 
					destinationOptions, 
					Present.AutoSelectSingle // Is they selected a source, make don't let them cancel.  (this will be different when dragging)
				)
				.ComingFrom(source.Space)
				.ShowTokenLocation(source.Token)
			);
			_moveOptions = saveMoves; // restore

			return true;
		} 

		// Is Part 2 => return Move
		if(option is SpaceSpec destination)
			option = _moveOptions.Single( s => s.Source == _moveSource && ((Space)s.Destination).SpaceSpec == destination );

		return false;
	}

	Move[] _moveOptions;
	bool _moveIsOptional;
	SpaceToken _moveSource;

	/// <summary>
	/// Loads Options when a new Decision os presented
	/// </summary>
	public void OptionProvider_OptionsChanged( IDecision decision ) {

		SetupNewMove( ref decision );

		foreach(var panel in _allPanels)
			panel.ActivateOptions( decision );

		// Find panel that has the max # of options and set as Focus
		FocusPanel = _allPanels
			.OrderByDescending( x => x.OptionCount )
			.ThenBy( x => x.ZIndex )  // If no option, use background
			.First();

		// !!! Buttonize Pop-ups - need to add dynamically and be able to remove themselves when done/clicked
		// options_Ack = decision.Options.OfType<Acknowledgement>().FirstOrDefault();

		// !!! ADD Special Rules (Spirit) button click - BTN needs to handle its own Click event
		// !!! ADD Adversary Button click - BTN needs to handle its own Click event

		// Dialog Style Popup where multiple buttons are on a common background, and only draw when active.
		decision_DeckToDrawFrom = decision as A.TypedDecision<PowerType>;
		decision_Element = decision as An.Element;

		Invalidate();
	}

	IPanel FocusPanel {
		get => _focusPanel;
		set {
			if(_focusPanel == value) return; // no change
			_focusPanel = value;
			foreach(IPanel p in _allPanels) p.HasFocus = p == _focusPanel;
			InvaldateLayout();
			Invalidate();
		}
	}

	void InvaldateLayout() => _regionLayout = null; IPanel _focusPanel;

	#region private Misc fields

	// Stores the locations of ALL SpaceTokens (invaders, dahan, presence, wilds, disease, beast, etx)
	// When we are presented with a decision, the location of each option is pulled from here
	// and added to the HotSpots.
	readonly Dictionary<IOption, RectangleF> _optionRects = [];

	readonly SharedCtx _ctx;
	readonly IslandPanel _islandPanel;

	IPanel[] _playerDeckPanels;
	IPanel _drawCardPanel = new NullPanel();

	// IPanel _cardPanel = new NullPanel();
	IPanel _spiritPanel = new NullPanel();
	IPanel _growthPanel = new NullPanel();
	IPanel _statusPanel = new NullPanel();

	A.TypedDecision<PowerType> decision_DeckToDrawFrom;
	An.Element decision_Element;

	#endregion

	#region Color & Appearance

	// Fill / Background
	static Color PopupBorderColor => Color.DarkGray;
	static Brush PopupBackgroundBrush => Brushes.DarkGray;

	#endregion

	[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Visible)]
	public bool Debug {
		get { return _ctx._debug; }
		set { _ctx._debug = value; Invalidate(); }
	}

}

public class SharedCtx( IslandControl control ) {

	readonly IslandControl _control = control;
	public GameState GameState;

	public Spirit _spirit;
	public void SelectOption( IOption option ) => _control.SelectOption( option );
	public void Invalidate() => _control.Invalidate();

	public bool _debug;

	public AdversaryConfig _adversary;

}
