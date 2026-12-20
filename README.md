# Immuno | Build-In Defenses for Your Code

[Try the Interactive Demo](https://aghimir3.github.io/Immuno/) · [Integration Guide](Immuno/Integration/README.md) · [Research Paper (PDF)](Research/Paper/Immuno-Research-Paper.pdf) · [Research Notes](https://aghimir3.github.io/Immuno/Research/software-immune-system.html)

## What if software could inherit an understanding of what it was created to do, and recognize when its own execution begins to contradict that purpose?

That’s our aspiration for Immuno. **We haven’t achieved it yet.**

We’d love your help. Has an app ever done something you allowed but never asked for? [Share an example](https://github.com/aghimir3/Immuno/issues/new). Ideas, test cases and pull requests are welcome too.

## What Immuno Can Do Today

Immuno adds local checks to C#, TypeScript, and Python to catch a request reading the wrong record, even when both records are allowed.

Mira can open tickets **42** and **99**. She picks **42**. A worker accidentally fetches **99**.

Both tickets pass the permission check. **How do you catch the switch?**

In supported functions, Immuno remembers the ID the function received and checks it before the lookup. Only the mismatched request stops in this demo. The code runs locally without a model, API key or background service.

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

Both builds use the same [application code](Immuno/AutoDemo/Program.cs). Compare it with [the generated C#](Immuno/Evidence/ProtectedSource.cs.txt) or see the [Python](Immuno/Examples/Python/tickets.py) and [TypeScript](Immuno/Examples/TypeScript/tickets.ts) versions.

What if the worker receives the wrong ID from the start? [Immuno and the Wrong-Record Problem](Research/Paper/) explores that limit across all three languages. The accompanying data and script let you repeat the experiments.

## Add Immuno to Your Repository

Start in **your app's root** on Windows or macOS. Clone Immuno alongside it and build the CLI once with the .NET 8 SDK. For TypeScript, use Node 24 and run the npm step. For Python, have Python 3.13 or 3.14 on your path.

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

- **C#** uses a build hook. Your original C# files stay unchanged.
- **Python and TypeScript** get reversible source edits. Keep `.immuno-sources.json` and run `dotnet "../Immuno/release/Immuno.dll" unprotect .` before editing guarded files.

**Using GitHub Actions?** [Copy the workflow](Immuno/Integration/verify.yml) and [choose which folder to check](Immuno/Integration/README.md#github-actions). You can verify committed protections or apply them just for the current build.

This is a research prototype. The first ID must already be trusted. Keep your access checks. Coverage is limited to recognized synchronous patterns, and legitimate key changes can be blocked. Review the diff and test your app.

[Setup, Tests and Limits](Immuno/BUILD.md) · [Offline Guide](Immuno/StartHere.html) · [Research](Research/README.md)
