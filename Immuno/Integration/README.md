# Add Immuno to Your Repository

Use one command for a single language or a mixed repository. Immuno reads the existing code to decide where it can insert checks. You do not have to call a new API or add decorators by hand.

Choose a [local installation](#local-installation) to review the changes, or [GitHub Actions](#github-actions) to check a pull request or protect a build.

## Local Installation

Start with a clean branch and run your usual tests once. Keep Immuno outside your application's source tree. This example uses two sibling folders on Windows or macOS.

```text
work/
  Immuno/          downloaded source or clone
    Immuno/        contains Immuno.csproj
  my-app/          your own Git repository
```

**From source**, clone the project with `git clone https://github.com/aghimir3/Immuno.git` from `work/` or extract the source ZIP there. Start the following commands in the outer `Immuno` folder with the .NET 8 SDK. The npm step restores the pinned parsers in Immuno's own folder. You can skip it if none of your targets require Node.

```sh
cd Immuno
npm ci --prefix Adapters --ignore-scripts --no-audit --no-fund
dotnet publish Immuno.csproj -c Release --self-contained false -o ../release
```

**From the compiled release**, extract the entire archive. Use the .NET 8 runtime and replace `../Immuno/release/Immuno.dll` below with the path to the extracted `Immuno.dll`. For example, use `../Immuno/Immuno.dll` if the extracted folder is next to your app. Keep the DLLs and JSON files together.

| Your Application | Also Needed | What to Review |
| --- | --- | --- |
| [C#](../AutoDemo/Program.cs) | .NET 8 SDK for the demo, or a compatible SDK for your .NET 8+ project | One import per eligible project and three files in its `.immuno/` folder. Original C# files stay unchanged. |
| [TypeScript](../Examples/TypeScript/tickets.ts) | Node 24 and your existing TypeScript build | Insertions in eligible typed functions and a shared `.immuno-sources.json` file at the target root. |
| [Python](../Examples/Python/tickets.py) | Python 3.13 or 3.14 as `python` on Windows or `python3` on macOS | Insertions in eligible annotated functions and the same root ledger. |
| [Java](../Examples/Java/TicketDesk.java) | Node 24 for installation and JDK 11+ for the demo | Direct map reads in eligible methods. A mismatch throws `SecurityException`. |
| [Rust](../Examples/Rust/tickets.rs) | Node 24 for installation and stable Rust with edition 2024 for the demo | Direct map reads in eligible functions. A mismatch returns `Err` or `None`. |

The installer shares one ledger across all source edits. The new map checks use standard library types and add no runtime dependencies to the application. [Check which patterns qualify](../BUILD.md#what-the-checks-cover).

### 1. Preview

Open a terminal in **your app's root** (`work/my-app`). The final dot is the directory to protect. To target just one service, replace the dot with a quoted path such as `"services/Billing API"` for every Immuno command, including verification and removal.

```sh
dotnet "../Immuno/release/Immuno.dll" plan .
```

Read the matches and skips. For example, a function that takes one integer ID and reads a typed dictionary of titles can be eligible. If your app deliberately follows a different ID, such as a merged ticket, the generated rule could break that behavior.

For each `handoff ticket -> read(ticket)`, check whether the two methods serve the same request. Build-hook matches are preliminary until the build writes its coverage report.

| Preview Detail | What the Worker Must Receive |
| --- | --- |
| `IMMUNO107` alone | The ID entering the caller. |
| `resolved via` followed by a field | The local ID the app already looked up for this request. Confirm that the map is authoritative and that access to the destination is checked. |
| `strict original` | The original ID. A literal key or default cannot justify a change. |

For a [supported redirect](../../Research/Redirect-Evidence.md), test the merge and its removal. If the inference conflicts with intended behavior, limit installation to a different directory. A skipped caller has no handoff check.

### 2. Apply and Check

```sh
dotnet "../Immuno/release/Immuno.dll" protect .
dotnet "../Immuno/release/Immuno.dll" verify .
git status --short
git diff
```

Look for `0 pending file changes`. Check new files listed by Git as well as the diff. For a persistent installation, commit the project imports, the full `.immuno/` folders, the changed source files and `.immuno-sources.json` together, as applicable. The ledger stores hashes and insertion positions for rollback.

Rebuild compiled applications, restart running processes and run your tests. For projects with a build hook, inspect `obj/<configuration>/<target-framework>/Immuno/<project>/coverage.txt` after a successful build. The installer never runs your app's build or tests for you.

**Check behavior too.** Test that 42 can read 42 and that a separate request for 99 succeeds. A mismatch before a supported worker call stops with `IMMUNO107`. A change at the lookup stops with `IMMUNO101`. An option-returning function can return `None` for either. Handle the exception or early return. A successful `verify` checks the installation. It cannot establish that every path is protected.

**Upgrading from [89f095a](https://github.com/aghimir3/Immuno/commit/89f095a3e8be3df3e6a49a8cc290388419b5d972) or [78c1b10](https://github.com/aghimir3/Immuno/commit/78c1b10ef788f1592aa2e1586cef536bc9784ed8)?** Use the same target directory. Run `plan`, review the new checks and run `protect` again. Immuno refreshes unchanged build hooks from those revisions in place. Unknown or edited hooks still stop installation.

### 3. Edit or Remove

```sh
dotnet "../Immuno/release/Immuno.dll" unprotect .
```

Use the same tool version and target directory. Rebuild or restart after removal. Unprotect before editing a guarded source file, then protect again when ready. If removal encounters edits, it stops. Save your work separately and restore the exact guarded version before retrying. Projects with a build hook rescan methods on build. Rerun the installer for new projects.

## GitHub Actions

For pull requests against an app with committed protections, copy [verify.yml](verify.yml) to `.github/workflows/immuno.yml` **in your own repository**.

1. Pin the action to the Immuno revision you reviewed and tested. From your app, run `git -C "../Immuno" rev-parse HEAD` and replace the example SHA after `aghimir3/Immuno@` with that full commit ID. Repeat this step when upgrading.
2. Set `path` to the same directory you protected locally, relative to the checkout. Leave `.` for the whole repository. The action accepts a directory inside the checkout.
3. Open a pull request and inspect the Immuno step. The workflow requests only read access to repository contents. It never commits or pushes changes.

If you already have a job with checkout, PowerShell 7, the .NET 8 SDK, Node 24 and Python for Python targets, add just this step. The action builds Immuno with its own lockfile.

```yaml
- uses: aghimir3/Immuno@d1f3b6d0d5d8dfc7f1d11a99a9050a271825fa42
  with:
    command: verify
    path: .
```

| Command | Use It For |
| --- | --- |
| `plan` | Preview supported files and skips without changing the app. |
| `verify` (default) | Fail the job if the expected installation is missing, incomplete or changed. The app stays unchanged. |
| `protect` | Install and verify inside the runner's checkout. Put this step **before your existing build and tests in the same job**. Use that guarded build for deployment if you want the checks in production. |

If you prefer to keep generated source edits out of Git, use `protect` on a fresh runner checkout for each build. Another job or fresh checkout will need its own protection step. Running `plan` or `verify` alone never installs anything.

## Reading the Result

| CLI Exit | Meaning |
| --- | --- |
| 0 | The requested operation completed. A plan can still have pending changes. |
| 2 | A conflict, invalid input or missing parser stopped the operation. Review the message before retrying. |
| 3 | Verification found pending changes. Review a plan and apply the installation locally if appropriate. |
| 4 | No eligible project or source file was found. Review the target path and the supported patterns. |

Immuno is a prototype. Keep authentication and authorization in place. The first ID must already be trusted. Async functions, indirect reads and unsupported types can be skipped. See [coverage and limits](../BUILD.md#what-the-checks-cover) and the recorded [build hook](../Evidence/coverage.txt) and [source edit](../Evidence/scripts-coverage.txt) examples.
