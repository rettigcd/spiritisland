namespace SpiritIsland;

/// <summary>
/// Island Mod that adds/removes a token based on some dynamic value - THIS ROUND ONLY
/// </summary>
public abstract class DynamicToken(TokenVariety dynamicToken)
	: BaseModEntity
	, IHandleTokenAdded, IHandleTokenRemoved
	, ICleanupSpaceWhenTimePasses
	, IEndWhenTimePasses
{

	protected abstract int GetCount(Space space);

	/// <summary> The token this keeps up to date. A save stores a reference to it, so a load gets back the one already on the board. </summary>
	protected TokenVariety Variety => dynamicToken;

	Task IHandleTokenAdded.HandleTokenAddedAsync(Space to, ITokenAddedArgs args) => Update(args.To);

	Task IHandleTokenRemoved.HandleTokenRemovedAsync(ITokenRemovedArgs args) => Update(args.From);

	/// <summary> Sets the token in every land, as it is now. Call when the mod comes into play. </summary>
	public void UpdateAll( IEnumerable<Space> spaces ) {
		foreach( Space space in spaces )
			SetTokenCount( space, GetCount( space ) );
	}

	#region private

	void ICleanupSpaceWhenTimePasses.CleanupSpace(Space space) => SetTokenCount(space, 0);

	Task Update(ILocation location) {
		if( location is Space space )
			SetTokenCount(space, GetCount(space));
		return Task.CompletedTask;
	}

	void SetTokenCount(Space space, int count) => space.Init(dynamicToken, count);

	#endregion private

}