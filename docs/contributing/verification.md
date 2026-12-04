# Build and verify the 1.7 mod

From the repository root, use a .NET 10 SDK:

```sh
dotnet build .vscode/DirectAbandonSet.csproj -c Release
```

The output is `1.7/Assemblies/DirectAbandonSet.dll`. Harmony and RimWorld are compile-time references; the game supplies them at runtime. The `1.3`–`1.6` folders contain separate binaries.

## In-game layer regression

Use a **disposable game copy and save-data folder**: the test places world objects and advances the game clock. It requires RimWorld 1.7, Harmony and Odyssey.

1. Install the checkout as a local mod in the disposable game and run `dotnet build Tests/LayerRegression.csproj -c Release` from the checkout root.
2. Copy `Tests/About/` and `Tests/Assemblies/` into a **separate** mod folder in the disposable game's `Mods/` directory. Only the test mod uses `DAS.LayerRegression.dll`.
3. Start the disposable game with `"-savedatafolder=C:\RimWorldTest\Profile"` (substitute your new profile path). Activate **Harmony, Core, Odyssey, Directly Abandon Settlement (local), Directly Abandon Settlement: Layer Regression** in that order. Enable development mode, then quit.
4. From the disposable game directory, run the following in PowerShell, using the same profile:

   ```powershell
   $run = Start-Process .\RimWorld.exe -Wait -PassThru `
       -ArgumentList '-Headless -NoFileLog -NoCrashDialog -quicktest -das-layer-test "-savedatafolder=C:\RimWorldTest\Profile"' `
       -RedirectStandardOutput .\layer-test.log -RedirectStandardError .\layer-test.err
   $run.ExitCode
   ```

Success is exit code `0` and `[DAS layer regression] PASS` in `layer-test.log`. An assertion failure exits `1` and names the phase and the two marker states. The test only runs on a new quicktest world with the explicit test flag.

For a before/after comparison, substitute the original `1.6/Assemblies/DirectAbandonSet.dll` into the **disposable mod's** `1.7/Assemblies/` folder and repeat. The test calls public entry points present in both versions.

## Compatibility checks for changes to abandonment or saves

| Fixture | Expected behavior |
|---|---|
| Stock surface settlement; an older marker already occupies the same tile | Immediate removal or expiry affects the newly created marker only. A replacement that appears while the clock is running survives. |
| A saved 1.6 cooldown and two 1.7 markers with the same tile number on different layers | The old deadline applies to the root surface. After saving and restarting, a separately scheduled orbital deadline still expires independently. A timer does not create a missing marker. |
| Odyssey Ancient Stockpile and gravship departures | Completing the quest does not schedule its marker. A normal launch leaves its crater alone; an anchored departure keeps the base. |
| Vanilla Gravship Expanded | Canceling the ritual, declining confirmation, and choosing **Keep the map** leave the source alone. **Discard the map** processes the abandoned colony marker once. |
