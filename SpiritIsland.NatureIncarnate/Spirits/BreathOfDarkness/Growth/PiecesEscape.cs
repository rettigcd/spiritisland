namespace SpiritIsland.NatureIncarnate;

public class PiecesEscape( int count = int.MaxValue ) 
	: SpiritAction( count switch { 1=>"1 piece Escapes", int.MaxValue=>"All pieces Escape", _ => $"{count} pieces Escape", } ) {

	public override async Task ActAsync( Spirit self ) {
		Space space = EndlessDark.Space.ScopeSpace;
		var classes = space.ClassesPresent;
		// At most the pieces there now: "all" was unlimited, and a piece that can't move (presence frozen by
		// Settle Into Hunting-Grounds) stayed and was offered forever, with no Done (found by the self-play runner).
		int piecesThere = space.OfType<IToken>().Sum( t => space[t] );
		if(0 < classes.Length)
			await new TokenMover(self,"Escape",space,self.Presence.Lands.ToArray())
				.UseQuota(new Quota().AddGroup( Math.Min( NumToEscape, piecesThere ), classes)) // throws exception if no classes
				.DoN();
	}
	public int NumToEscape { get; } = count;
}
