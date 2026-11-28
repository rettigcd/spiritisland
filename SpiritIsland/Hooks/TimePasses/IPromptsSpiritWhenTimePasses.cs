namespace SpiritIsland;

/// <summary>
/// A time-passes action that asks one spirit something (today only Reclaim 1 instead of discard). In a multiplayer game the spirit
/// answers it in the TimePasses step, as its own action, before the silent reset of Time Passes; the action is then removed so the
/// reset does not run it again. In a solo game it runs with the rest of Time Passes, as before.
/// </summary>
public interface IPromptsSpiritWhenTimePasses : IRunWhenTimePasses {

	/// <summary> The spirit that is asked. </summary>
	Spirit Spirit { get; }

}
