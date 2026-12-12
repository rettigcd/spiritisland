#nullable enable
namespace SpiritIsland;

public sealed class PowerCard : IPowerActionFactory {

	#region static Factories

	static public PowerCard For(Type type) => _byType.GetOrAdd( type, t => ForDecorated( t.GetMethods(BindingFlags.Public | BindingFlags.Static)
			.Where(m => m.GetCustomAttributes<CardAttribute>().Count() == 1)
			.VerboseSingle($"PowerCard {t.Name} missing static method with SpiritCard, MinorCard or MajorCard attribute") ) );
	static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, PowerCard> _byType = new();

	static public PowerCard ForDecorated(Func<TargetSpaceCtx,Task> asyncAction){ return ForDecorated(asyncAction.Method); }
	static public PowerCard ForDecorated(Func<TargetSpiritCtx,Task> asyncAction){ return ForDecorated(asyncAction.Method); }
	static public PowerCard ForDecorated(Func<Spirit, Task> asyncAction) { return ForDecorated(asyncAction.Method); }


	/// <remarks>
	/// One card per method, made once: a card is immutable (see <see cref="ToJson"/>), and a restored game already gets the
	/// shared instance by title from PowerCardRegistry. Every game builds every card, and reading their attributes by
	/// reflection was most of the cost of building a game (the self-play search builds thousands).
	/// </remarks>
	static PowerCard ForDecorated(MethodInfo method) => _cards.GetOrAdd( method, Build );
	static readonly System.Collections.Concurrent.ConcurrentDictionary<MethodInfo, PowerCard> _cards = new();

	static PowerCard Build(MethodInfo method) {
		var name = method.DeclaringType!.Name;
		var ctxFactory = method.GetCustomAttributes<GeneratesContextAttribute>().First();
		if( ctxFactory is TargetSpaceAttribute tsa )
			tsa.Preselect = method.GetCustomAttribute<PreselectAttribute>();
		var cardDetails = method.GetCustomAttributes<CardAttribute>().VerboseSingle("Couldn't find CardAttribute on PowerCard targeting a space");
		SpeedAttribute speed = method.GetCustomAttribute<SpeedAttribute>(false) ?? throw new InvalidOperationException("Missing Speed attribute for " + name);
		var repeater    = method.GetCustomAttribute<RepeatAttribute>();
		var instructions = method.GetCustomAttribute<InstructionsAttribute>(false)?.Text ?? throw new InvalidOperationException("Missing Instructions attribute for " + name);
		var artist = method.GetCustomAttribute<ArtistAttribute>(false)?.Artist ?? throw new InvalidOperationException("Missing Artist attribute for " + name);
		return new PowerCard( method, ctxFactory, cardDetails, speed, repeater, instructions, artist );
	}

	#endregion static Factories

	#region constructor

	PowerCard( 
		MethodBase methodBase, 
		ITargetCtxFactory targetCtxFactory,  // Range, Filter, Land/Spirit
		IDisplayCardDetails cardDetails,     // Name, Cost, Elements, Card/Innate
		IDisplaySpeedBehaviour speed,        // Speed (and speed behavior)
		IHaveARepeater? repeater,
		string instructions,
		string artist
	) {
		_methodBase = methodBase;
		_targetCtxFactory = targetCtxFactory;
		_cardDetails = cardDetails;
		_speed = speed;
		_repeatHolder = repeater;
		Instructions = instructions;
		Artist = artist;
	}

	#endregion

	string IOption.Text   => $"{Title} ${Cost} ({Speed})";
	public string Title   => _cardDetails.Name;
	public Phase Speed    => _speed.DisplaySpeed;

	// These are only used for drawing the cards.
	public string Instructions { get; }
	public string Artist { get; }
	public Type DeclaringType => _methodBase.DeclaringType!;
	Task InvokeOnObjectCtx(object ctx) => (Task)_methodBase.Invoke(null, [ctx])!;

	public string TargetFilter => _targetCtxFactory.TargetFilterName;
	/// <summary> Used by PowerCardImageManager to draw the range-text on the card. </summary>
	public string RangeText => _targetCtxFactory.RangeText;

	public int Cost            => _cardDetails.Cost;
	public CountDictionary<Element> Elements  => _cardDetails.Elements;
	public PowerType PowerType => _cardDetails.PowerType;

	public LandOrSpirit LandOrSpirit => _targetCtxFactory.LandOrSpirit;

	/// <summary> Whether <see cref="GetTargetSpaceOptions"/> can say where this card could target without asking anything (it targets a land in the usual way). </summary>
	public bool CanPreviewTargets => _targetCtxFactory is TargetSpaceAttribute tsa ? tsa.CanPreviewTargets : _targetCtxFactory is AnySpiritAttribute;

	/// <summary> The spirits this card could target right now; null if it targets a land. </summary>
	public Spirit[]? GetTargetSpirits( Spirit self ) => _targetCtxFactory is AnySpiritAttribute any ? any.GetTargetSpirits( self ) : null;

	/// <summary> Lands this card could target right now (see TargetSpaceAttribute.GetTargetOptions); null if it targets a Spirit. </summary>
	public async Task<Space[]?> GetTargetSpaceOptions( Spirit self )
		=> _targetCtxFactory is TargetSpaceAttribute tsa ? await tsa.GetTargetOptions( self ) : null;

	public bool CouldActivateDuring( Phase requestSpeed, Spirit spirit )
		=> _speed.CouldBeActiveFor(requestSpeed,spirit);

	public async Task ActivateAsync( Spirit self ) {
		// Don't check speed here.  Slow card may have been made fast (Lightning's Swift Strike)

		await ActivateInnerAsync( self );
		if(_repeatHolder != null) {
			var repeater = _repeatHolder.GetRepeater();
			while(await repeater.ShouldRepeat( self )) {
				await using var anotherScope = await ActionScope.StartSpiritAction(ActionCategory.Spirit_Power,self);
				await ActivateInnerAsync( self );
			}
		}

	}


	async Task ActivateInnerAsync( Spirit self ) {
		object? target = await _targetCtxFactory.GetTargetCtx(Title, self);
		if( target is not null )
			await InvokeOnObjectCtx(target);
	}

	/// <remarks>Called directly from Let's See What Happens with special ContextBehavior</remarks>
	public Task InvokeOn( TargetSpaceCtx ctx ) {
		return _targetCtxFactory.LandOrSpirit == LandOrSpirit.Land
			? InvokeOnObjectCtx( ctx )
			: throw new InvalidOperationException( "Cannot invoke spirit-based PowerCard using TargetSpaceCtx" );
	}

	#region private

	readonly IDisplaySpeedBehaviour _speed;
	readonly IDisplayCardDetails _cardDetails;
	readonly MethodBase _methodBase;
	readonly IHaveARepeater? _repeatHolder;

	#endregion

	#region Json

	/// <summary> PowerCard is fully immutable (every field is readonly, set only via ForDecorated) -
	/// `Title` alone is the whole identity, no per-instance state to capture. Title is unique across the
	/// entire card pool (Major, Minor, and every spirit's own Spirit-type cards share one
	/// PowerCardRegistry), so PowerType doesn't need to travel alongside it. </summary>
	public JsonNode ToJson() => Title;

	#endregion Json

	readonly ITargetCtxFactory _targetCtxFactory;

}
