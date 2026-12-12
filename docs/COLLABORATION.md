# MORPHFLEX local development

## Source and releases

`D:\Morphflex` contains source, tests, design skills and branding. `D:\Morphflex_App` contains the current installation. `D:\Morphflex_Data` holds operational, acceptance and test data. `D:\Morphflex_Backup` holds snapshots, releases, rollback copies and the protected historical archive.

Use `scripts/New-MorphflexSnapshot.ps1` with `-Version`, `-Summary`, `-TestStatus`, and `-KnownLimitations` before significant changes, migrations, packaging or replacing the stable installation. Create another snapshot when a milestone is verified. The script checks the file inventory and SHA-256 of its ZIP. Pass the identifier to `scripts/Publish-Morphflex.ps1 -Version <version> -SnapshotId <id> -IncludeNativeTray`. Verify the package with `scripts/Test-Release.ps1` before installing it with `scripts/Install-Morphflex.ps1 -Archive <path>`. The installer verifies the archive and its extracted files, checks for running managers, and keeps the previous installation under `D:\Morphflex_Backup\rollbacks`.

For source recovery, compare the archive SHA-256 against `SHA256SUMS.txt` and extract `source.zip` into a new local working directory. The manifest lists each SHA-256, size and relative path. The [audit](security/SECURITY_AUDIT.md) records the protected historical archive.

## Historical collaboration

The assignments and integration order below record the former two-developer workstream.

The collaboration foundation joins the original GitHub project history and the verified MORPHFLEX 0.1.0 source. GitHub's initial commit is `8106f7346050cacbd015e8b97cf173a8efaa6781`. The verified release source is `c54c92cdf7730cdb6ed56d2bcbeff6f9be79fd26`. The foundation merge includes GitHub's subsequent README commit and keeps the more complete release README as the project entry point.

| Branch | Purpose |
|---|---|
| `chore/collaboration-foundation` | Review the verified source and shared project setup in the foundation PR |
| `feat/core-performance` | Core and performance development |
| `feat/windows-integration` | Developer B's Windows and provider integration |

The feature branches started at the foundation merge. The shared protocol test is retained in the local suite.

For v0.2.0, use the [native fleet requirements](requirements/V0.2-NATIVE-FLEET.md), [backlog and source ownership](BACKLOG.md), [shared tray protocol](architecture/TRAY_PROTOCOL.md), and [acceptance matrix](testing/V0.2-TRAY-ACCEPTANCE.md). The [Developer A](handoff/DEVELOPER-A.md) and [Developer B](handoff/DEVELOPER-B.md) packages cover their branch-specific responsibilities.

The earlier branch setup and integration procedures are preserved in the offline history and the pre-transition source snapshot.
