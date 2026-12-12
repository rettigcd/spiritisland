namespace SpiritIsland.Web.View;

// Plain records only - no web types - so the projection can move into a library if the engine ever runs in the browser.

/// <summary> What a request returns: where the game is and what to answer next. </summary>
/// <param name="CheckpointVersion">Send this back with the next request; a request made against an older one is stale.</param>
/// <param name="Picks">The picks made since that checkpoint (the action in progress). The client replaces its own list with this one.</param>
/// <param name="StaticVersion">The client fetches the static view again when this differs from the one it holds.</param>
/// <param name="Decision">Null when the game is over.</param>
/// <param name="Result">Set when the game is over.</param>
/// <param name="Log">What has happened, oldest first: the most recent lines only.</param>
/// <param name="LockedPicks">How many of <paramref name="Picks"/> (from the first) drew power cards the player has seen: they can't be undone.</param>
/// <param name="Note">Something to tell the player about this answer: that picks they tried to undo drew cards, so were kept.</param>
/// <param name="CanRewind">True when the game can go back to the start of the previous action.</param>
public record OracleResponse( string GameId, int CheckpointVersion, string[] Picks, string StaticVersion, GameView View, DecisionView? Decision, ResultView? Result, LogLineView[] Log,
	int LockedPicks = 0, string? Note = null, bool CanRewind = false );

/// <summary> One line of the game log. </summary>
/// <param name="Kind">What sort of thing it is, for colouring: "phase", "invaders", "fear-blight", "bad", "move", "other",
/// or "choice" (a prompt and what was picked: "Select Growth: Reclaim All").</param>
/// <param name="Move">Set when the line is a piece moving, so a client can show it.</param>
/// <param name="Invader">Set when the line is something the invaders did in one land.</param>
/// <param name="Notice">Set when the line is something the players must be shown and acknowledge.</param>
public record LogLineView( string Kind, string Text, LogMoveView? Move = null, LogInvaderView? Invader = null, LogNoticeView? Notice = null );

/// <summary> Something every player is shown in a dialog and must acknowledge: a fear card, the island being blighted, Command the Beasts. </summary>
/// <param name="Title">The notice in words, with <paramref name="Body"/>; a client that can draw <paramref name="Fear"/> or <paramref name="Blight"/> shows the card instead.</param>
/// <param name="Fear">Set when the notice is a fear card being revealed.</param>
/// <param name="Blight">Set when the notice is the island being blighted.</param>
/// <param name="CommandTheBeasts">Set when the notice is a Command the Beasts card coming into play: its stage (2 or 3).</param>
public record LogNoticeView( string Title, string Body, FearCardView? Fear = null, BlightCardView? Blight = null, int? CommandTheBeasts = null );

/// <summary> A fear card, to draw as the card (as the desktop apps do). </summary>
/// <param name="Levels">What the card does at terror level 1, 2 and 3.</param>
/// <param name="ActiveLevel">The terror level it is resolved at; null when the card is only being shown (all of it applies as written).</param>
public record FearCardView( string Name, string[] Levels, int? ActiveLevel );

/// <summary> A blight card's flipped side, to draw as the card (as the desktop apps do). </summary>
/// <param name="Description">What the card does.</param>
/// <param name="BlightPerPlayer">The blight put on the card when it is flipped, for each player.</param>
/// <param name="StillHealthy">A "still healthy" card: when its blight runs out a new blight card is drawn instead of the players losing.</param>
public record BlightCardView( string Name, string Description, int BlightPerPlayer, bool StillHealthy );

/// <param name="Image">The piece's picture, as in <see cref="TokenView.Image"/>.</param>
/// <param name="From">The land it left; null when it did not come from the island (a presence track, say).</param>
/// <param name="To">The land it arrived in; null when it did not go to one.</param>
public record LogMoveView( string Image, string? From, string? To, int Count );

/// <param name="Action">"explore", "build" or "ravage".</param>
/// <param name="Source">For an explore, the land the Explorer came from (the Ocean, or a land with a Town or City); null when not known.</param>
public record LogInvaderView( string Action, string Space, string? Source = null );

/// <summary>
/// Everything a player may see of the game right now. Built by <see cref="GameViewBuilder"/>, which never reads what is
/// hidden (invader deck order, face-down fear cards, the unflipped blight card): only counts of those are here.
/// </summary>
/// <param name="ViewerSpiritId">Which of <paramref name="Spirits"/> belongs to the person looking.</param>
public record GameView(
	int Round, string Phase,
	FearView Fear, BlightView Blight, InvadersView Invaders,
	string ViewerSpiritId, SpiritView[] Spirits,
	SpaceView[] Spaces );

