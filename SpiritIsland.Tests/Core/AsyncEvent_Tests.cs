#nullable enable
namespace SpiritIsland.Tests.Core;

/// <summary>
/// Found by the self-play runner (Finder of Paths Unseen): an end-of-action handler that added another end-of-action handler
/// threw "Collection was modified".
/// </summary>
public class AsyncEvent_Tests {

	[Fact]
	public async Task AHandlerAddedByAHandler_AlsoRuns() {
		var evt = new AsyncEvent<int>();
		var ran = new List<string>();
		evt.Add( _ => { ran.Add( "first" ); evt.Add( _ => ran.Add( "added" ) ); } );

		await evt.InvokeAsync( 0 );

		ran.ShouldBe( ["first", "added"] );
	}

	[Fact]
	public async Task AHandlerRemovedByAHandler_DoesNotRun() {
		var evt = new AsyncEvent<int>();
		var ran = new List<string>();
		Guid second = default;
		evt.Add( _ => { ran.Add( "first" ); evt.Remove( second ); } );
		second = evt.Add( _ => ran.Add( "second" ) );

		await evt.InvokeAsync( 0 );

		ran.ShouldBe( ["first"] );
	}
}
