# Running Immuno

For an existing app, start with [Add Immuno to Your Repository](Integration/README.md). It includes commands to run from your own checkout, a GitHub Actions workflow and rollback instructions.

Use the .NET 8 SDK for source builds or the .NET 8 runtime for a compiled release. Check the [tools required for your project](Integration/README.md#local-installation) and open a terminal in the Immuno directory.

The [cross-platform workflow](https://github.com/aghimir3/Immuno/actions/workflows/immuno.yml) builds the CLI, protects a separate application and runs it on Windows and both Apple Silicon and Intel Macs.

## From the Release

Run `dotnet Immuno.dll plan "../my-app"` on either platform. On Windows x64, `.\Immuno.exe` also works. Keep the portable files together. The release already includes the parsers, so npm is unnecessary for installation into a target.

## From Source

For the full build, restore the parsers from [the lockfile](Adapters/package-lock.json) first. Immuno verifies and embeds the compiler and Tree-sitter grammars at build time. Skip npm only if none of your targets require Node. The full test suite runs every example and requires all the tools in the [installation guide](Integration/README.md#local-installation).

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

## Run the Examples

The commands below use the source build. From a release, replace `dotnet run --` with `dotnet Immuno.dll`. Leave the examples unchanged until you finish the demo.

```sh
dotnet run -- plan Examples
dotnet run -- protect Examples
dotnet run -- verify Examples
```

Run the examples from the same terminal. Use PowerShell on Windows. On macOS, replace `python` with `python3`.

```sh
python Examples/Python/tickets.py
java Examples/Java/TicketDesk.java
cd Examples/Rust
rustc --edition=2024 tickets.rs
./tickets
cd ../TypeScript
node --experimental-strip-types tickets.ts
cd ../..
dotnet run -- unprotect Examples
```

Each demo should print `Changed delivery | IMMUNO101` while protected and `Changed delivery | Leo` after removal. The integration suite also compiles TypeScript in strict mode. See the [test log](Evidence/integration.txt) and [coverage](Evidence/scripts-coverage.txt).

## Before Using Your Own Application

1. Work in a clean branch. Use the same directory for every command. Review skips from `plan` before `protect`. The installer parses source without running target builds.
2. C# integration adds a project import and a `.immuno` folder. Rebuild and check `obj/<configuration>/<target-framework>/Immuno/<project>/coverage.txt`. New methods in installed projects are scanned on each build. For older hooks, check the [upgrade instructions](Integration/README.md#2-apply-and-check).
3. Source-based integration edits eligible files. Keep the root `.immuno-sources.json` with the guarded sources. It stores hashes and insertion positions. Rebuild or restart the app.
4. Review changes and test behavior in a trusted environment. `verify` compares the installation to expected changes. It cannot prove that the guarded build is deployed.
5. Run `unprotect` before editing guarded source files. If removal stops because of edits, save those edits separately and restore the exact guarded version first. Rebuild compiled apps after removal. Run protection again for new code.

## What the Checks Cover

The adapters recognize some synchronous text functions, string-array transformations and lookups with one numeric selector. Script support relies on existing types and local syntax, including annotated Python dictionaries and TypeScript Maps. Known direct file reads can be blocked. No annotations need to be added to run the tool. Incomplete types can lead to skips.

### Map Lookups

The two map adapters check the key against one integer parameter captured on entry. They inspect syntax and declared types locally. They cannot resolve every alias or distinguish a custom type with the same name. Run `plan` and review the matches and skips.

- **Java** recognizes class methods returning `String`, with an `int`, `Integer`, `long` or `Long` selector. It checks `get` and `getOrDefault` on a matching `Map`, `HashMap`, `TreeMap` or `LinkedHashMap` field or parameter with string values. A changed key throws `SecurityException("IMMUNO101")`. Returning a fallback after catching it triggers `IMMUNO102`.
- **Rust** recognizes direct `get(&key)` calls on `HashMap` or `BTreeMap` parameters and same-module `self` fields with integer keys and `String` values. The function must return `Result<T, String>` or `Option<T>` where `T` is `String`, `&String` or `&str`. A mismatch returns an error containing `IMMUNO101` or returns `None` before the lookup. The latter looks like a missing record to the caller.

These adapters check key changes at the lookup and on supported handoffs. They skip ambiguous selectors and lookups inside closures. They do not check file access, cancellation, array changes or changes to a value under the same key.

### Caller to Worker Handoffs

Immuno can check one synchronous call on the same object within one class or implementation block. Both methods must have a single matching ID parameter with the same name and type. The worker must already qualify for a direct keyed lookup. A separate analysis pass finds callers even when the worker is declared later.

The caller must return the worker call directly. It can choose between a field and the incoming ID in the argument, or assign that choice to the ID immediately before returning the call. The examples use `??`, a conditional expression or `unwrap_or` as appropriate. The generated comparison evaluates the choice once. A mismatch stops before the worker body with `IMMUNO107` or `None` for an option. Existing lookup checks still apply inside the worker.

There is one more supported form. A local holds the result of a typed ID-to-ID field lookup. The caller uses that local as the fallback to a delivery override in the next statement. The key and the missing-entry default must both be the original input for the lookup to change the expected ID. The following links show the exact forms in context.

| Existing Lookup | Preview and Behavior |
| --- | --- |
| [Dictionary extension](Resolutions/Program.cs), [typed dictionary](Resolutions/desk.py), [map with a default](Resolutions/Desk.java), [nullish fallback](Resolutions/desk.ts) or [copied value](Resolutions/desk.rs) | `resolved via` names the field. Compare delivery with the local result for this call only. |
| Same supported pattern with a literal numeric key or default | `strict original` keeps the input ID as the expectation. |
| No lookup in a supported direct handoff | Compare delivery with the input ID. A valid merge can still be blocked. |

The prototype skips calls through other objects, chains of inferred handoffs, arithmetic redirects and ambiguous overloads. Matching names alone cannot establish user intent. Dynamic dispatch, custom types and code outside the observed methods remain assumptions. An incorrect map can produce an incorrect read. The check does not establish the authority of a map, validate write paths or detect later changes to its contents.

Run the [handoff](../Research/Operation-Handoffs.md) and [redirect](../Research/Redirect-Evidence.md) experiments with the full test toolchain from this directory.

```sh
dotnet run -c Release --project Checks -- --handoffs
dotnet run -c Release --project Checks -- --resolutions
```

### Limits

The guards can throw exceptions or return early. Keep your error handling and authorization. The checks cannot infer original intent, isolate malicious code, intercept all file or network activity, undo writes or guarantee atomic release. Indirect calls, aliases, asynchronous work and dynamically typed code can escape coverage. The demo also shows a fresh request succeeding after a stopped one.

For an optional standalone host with grants and retry, open [the host guide](Sidecar.html). Third-party licenses and notices are in [Notices](Notices) and the two DotNet text files beside this guide.
