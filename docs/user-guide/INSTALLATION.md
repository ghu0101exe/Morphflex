# Installation

1. Install the Microsoft .NET 10 Windows Desktop Runtime (x64). Use a supported Windows 10/11 x64 installation. Microsoft distributes its runtime on the [official download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
2. Verify the archive against the supplied SHA-256 file using `Get-FileHash -Algorithm SHA256`.
3. Open the stable `D:\Morphflex_App\Morphflex.exe`. The unsigned package also runs from an extracted portable folder. Use the local installation script to verify updates and retain the previous application directory.
4. The installed data path is `D:\Morphflex_Data\runtime`. A portable copy with no local data root available defaults to `%LOCALAPPDATA%\MorphflexRuntime`. Open **Settings → Change data folder** to remember a different private folder. An explicit `--root` or `MORPHFLEX_ROOT` overrides the saved Dashboard choice.
5. Create a seat and choose the adapter. Sign in interactively in the new browser or CLI environment.

Open the packaged `QUICK_START.md` for the two-Codex-account procedure. Alpha.6 starts in Launcher Only mode on a new runtime. It ships the independent launcher, the optional `Morphflex.Tray.exe`, and the on-demand `Morphflex.TrayBridge.exe`. Windows 10 x64 is the evaluated operating system.

To uninstall, turn off **Start Tray at Windows sign-in** if enabled, choose **Exit Tray**, and close the Dashboard before moving or removing the extracted application directory. Provider profiles, accounts, and session metadata remain in the separately configured runtime. Keep that directory to preserve data. Recreate generated shortcuts and reapply the opt-in startup preference if the application folder moves.
