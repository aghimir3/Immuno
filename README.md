# Immuno | Build-In Defenses for Your Code

You can open both tickets. You chose **42** and got **99**.

**Was that a bug, or did the tickets merge?** A permission check alone can’t tell. Immuno looks for evidence in your existing code and generates checks that run inside the operation.

[Try the Interactive Demo](https://aghimir3.github.io/Immuno/) · [Add Immuno to Your Repository](#add-immuno-to-your-repository) · [Read the Experiment](Research/Redirect-Evidence.md) · [View CI Results](https://github.com/aghimir3/Immuno/actions/workflows/immuno.yml)

## What if software could inherit an understanding of what it was created to do, and recognize when its own execution begins to contradict that purpose?

**We haven’t achieved it yet.** The idea started with a cut on a finger. Nearby cells signal for help while the rest of the body carries on. Could a function stop one bad request and let the next one through?

We’d love your help. [Share a case](https://github.com/aghimir3/Immuno/issues/new) where an app did something you were allowed to do but never asked for.

## Try It Locally

With Git and the .NET 8 SDK on Windows or macOS, run this from a folder where you want to clone the project.

```sh
git clone https://github.com/aghimir3/Immuno.git
cd Immuno/Immuno
dotnet run --project AutoDemo
dotnet run --project AppliedDemo
```

Both projects run the same [application code](Immuno/AutoDemo/Program.cs). The second builds a [protected copy](Immuno/Evidence/ProtectedSource.cs.txt). Compare these three lines in the output.

| Request | Original | With Immuno |
| --- | --- | --- |
| Choose 42 and read 42 | Mira | Mira |
| Choose 42 and try to read 99 | Leo | **IMMUNO101** |
| Start a new request for 99 | Leo | Leo |

**Supported Languages** · [C#](Immuno/AutoDemo/Program.cs) · [TypeScript](Immuno/Examples/TypeScript/tickets.ts) · [Python](Immuno/Examples/Python/tickets.py) · [Java](Immuno/Examples/Java/TicketDesk.java) · [Rust](Immuno/Examples/Rust/tickets.rs)

[Choose a language and compare the code](https://aghimir3.github.io/Immuno/#examples). The examples run locally without handwritten rules, a model, an API key or a background service.

## When Is 99 Right?

The [first study](Research/Paper/) exposed a blind spot. A worker handed 99 can faithfully read 99, even if the caller started with 42. Immuno now checks supported handoffs before the worker runs. A mismatch stops the call with **IMMUNO107**.

Sometimes the caller already knows where a merged ticket belongs. Here is the [entire caller](Immuno/Resolutions/Program.cs) before installation.

```csharp
public string Open(int ticket)
{
    var target = Links.GetValueOrDefault(ticket, ticket);
    return Read(Delivery ?? target);
}
```

Immuno reuses `target` as the expected ID for this call. It adds a comparison before `Read` without looking up the ticket again.

| You Picked 42 | Send 42 | Send 99 |
| --- | --- | --- |
| No merge recorded | Allow | Stop |
| 42 now points to 99 | Stop | Allow |
| The merge was removed | Allow | Stop |

A label alone carries no evidence. If a supported caller simply substitutes 99, even a valid merge can be blocked. [Try all eight cases](https://aghimir3.github.io/Immuno/#handoffs).

## What Changed in the Experiment?

We ran 16 scenarios in five implementations, giving **80 runs per version**. The [previous installer](https://github.com/aghimir3/Immuno/tree/89f095a3e8be3df3e6a49a8cc290388419b5d972) skipped the caller that resolved the destination. The [updated installer](https://github.com/aghimir3/Immuno/tree/d1f3b6d0d5d8dfc7f1d11a99a9050a271825fa42) caught 40 more incorrect deliveries before the worker ran. **Wrong reads fell from 45 to 5.** All 25 intended reads still succeeded.

[![Wrong reads in 80 runs per version. Unprotected 55, previous installer 45, updated installer 5.](site/redirect-results.svg)](Research/Redirect-Evidence.md)

**Why did five wrong reads get through?** We deliberately put the wrong destination in the map. Each implementation accepted it because the delivery agreed with the bad record. These controlled examples measure one code pattern. They cannot predict coverage in your repository.

[Reproduce the Experiment](Research/Redirect-Evidence.md#reproduce-it) · [Previous Results](Immuno/Evidence/resolutions-89f095a.txt) · [Current Results](Immuno/Evidence/resolutions.txt) · [Test Cases](Immuno/Resolutions/)

## Add Immuno to Your Repository

Start in **your app's root** on a clean branch. Use the .NET 8 SDK and Node 24 to build the CLI alongside your app. [Check the prerequisites for your project](Immuno/Integration/README.md#local-installation). If you've already cloned Immuno next to your app, skip the first line.

```sh
git clone https://github.com/aghimir3/Immuno.git ../Immuno
npm ci --prefix ../Immuno/Immuno/Adapters --ignore-scripts --no-audit --no-fund
dotnet publish ../Immuno/Immuno/Immuno.csproj -c Release --self-contained false -o ../Immuno/release
```

**Preview without writing.** Stay in your app's root. The final dot selects the current directory.

```sh
dotnet "../Immuno/release/Immuno.dll" plan .
```

Review the matches and skips. A line with `resolved via` names the field that supplies the expected ID. Check that your app can trust it and that the user may access the destination.

**Apply and verify.** Review the diff, rebuild and run your tests. A successful `verify` confirms installation only.

```sh
dotnet "../Immuno/release/Immuno.dll" protect .
dotnet "../Immuno/release/Immuno.dll" verify .
git status --short
```

Immuno installs a build hook or makes reversible source edits. Keep any generated `.immuno/` directories and `.immuno-sources.json` with the changes. To remove protection or before editing a guarded source file, run the following command with the same CLI and directory, then rebuild.

```sh
dotnet "../Immuno/release/Immuno.dll" unprotect .
```

[Integration Guide](Immuno/Integration/README.md) · [GitHub Actions Setup](Immuno/Integration/README.md#github-actions) · [Example Workflow](Immuno/Integration/verify.yml)

## Scope and Research

Immuno is a research prototype. It trusts the first ID it sees and any recognized mapping. It covers specific synchronous patterns and can miss indirect calls. Keep your authorization and error handling. [Check coverage and limitations](Immuno/BUILD.md#what-the-checks-cover).

[Rattle](https://github.com/anthropics/rattle) asks whether software can be mathematically proven to behave according to its specification. **Immuno asks whether software can recognize when its own execution contradicts the purpose of a particular operation.** Our goal is to reduce the work developers do to express and enforce those checks.

[Research Paper (PDF)](Research/Paper/Immuno-Research-Paper.pdf) · [Handoff Experiment](Research/Operation-Handoffs.md) · [Research Notes](https://aghimir3.github.io/Immuno/Research/software-immune-system.html) · [All Experiments](Research/README.md) · [Offline Guide](Immuno/StartHere.html)