/// <param name="EarnedCardsPending">Fear cards earned and waiting face down for the next Invader Phase.</param>
/// <param name="CardsToNextTerrorLevel">How many more cards must be earned for the terror level to go up (at level 3, for the fear victory).</param>
public record FearView( int TerrorLevel, int FearPool, int FearPoolMax, int FacedownCardsRemaining, int EarnedCardsPending, int CardsToNextTerrorLevel );

/// <param name="Card">Null until the card flips: it is set up healthy side up without looking at the back.</param>
/// <param name="Flipped">The flipped card, drawn as a card; null while the island is healthy.</param>
public record BlightView( bool CardFlipped, string? Card, string? BlightedIslandEffect, int BlightRemainingOnCard, BlightCardView? Flipped = null );

/// <summary>
/// The invader slots with their cards, and the discard pile. The deck's order and contents stay hidden.
/// There is no Explore slot: the card is flipped in the Invader Phase's Explore step and moves to Build as the cards advance at
/// the end of that phase, so a player first sees it as the Build card (and the log says what was explored). The engine draws the
/// next card into the Explore slot as soon as the cards advance, so that card is not sent.
/// </summary>
/// <param name="Slots">In the order the cards pass through them, last first: Ravage, then Build (England's High Immigration comes before Ravage).</param>
/// <param name="Discards">The cards that have been through every slot, oldest first.</param>
/// <param name="UnrevealedCount">The cards no player has seen: the deck, and the card waiting to be flipped for Explore.</param>
/// <param name="NextStage">The stage of the next card to be explored, printed on its back (null when the deck is used up).</param>
public record InvadersView( InvaderSlotView[] Slots, InvaderCardView[] Discards, int UnrevealedCount, int? NextStage );

/// <param name="Label">The slot's name: "Ravage", "Build", "High Immigration".</param>
public record InvaderSlotView( string Label, InvaderCardView[] Cards );

/// <param name="Code">The card's text: "M", "J+S", "Coastal", or "2W" for a stage 2 card that triggers escalation.</param>
public record InvaderCardView( string Code, int Stage );

/// <param name="Id">The spirit's name.</param>
/// <param name="Elements">A one-line summary of the elements this turn.</param>
/// <param name="GrowthGroupsUsed">The growth groups already used this turn, as their text.</param>
public record SpiritView(
	string Id, string Name, int Energy, string Elements,
	PresenceView Presence, string[] GrowthGroupsUsed,
	CardView[] Hand, CardView[] InPlay, CardView[] Discard,
	InnateView[] Innates );

/// <param name="Energy">Which slots of the energy track are revealed.</param>
/// <param name="CardPlays">Which slots of the card-play track are revealed.</param>
/// <param name="SacredSites">The lands with 2 or more presence, by space id.</param>
public record PresenceView( TrackView Energy, TrackView CardPlays, int EnergyPerTurn, int CardPlaysPerTurn, int Destroyed, string[] SacredSites );

/// <param name="Revealed">Indexes into the track's slots (listed in the static view) of the slots that are revealed.</param>
public record TrackView( int[] Revealed );

/// <param name="Id">The card's title, unique within a spirit.</param>
/// <param name="Range">How far from where it is used it can target, as printed on the card ("1", "-" for a spirit).</param>
/// <param name="Target">What it can target, as printed on the card ("Any", "Jungle/Wetland", ...).</param>
/// <param name="Instructions">What the card does.</param>
/// <param name="Artist">Who painted the card's picture (artwork/powers/{Name}.png), credited on the card.</param>
public record CardView( string Id, string Name, int Cost, string Speed, string Elements, string Range, string Target, string Instructions, string Artist );

/// <param name="TierStatus">For each tier, whether this turn's elements meet it.</param>
public record InnateView( string Name, string[] TierStatus );

/// <param name="Id">The space's label.</param>
public record SpaceView( string Id, TokenView[] Tokens );

/// <param name="Id">The token's text, unique among the tokens on its space.</param>
/// <param name="Image">Which picture to draw: the token's image, or "Presence:" and the spirit's name for presence.</param>
/// <param name="Badge">1 or 2 letters shown on the token (damage, variety).</param>
/// <param name="X">Where to draw it, in the same board coordinates as the space's corners.</param>
public record TokenView( string Id, string Image, string Label, int Count, string Badge, int Strife, bool SacredSite, double X, double Y );

