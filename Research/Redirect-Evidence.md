# When Is a Redirect Legitimate?

The [handoff experiment](Operation-Handoffs.md) left two cases with identical inputs. A user chooses 42, the caller sends 99 and the worker reads 99. One request is wrong. The other follows a legitimate merge. Relabeling either case in a test changes nothing the running software can observe.

**Which ticket would this operation have read without the override?** Sometimes the application has already computed that answer.

## Experiment Plan

1. Preserve the original example. A label, a matching field name or a redirect seen in another request cannot justify changing the selected ID.
2. Take an ordinary caller that first looks up a destination using the original ID. A missing entry falls back to that same ID. The caller then chooses between a delivery override and the local result and calls an existing lookup worker.
3. Infer the comparison from the code. Reuse the result of this invocation, without issuing another read, running repository tests during installation, consulting a model or asking developers for rules.
4. Measure the previous and current installers on the same source. Count worker entries as well as returned records. Test a recorded merge, stale and unrelated deliveries, a second key substitution inside the worker, and a fresh request after a stop.
5. Include a bad mapping as a control. An application can be internally consistent and still be wrong about the business decision. Report the failure with the successful cases.

## What the Code Already Knows

Here is the whole caller from [the sample application](../Immuno/Resolutions/Program.cs).

```csharp
public string Open(int ticket)
{
    var target = Links.GetValueOrDefault(ticket, ticket);
    return Read(Delivery ?? target);
}
```

Read that first line as “look up where this ticket went, or keep the ticket I started with.” The second line permits a different value to reach the worker. That gives Immuno two values it can compare.

For a supported call, the installer recognizes a typed ID-to-ID field, the input used as both key and default, and the local result used as the fallback in a direct call to a guarded reader. The [generated build hook](../Immuno/Weaving/Weave.source) changes just the worker argument in the compiled copy.

```csharp
return Read(global::ImmunoInjected.Scope.Handoff(target, Delivery ?? target));
```

The app still computes the destination once. Immuno compares the delivered value with that local result before calling the worker. The worker independently checks the key it actually reads. The next request starts over. There is no learned list of exceptions, extra map read, model call or new developer annotation.

| Request for 42 | Expected ID | Delivered ID | Outcome |
| --- | --- | --- | --- |
| Only ticket 7 has a link to 99 | 42 | 99 | Stopped before dispatch |
| 42 now points to 99 | 99 | 99 | Read 99 |
| Same merge, stale delivery | 99 | 42 | Stopped before dispatch |
| 99 also points to 77 | 99 | 77 | Stopped before dispatch |
| A different operation skips the map | 42 | 99 | Stopped before dispatch |
| The link for 42 was removed | 42 | 99 | Stopped before dispatch |
| The map wrongly points to 77 | 77 | 77 | **Wrong record returned** |

After 42 resolves to 99, a new request starting at 99 can resolve to 77. The first request cannot follow that second hop. A lookup with a literal key or default retains the original ID check in the supported examples. An unrecognized caller may be skipped. See the [exact patterns and limits](../Immuno/BUILD.md#caller-to-worker-handoffs).

## What Changed in the Experiment

We ran the [same application](../Immuno/Resolutions/) unprotected, with [revision 89f095a](https://github.com/aghimir3/Immuno/tree/89f095a3e8be3df3e6a49a8cc290388419b5d972) and with the updated installer. Each column covers 16 cases in each of five implementations. Each case records the result and how many times the worker entered its body.

| Outcome Across 80 Runs per Column | Unprotected | Previous Installer | Updated Installer |
| --- | ---: | ---: | ---: |
| Mismatch stopped before worker entry | 0 | 5 | 45 |
| Wrong key stopped inside worker | 0 | 5 | 5 |
| Expected reads completed | 25 | 25 | 25 |
| Wrong reads completed, including the bad map control | 55 | 45 | 5 |

The previous installer already allowed the recorded merge because it skipped the caller that used the map. The gain was **40 additional early stops** while preserving the expected reads. All five remaining wrong reads came from the deliberately bad record. These are repeated, controlled examples of one pattern. They give no estimate of coverage or error rates in real repositories.

The original [merge with no visible evidence](Operation-Handoffs.md) still stops even when a person knows the redirect was legitimate. That case is outside the 80 runs above. A test label cannot change the result of an otherwise identical call.

## Reproduce It

Use the [test prerequisites](../Immuno/Integration/README.md#local-installation) and start at the repository root.

```sh
cd Immuno
npm ci --prefix Adapters --ignore-scripts --no-audit --no-fund
dotnet run -c Release --project Checks -- --resolutions
dotnet run -c Release --project Checks -- --handoffs
```

The [harness](../Immuno/Checks/HandoffChecks.cs) works on temporary copies. It compares each implementation with independent expectations, checks coverage and emitted lookup counts, verifies a repeat installation and checks byte-for-byte removal. The [current output](../Immuno/Evidence/resolutions.txt) prints one shared set of rows for each phase. The [previous output](../Immuno/Evidence/resolutions-89f095a.txt) shows the same 16 cases with the earlier installer. To repeat that comparison, build the previous revision in a separate checkout, use its CLI to protect a fresh copy of the current `Immuno/Resolutions` folder and run the programs with the commands in the harness.

As a separate local check, we renamed the selector, map, fallback local and delivery field and replaced the three ticket IDs. All 16 results and worker counts stayed the same in every implementation. A clean reinstall produced byte-identical protected files.

## What Still Requires Trust

The installer can identify the destination the caller computed. Only the application can establish who may change the map, whether the record is current and whether the user may access the destination. A caller-controlled map, an upstream ID already changed, or a change after the lookup can defeat the inference. Keep authorization on the destination. A preview that says `resolved via` identifies exactly which field needs scrutiny.

The next useful test is to look for independent evidence in existing write paths. For example, can the installer distinguish a map maintained by a merge operation from one filled directly from request data? This version makes no such claim.
