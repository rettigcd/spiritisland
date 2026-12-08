# Time Passes (cleanup)

## Spirit-Mod
Remove only, no additional cleanup
```
class MyMod : IEndWhenTimePasses {...}
spirit.Mods.Add(new MyMod);
space.Init(new MyMod(),1);
```
With additional cleanup
```
class MyMod : ICleanupSpiritWhenTimePasses { 
	public void Cleanup(Spirit spirit){
		// ... do cleanup
		spirit.Mods.Remove(this); // optional
	}
}
spirit.Mods.Add(new MyMod);
```
## Space-Mod
Remove only, no additional cleanup
```
class MyMod : ISpaceEntity, IEndWhenTimePasses {...}
space.Init(new MyMod(), 1);
```
With cleanup, but does not remove.
```
class MyMod : ISpaceEntity, ICleanupSpaceWhenTimePasses{...}
space.Init(new MyMod(), 1);
```
## Other
```
GameState.Current.AddTimePassesAction( TimePassesAction.Once( gs => self.Forget.ThisCard( card ), TimePassesOrder.Early ) );
```

# Movement
## Push a single token
```
await spaceToken.PushAsync(self);

```

# Run Windows Build

Runs packaged (MSIX, `WindowsPackageType` in the csproj). Unpackaged Windows apps can't
load `MauiImage`/`MauiFont` files (https://github.com/dotnet/maui/issues/26441): images
render as empty space, so don't run the exe from `bin/` directly or with `-t:Run`.

`run-windows.ps1` builds, copies the package files into `bin\...\win-x64\AppX`, registers
that folder as a dev package and starts it (what Visual Studio's F5 does):

## Debug build
```
pwsh SpiritIsland.Maui\run-windows.ps1
```

## Release build
```
pwsh SpiritIsland.Maui\run-windows.ps1 -Configuration Release
```

## Notes
- Requires Windows Developer Mode enabled (Settings > System > For developers).
- The app is registered as `com.companyname.spiritisland.maui`. If it is already registered
  from another folder (an older VS deploy), the script stops and tells you how to remove it;
  removing it deletes the app's local settings.
- If registering fails because a file such as the splash screen "cannot be located", the
  `obj` folder is stale: delete `SpiritIsland.Maui\obj\Debug\net10.0-windows10.0.19041.0`
  (or just its `mauisplash.stamp`) and run again.
- Requires the Windows App Runtime 1.7 "Main" package installed:
  `winget install --id Microsoft.WindowsAppRuntime.1.7 --force`
  (without this, launch fails with `COMException 0x80040154: Class not registered`).
- `Label`s inside a virtualized `CollectionView`/`BindableLayout` `DataTemplate` render
  no text on Windows unless they have an explicit `BackgroundColor` (even `Transparent`
  works - just needs to be set, not left at the default/unset value). Confirmed via
  hardcoded literal `Text=` still failing to render without it, so it's not a binding
  issue. Likely affects any `CollectionView` template across the app that has a `Label`
  without an explicit `BackgroundColor` - seen so far in NewGamePage.xaml's adversary
  difficulty list; other `CollectionView` usages (SoloGamePage, SpiritPanelView,
  GrowthGroupView, LogView, InvaderBoardSummaryView, ElementDictView, CardsOverlayView,
  CardView, CardSummaryView, SpiritSummaryView) haven't been audited yet.

## Running from Visual Studio
- Use the "Windows Machine" launch profile (MSIX), with Platform set to `x64`.
- VS caches the active debug target per-user in `SpiritIsland.Maui.csproj.user`
  (`ActiveDebugFramework` / `ActiveDebugProfile`) - if F5 launches the wrong platform
  (e.g. Android) with no visible way to change it, check/edit that file directly.

# Deploy to Android Device

## List attached devices (to get the `-s <device-id>`)
```
adb devices -l
```

## Debug build
```
dotnet build SpiritIsland.Maui -f net10.0-android -t:Run -p:AdbTarget="-s <device-id>"
```

## Release build
```
dotnet build SpiritIsland.Maui -f net10.0-android -c Release -t:Run -p:AdbTarget="-s <device-id>"
```