/// <param name="Details">The prompt's packed-in numbers spelled out, when it has any (see <see cref="PromptDetails"/>).</param>
public record DecisionView( string Prompt, OptionView[] Options, string? Details = null );

/// <param name="Id">The option's text, made unique within its decision. This is what a pick sends.</param>
/// <param name="Target">What on the board or in a panel this option is, so the client can highlight it.</param>
/// <param name="Card">When the option is a power card (choosing one to gain, play or forget), the card, so its text can be read before choosing.</param>
public record OptionView( string Id, string Label, OptionTarget Target, CardView? Card = null );

/// <summary>
/// What an option points at. One record with a <paramref name="Kind"/> and the fields that kind uses, not a class
/// hierarchy, so it maps cleanly to OpenAPI and TypeScript. Kinds and their fields:
/// "space" (Space), "spaceToken" (Space, Token), "trackPresence" (Spirit, Track, Slot: presence sitting on a track slot),
/// "move" (a token going somewhere: the source's fields - Space and Token, or Spirit, Track and Slot for presence leaving
/// a track, or just Spirit for presence coming back from the destroyed pile - plus ToSpace, the destination, which is
/// empty when it isn't a space),
/// "track" (Spirit, Track, Slot: a slot to reveal or return), "destroyedPresence" (Spirit), "card" (Spirit, Card),
/// "innate" (Spirit, Card),
/// "growth" (Spirit, Group, Action: one of the actions of the spirit's growth groups, as the static view lists them),
/// "act" (an action together with what it targets: the action's own fields - Spirit and Card for a card or an innate power, or
/// Spirit, Group and Action for a growth action - plus ToSpace, a land it targets, or ToSpirit, a spirit it targets),
/// "action" (an action to resolve with nothing to point at: use the label),
/// "element" (Element: an element to gain, among those on offer),
/// "deck" (Deck: the Minor or the Major power card deck, to draw from),
/// "other" (Done, a choice with no picture).
/// </summary>
/// <param name="Space">A space id (its label). For a move, the space the token is leaving.</param>
/// <param name="Token">A token id: the token's text, as in <see cref="TokenView.Id"/>.</param>
/// <param name="Spirit">A spirit id, for what belongs to a spirit.</param>
/// <param name="Card">A card's or innate power's title.</param>
/// <param name="Track">"energy" or "cardPlays".</param>
/// <param name="Slot">Index into that track's slots (listed in the static view).</param>
/// <param name="ToSpace">For a move, the space id of the destination; for an act, the land it targets.</param>
/// <param name="Group">For growth, the index of the growth group (in the static view's GrowthGroups).</param>
/// <param name="Action">For growth, the index of the action within that group's Actions.</param>
/// <param name="ToSpirit">For an act, the id of the spirit it targets.</param>
/// <param name="Element">For an "element" option (a choice of an element to gain), its name: "Sun", "Moon", "Fire", "Air", "Water", "Earth", "Plant", "Animal" or "Any".</param>
/// <param name="Deck">For a "deck" option (which deck to draw a power card from), "Minor" or "Major".</param>
/// <param name="Use">For a card, what choosing it does with it (the engine's CardUse): "Play", "AddToHand", "Reclaim", "Forget", "Discard", "Repeat", "Gift", "Impend" or "Accept".</param>
public record OptionTarget( string Kind, string? Space = null, string? Token = null, string? Spirit = null, string? Card = null, string? Track = null, int? Slot = null, string? ToSpace = null, int? Group = null, int? Action = null, string? ToSpirit = null, string? Use = null, string? Element = null, string? Deck = null );

public record ResultView( string Outcome, string Cause );

/// <summary> Setup choices for a new game. </summary>
/// <param name="Aspects">Each spirit that has aspects, with their names (a spirit without aspects is not listed).</param>
/// <param name="AspectConflicts">The aspects that cannot be taken together.</param>
/// <param name="AdversaryInfo">Each adversary's rules: its loss condition and what each level adds.</param>
public record SetupOptions( string[] Spirits, string[] Boards, Dictionary<string, int[]> Adversaries, Dictionary<string, string[]> Aspects, Dictionary<string, Dictionary<string, string[]>> AspectConflicts, Dictionary<string, AdversaryInfoView> AdversaryInfo );

/// <summary> An adversary's rules. Playing at a level means its escalation (level 0) and every level up to it apply. </summary>
/// <param name="LossCondition">An extra way to lose, if the adversary has one.</param>
public record AdversaryInfoView( string? LossCondition, AdversaryLevelView[] Levels );

