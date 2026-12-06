namespace SpiritIsland.Log;

/// <param name="space">The land that gained an Explorer.</param>
/// <param name="source">Where the Explorer came from: the Ocean or the land with a Town or City that explores into it (the land itself, if that is where the Town or City is). Null when it did not come from anywhere.</param>
public class SpaceExplored( SpaceSpec space, SpaceSpec? source = null ) 
	: InvaderActionEntry( source is null ? $"{space.Label}: Explorer" : $"{space.Label}: Explorer (from {source.Label})" )
{
	public SpaceSpec Space { get; } = space;
	public SpaceSpec? Source { get; } = source;
}
