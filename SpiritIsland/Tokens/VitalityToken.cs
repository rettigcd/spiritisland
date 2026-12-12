namespace SpiritIsland;

public class VitalityToken( string label, char k, Img img ) 
	: TokenClassToken( label, k, img )
	, IModifyAddingToken
{
	public async Task ModifyAddingAsync( AddingTokenArgs args ) {
		if( args.Token == Token.Blight		// adding blight
			&& args.Reason != AddReason.MovedTo // not Blight pushed/gathered in: a move can't change its count (found by the self-play runner)
			&& args.To[Token.Blight]==0		// no blight yet
		) {
			args.Count--; // don't add the blight
			await args.To.RemoveAsync(Token.Vitality,1,RemoveReason.UsedUp);
		}
	}

}