# MORPHFLEX collaboration

The collaboration foundation joins the original GitHub project history and the verified MORPHFLEX 0.1.0 source. GitHub's initial commit is `8106f7346050cacbd015e8b97cf173a8efaa6781`. The verified release source is `c54c92cdf7730cdb6ed56d2bcbeff6f9be79fd26`. The foundation merge includes GitHub's subsequent README commit and keeps the more complete release README as the project entry point.

| Branch | Purpose |
|---|---|
| `chore/collaboration-foundation` | Review the verified source and shared project setup in the foundation PR |
| `feat/core-performance` | Core and performance development |
| `feat/windows-integration` | Developer B's Windows and provider integration |

The feature branches start at the foundation merge. Each developer commits to their assigned feature branch. Use the repository's existing Windows 10/11 x64 and .NET 10 build instructions. Keep test runtime roots, fixture profiles, and release outputs outside tracked paths. See [AGENTS.md](../AGENTS.md) and the [security audit](security/SECURITY_AUDIT.md).

For v0.2.0, use the [native fleet requirements](requirements/V0.2-NATIVE-FLEET.md), [backlog and source ownership](BACKLOG.md), [shared tray protocol](architecture/TRAY_PROTOCOL.md), and [acceptance matrix](testing/V0.2-TRAY-ACCEPTANCE.md). The [Developer A](handoff/DEVELOPER-A.md) and [Developer B](handoff/DEVELOPER-B.md) packages cover their branch-specific responsibilities.

Use the [official branding requirements](requirements/BRANDING.md) on Windows surfaces. Developer B's branch contains the [canonical onboarding package](handoff/DEVELOPER-B-ONBOARDING.md) and [Core Bridge integration guide](architecture/TRAY-INTEGRATION.md). Build Developer A's pinned bridge separately while the Core feature is under review.

## Developer B

```powershell
git clone https://github.com/ghu0101exe/Morphflex.git
Set-Location Morphflex
git switch --track origin/feat/windows-integration
git status --short --branch
git merge-base --is-ancestor origin/chore/collaboration-foundation HEAD
dotnet build Morphflex.sln -c Release
.\tests\Morphflex.Tests\bin\Release\net10.0-windows\Morphflex.Tests.exe
```

An exit code of zero from `git merge-base --is-ancestor` confirms the foundation is in the checked-out history. Developers with an existing clone can run `git fetch origin` before switching. Once the branch is checked out and tracking GitHub, use `git pull --ff-only` to pick up a published fast-forward.

## Integration order

1. Review `chore/collaboration-foundation` against `main`. Use GitHub's **Create a merge commit** option when approving the foundation PR to keep its commit in both feature histories.
2. Wait for the foundation merge before opening feature PRs to `main`. Keep feature PRs separate, and run the build and relevant fixtures with isolated local runtime folders.
3. After one feature merges, use `git fetch origin` and `git merge origin/main` on the other shared feature branch when it needs those changes. Resolve conflicts in that branch and verify the build before a normal push.
