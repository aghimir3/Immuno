# Immuno | Build-In Defenses for Your Code

[Try the Interactive Demo](https://aghimir3.github.io/Immuno/) · [Integration Guide](Immuno/Integration/README.md) · [Research Paper (PDF)](Research/Paper/Immuno-Research-Paper.pdf) · [Research Notes](https://aghimir3.github.io/Immuno/Research/software-immune-system.html)

## What if software could inherit an understanding of what it was created to do, and recognize when its own execution begins to contradict that purpose?

That’s our aspiration for Immuno. **We haven’t achieved it yet.**

We’d love your help. Has an app ever done something you allowed but never asked for? [Share an example](https://github.com/aghimir3/Immuno/issues/new). Ideas, test cases and pull requests are welcome too.

## What Immuno Can Do Today

Mira can open tickets **42** and **99**. She picks **42**. A worker accidentally fetches **99**.

Both tickets pass the permission check. **How do you catch the switch?**

Immuno automatically checks the key before a supported lookup. It can also catch a change one step earlier, when a caller passes the wrong ID to a worker. No handwritten rules, model, API key or background service are needed.

**Supported Languages** · [C#](Immuno/AutoDemo/Program.cs) · [TypeScript](Immuno/Examples/TypeScript/tickets.ts) · [Python](Immuno/Examples/Python/tickets.py) · [Java](Immuno/Examples/Java/TicketDesk.java) · [Rust](Immuno/Examples/Rust/tickets.rs)

## See It Happen

With the .NET 8 SDK on Windows or macOS, run these commands from the repository root.

```sh
cd Immuno
dotnet run --project AutoDemo
dotnet run --project AppliedDemo
```

| What the Worker Does | Original | With Immuno |
| --- | --- | --- |
| Opens 42 as requested | Mira | Mira |
| Receives 42 and tries 99 | Leo | **IMMUNO101** |
| Opens 99 for a separate request | Leo | Leo |

Both builds use the same [application code](Immuno/AutoDemo/Program.cs). Compare it with [the generated code](Immuno/Evidence/ProtectedSource.cs.txt) or [choose another example](https://aghimir3.github.io/Immuno/#examples).

## What If the Worker Already Received the Wrong ID?

Our [first study](Research/Paper/) found a blind spot. A worker that receives 99 and reads 99 sees nothing wrong. In a supported handoff, Immuno now checks the caller’s selection before the worker runs. If 42 becomes 99, the operation stops with **IMMUNO107**.

[Rattle](https://github.com/anthropics/rattle) asks whether software can be mathematically proven to behave according to its specification. **Immuno asks whether software can recognize when its own execution contradicts the purpose of a particular operation.** To reduce developer work, Immuno infers a narrow rule from existing code and checks it at runtime. That inference can be wrong. A legitimate ticket merge can look exactly like an accidental switch.

[Try the Four Cases](https://aghimir3.github.io/Immuno/#handoffs) · [Read the Experiment and Reproduce It](Research/Operation-Handoffs.md)

## Add Immuno to Your Repository

Start in **your app's root** on Windows or macOS. Clone Immuno alongside it and build the CLI once with the .NET 8 SDK and Node 24. Check the [requirements for your project](Immuno/Integration/README.md#local-installation) before scanning.

```sh
git clone https://github.com/aghimir3/Immuno.git ../Immuno
cd ../Immuno/Immuno
npm ci --prefix Adapters --ignore-scripts --no-audit --no-fund
dotnet publish Immuno.csproj -c Release --self-contained false -o ../release
```

Open a new terminal in **your app's root** and preview the matches in a clean working copy. The final dot means this repository.

```sh
dotnet "../Immuno/release/Immuno.dll" plan .
```

If the matches make sense, apply them and check the installation. Review the diff, rebuild and run your tests.

```sh
dotnet "../Immuno/release/Immuno.dll" protect .
dotnet "../Immuno/release/Immuno.dll" verify .
git status --short
```

Depending on the project, Immuno installs a build hook or makes reversible source edits. If it creates `.immuno-sources.json`, keep that file with the changes. Before editing guarded source files, run `dotnet "../Immuno/release/Immuno.dll" unprotect .`.

**Using GitHub Actions?** [Copy the workflow](Immuno/Integration/verify.yml) and [choose which folder to check](Immuno/Integration/README.md#github-actions). You can verify committed protections or apply them just for the current build.

**Limits** · Immuno is a research prototype. It trusts the first ID, recognizes only certain synchronous patterns and can block legitimate redirects. Keep your existing access checks. [Review coverage and limitations](Immuno/BUILD.md#what-the-checks-cover).

[Setup, Tests and Limits](Immuno/BUILD.md) · [Offline Guide](Immuno/StartHere.html) · [Research](Research/README.md)