/// <param name="Level">0 is the escalation, which applies at every level.</param>
/// <param name="Difficulty">The game's difficulty when this is the highest level played.</param>
/// <param name="Title">The rule's name, such as "Indentured Servants".</param>
/// <param name="FearCards">The fear cards at terror level 1, 2 and 3 when this is the highest level played.</param>
public record AdversaryLevelView( int Level, int Difficulty, string Title, string Description, int[] FearCards );

/// <summary> The oracle call: the checkpoint the client built on and the picks it has made since. </summary>
public record DecideRequest( int CheckpointVersion, string[] Picks );

/// <summary> Go back to the start of the previous action; <paramref name="CheckpointVersion"/> is the one the client is looking at. </summary>
public record RewindRequest( int CheckpointVersion );

public record ErrorView( string Error );

/// <summary>
/// What rarely changes during a game: the island's geometry, the setup, and each spirit's tracks, growth and innate powers.
/// Fetched once, and again only when <see cref="StaticVersion"/> (also carried by every response) changes.
/// </summary>
/// <param name="StaticVersion">A hash of everything else here; it changes when, for instance, lands are woven together.</param>
public record StaticView( string StaticVersion, SetupView Setup, BoundsView WorldBounds, SpaceGeometry[] Spaces, SpiritStatic[] Spirits );

/// <param name="Seed">The game's number (its shuffle number): starting a game with the same spirit, board, adversary and seed plays the same game again.</param>
/// <param name="CommandTheBeasts">Whether the game was set up with Command the Beasts (so a replay can be set up the same).</param>
/// <param name="Aspects">The aspects the game was set up with (so a replay can be set up the same).</param>
public record SetupView( string[] Boards, AdversaryView? Adversary, int Seed, bool CommandTheBeasts = false, string[]? Aspects = null );

/// <param name="Rules"> The adversary's rules at this level, as text. </param>
/// <param name="LossCondition">An extra way to lose, if the adversary has one.</param>
/// <param name="Levels">The rules in play: the escalation (level 0) and each level up to the one played.</param>
public record AdversaryView( string Name, int Level, string Rules, string? LossCondition = null, AdversaryLevelView[]? Levels = null );

/// <summary> A rectangle in board coordinates. </summary>
public record BoundsView( double X, double Y, double Width, double Height );

public record PointView( double X, double Y );

/// <param name="Id">The space's label.</param>
/// <param name="Terrain">Its terrains joined with "/", like "Jungle/Wetland".</param>
/// <param name="Corners">The outline, in order, in board coordinates.</param>
/// <param name="NameLocation">Where to write the space's name.</param>
/// <param name="TokenSize">How big to draw a token, in board coordinates.</param>
/// <param name="Adjacent">The ids of the spaces next to it.</param>
public record SpaceGeometry( string Id, string Terrain, PointView[] Corners, PointView NameLocation, double TokenSize, string[] Adjacent );

/// <param name="Id">The spirit's name.</param>
/// <param name="GrowthPicks">How many growth groups the spirit uses each turn (the engine's pick counts added up).</param>
/// <param name="GrowthPicksNote">Which of the groups they are picked from, with the groups named G1, G2... by position, when that is not simply "any of them": "G1; 1 of G2, G3, G4".</param>
public record SpiritStatic(
	string Id, string Name,
	SlotView[] EnergyTrack, SlotView[] CardPlayTrack,
	GrowthGroupView[] GrowthGroups, int GrowthPicks, string GrowthPicksNote, InnateStatic[] Innates, RuleView[] SpecialRules );

/// <summary> One slot of a presence track. A track's revealed slots are indexes into this list. </summary>
/// <param name="Id">The slot's code, like "2 energy" or "1 cardplay".</param>
/// <param name="Energy">Energy gained each turn from this slot, if it gives any.</param>
/// <param name="CardPlays">Extra card plays each turn from this slot, if it gives any.</param>
/// <param name="Elements">Elements gained each turn from this slot.</param>
public record SlotView( string Id, string Label, int? Energy, int? CardPlays, string[] Elements );

/// <param name="Id">The group as text, which is what <see cref="SpiritView.GrowthGroupsUsed"/> lists.</param>
/// <param name="Actions">The actions in the group, as text.</param>
public record GrowthGroupView( string Id, string[] Actions, int EnergyChange );

public record InnateStatic( string Name, string Speed, string Target, string Range, string Instructions, TierView[] Tiers );

/// <param name="Threshold">The elements needed, as text.</param>
public record TierView( string Threshold, string Effect );

public record RuleView( string Title, string Description );
