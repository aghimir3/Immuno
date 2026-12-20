# Running Immuno

For an existing app, start with [Add Immuno to Your Repository](Integration/README.md). It includes commands to run from your own checkout, a GitHub Actions workflow and rollback instructions.

Use the .NET 8 SDK for source builds. The release runs with the .NET 8 runtime. Install the SDK to build protected C# apps. Open a terminal in the Immuno directory.

| Target | What the Installer Uses |
| --- | --- |
| C# | The .NET SDK and Roslyn for supported .NET 8 or later SDK projects |
| Python | Python 3.13 or 3.14 as `python` on Windows or `python3` on macOS |
| TypeScript | Node 24 and an embedded TypeScript 5.9.3 parser |

The CLI and examples [passed the cross-platform checks](https://github.com/aghimir3/Immuno/actions/runs/50664107759) on Windows and on both Apple Silicon and Intel Mac runners. The workflow builds the portable CLI on each platform and exercises all three languages in a separate application.

## From the Release

Run `dotnet Immuno.dll plan "../my-app"` on either platform. On Windows x64, `.\Immuno.exe` also works. Keep the portable files together. The release already includes the compiler, so npm is unnecessary for installation into a target.

## From Source

For TypeScript support and the full tests, restore the compiler from [the lock file](Adapters/package-lock.json) before building. C# and Python alone can run without npm.

```sh
npm ci --prefix Adapters --ignore-scripts --no-audit --no-fund
dotnet build Immuno.csproj -c Release
dotnet run -c Release --project Checks
dotnet run -c Release --project Example -- --self-test
```

To build the portable release locally, use the following command. Run `dotnet ../release/Immuno.dll` in place of `dotnet Immuno.dll` in the guide, or copy the published files beside the guide.

```sh
dotnet publish Immuno.csproj -c Release -p:PortableCompiler=true -p:UseAppHost=false --self-contained false -o ../release
```

## Run the Two Script Demos

The commands below use the source build. From a release, replace `dotnet run --` with `dotnet Immuno.dll`. Leave the examples unchanged until you finish the demo.

```sh
dotnet run -- plan Examples
dotnet run -- protect Examples
dotnet run -- verify Examples
```

Run `python Examples/Python/tickets.py` on Windows or `python3 Examples/Python/tickets.py` on macOS. Run TypeScript from its own directory to load the fixture.

```sh
cd Examples/TypeScript
node --experimental-strip-types tickets.ts
cd ../..
dotnet run -- unprotect Examples
```

Both demos should print `Changed delivery | IMMUNO101` while protected and `Changed delivery | Leo` after removal. The integration suite also compiles TypeScript in strict mode. See the [test log](Evidence/integration.txt) and [coverage](Evidence/scripts-coverage.txt).

## Before Using Your Own Application

1. Work in a clean branch. Use the same directory for every command. Review skips from `plan` before `protect`. The installer parses source without running target builds.
2. C# integration adds a project import and a `.immuno` folder. Rebuild and check `obj/<configuration>/<target-framework>/Immuno/<project>/coverage.txt`. New methods in installed projects are scanned on each build. For a previous version of the tool, remove its hook using that version first.
3. Python and TypeScript integration edits eligible files. Keep the root `.immuno-sources.json` with the guarded sources. It stores hashes and insertion positions. Recompile TypeScript and restart the app.
4. Review changes and test behavior in a trusted environment. `verify` compares the installation to expected changes. It cannot prove that the guarded build is deployed.
5. Run `unprotect` before editing guarded scripts. If removal stops because of edits, save those edits separately and restore the exact guarded version first. Rebuild compiled apps after removal. Run protection again for new code.

## What the Checks Cover

The adapters recognize some synchronous text functions, string-array transformations and lookups with one numeric selector. Script support relies on existing types and local syntax, including annotated Python dictionaries and TypeScript Maps. Known direct file reads can be blocked. No annotations need to be added to run the tool. Incomplete types can lead to skips.

The guards can throw exceptions. Keep your error handling and authorization. The checks cannot infer original intent, isolate malicious code, intercept all file or network activity, undo writes or guarantee atomic release. Indirect calls, aliases, asynchronous work and dynamically typed code can escape coverage. The demo also shows a fresh request succeeding after a stopped one.

For an optional standalone host with grants and retry, open [the host guide](Sidecar.html). Third-party licenses and notices are in [Notices](Notices) and the two DotNet text files beside this guide.
