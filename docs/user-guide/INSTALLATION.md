# Installation

1. Install the Microsoft .NET 10 Windows Desktop Runtime (x64). Use a supported Windows 10/11 x64 installation. Microsoft distributes its runtime on the [official download page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
2. Verify the archive against the supplied SHA-256 file using `Get-FileHash -Algorithm SHA256`.
3. Extract the ZIP to a permanent folder. Start `Morphflex.exe`. The package is unsigned.
4. The default data path is `D:\Morphflex\runtime`. Open **Settings → Change data folder** to remember a different private folder on a fixed drive. Create its parent directory beforehand. An explicit `Morphflex.exe --root "D:\MyData\Morphflex"` or `MORPHFLEX_ROOT` environment variable overrides the saved Dashboard choice.
5. Create a seat and choose the adapter. Sign in interactively in the new browser or CLI environment.

Open the packaged `QUICK_START.md` for the two-Codex-account procedure and the manual acceptance checklist. This Developer A package includes the optional bridge executable for integration work. Windows 10 x64 is the evaluated operating system.

To uninstall, close MORPHFLEX and move or remove the extracted application directory. Provider profiles, accounts, and session metadata remain in the separately configured runtime. Keep that directory to preserve data. Generated shortcuts should be recreated if the application folder moves. The app does not register a service or a startup entry.
