# Keeping a Request Intact Across a Handoff

**Rattle asks** “Can we mathematically prove that software behaves according to its specification?”

**Immuno asks** “Can software recognize when its own execution contradicts the purpose of a particular operation?”

These are our framing questions. A specification can describe a particular operation too. The difference is what a developer supplies and what the tool can claim. Immuno looks for evidence of a request in existing code and checks a small, inferred relationship at runtime. It cannot prove that the relationship captures the user's purpose.

**Result** · In this controlled experiment the old guard returned the wrong record in 10 of 40 cases. The new check stopped those 10 before the worker ran. It also blocked a deliberately valid merge in a separate control. [Try the cases](https://aghimir3.github.io/Immuno/#handoffs).

## What We Can Learn

| Idea | How It Changes Immuno |
| --- | --- |
| Rattle's [guide](https://github.com/anthropics/rattle/blob/main/rattle/docs/GUIDE.md) separates what a caller establishes from what a function promises. | Look one call earlier. Capture the ID where the operation starts, before the worker receives a possibly changed ID. |
| The [independent Rattle guide](https://rattlelang.dev/) lets readers inspect the intended behavior separately from the generated draft. | Show the inferred relationship, the two methods and the reason to review a redirect. Keep preview, installation and observed behavior distinct. |
| Several implementations share one specification in the [compression example](https://github.com/anthropics/rattle/blob/main/rattle/examples/zlib/README.md). | Give every adapter the same behavioral test and compare actual outcomes to an expectation independent of each generator. |
| The [threat model](https://github.com/anthropics/rattle/blob/main/rattle/docs/THREAT_MODEL.md) names what a result depends on. | Include a case the check must miss and a valid redirect it could block. Publish both alongside successful stops. |

## Experiment Plan

The [first study](Paper/) exposed a blind spot. A worker that receives 99 and reads 99 sees perfect agreement, even if its caller started with 42. Can the installer protect the earlier decision without a developer adding an annotation, writing a rule or changing an API?

1. Run an ordinary application with two allowed tickets. Put the substitution in a caller that forwards to a lookup. Measure the current release first.
2. Infer one narrow relationship from existing code. The caller and its lookup share one typed ID on the same object. The caller may substitute another ID. The worker already qualifies for a direct lookup check.
3. Compare the selected and delivered IDs before dispatch. Keep the worker's independent key check. Use the existing installation, verification and removal commands.
4. Vary the initial ID, delivery and lookup independently. Count whether the worker ran as well as what it returned. Exercise a fresh request after a stop. Include unsupported and intentionally redirected calls.
5. Require the same behavior across adapters, reproducible edits and exact rollback. Keep the old paper and replication package unchanged.

The design budget is zero new application dependencies, zero handwritten contracts and no model or service at runtime. A passing experiment is evidence for these fixtures only.

## What Changed

Suppose Mira can open tickets 42 and 99. She chooses 42. The caller has an optional replacement ID, and the worker has a separate override for its lookup. Here is the essential part of the [unmodified app](../Immuno/Handoffs/Program.cs).

```csharp
public string Open(int ticket) => Read(Delivery ?? ticket);

public string Read(int ticket)
{
    Calls++;
    return titles[Key ?? ticket];
}
```

If `Delivery` is 99, the original worker receives 99. Looking up 99 satisfies its local check. The installer now recognizes that the caller can pass either its original ID or a replacement to a worker that performs a guarded lookup. It checks the chosen value before the call. The worker keeps its own check.

| Point in the Operation | What Immuno Uses | What It Does |
| --- | --- | --- |
| Caller entry | The first observed ID, 42 | Trusts it for this operation. |
| Handoff | The value the caller is about to pass | Stops a switch to 99 with `IMMUNO107` before the worker body. |
| Lookup | The key the worker is about to use | Stops a switch to 99 with `IMMUNO101` before the map read. |
| Next request | Its own initial ID | A separate request for 99 can read 99. |

The [matching rules](../Immuno/BUILD.md#caller-to-worker-handoffs) are deliberately narrow. The tool finds a direct reader first, then checks callers in the same class or implementation block. This works in either source order. The hot path adds a comparison at the handoff and evaluates the fallback once. There is no remote decision, persistent request history or separate policy file. We did not benchmark latency.

## Results

The [five implementations](../Immuno/Handoffs/) each ran all eight combinations of selected ID, delivered ID and lookup key using 42 and 99. These are 40 executions of eight scenarios. The [test oracle](../Immuno/Checks/HandoffChecks.cs) derives expected results independently of the adapters. The first statement in each worker increments a counter, so returning an error after entering the worker would fail the early-stop test.

| Scenario | Runs | [Previous Version](../Immuno/Evidence/handoffs-78c1b10.txt) | [Current Version](../Immuno/Evidence/handoffs.txt) |
| --- | ---: | --- | --- |
| All three IDs agree | 10 | Correct record | Correct record |
| Only the lookup changes | 10 | Stopped at lookup | Stopped at lookup |
| Delivery changes and the lookup follows it | 10 | Wrong record returned | Stopped before dispatch |
| Delivery changes and the lookup would switch back | 10 | Stopped the correction at lookup | Stopped before dispatch |

In the last row the worker never gets to correct the ID. We chose to stop the contradictory handoff. This experiment measures dispatch integrity, not whether the final value might happen to be correct.

### Five Additional Controls per Implementation

| Control | Observed Outcome |
| --- | --- |
| Caller reassigns the parameter before forwarding | The check stops the switch before worker entry. |
| Caller explicitly computes a different ID with arithmetic | The caller is outside this pattern. The worker accepts the new ID. |
| Ticket 42 legitimately merged into 99 | **False positive.** The fallback is identical to a mistaken substitution. The worker does not run. |
| An earlier component changed 42 to 99 before the first observed method | **Miss.** All observed IDs agree on 99. The caller's original choice is absent. |
| Fresh request after a stop | The worker runs once and returns the requested title. |

The merge and upstream labels supply context to the reviewer. The code has no independent signal about the merge or the earlier selection. No population-level error rate follows from these synthetic cases. Review intentional redirects, keep authorization checks and test the deployed build. A local exception or early return cannot undo other side effects.

## Reproduce Locally

Use the [test prerequisites](../Immuno/Integration/README.md#local-installation) and start at the repository root. This builds and runs only the included fixtures in a temporary test directory.

```sh
cd Immuno
npm ci --prefix Adapters --ignore-scripts --no-audit --no-fund
dotnet run -c Release --project Checks -- --handoffs
```

The focused run checks 13 rows per implementation before and after installation. It prints one set of actual rows per phase, compares every implementation with the same expectations, and checks preview, installation, build coverage and rollback. Read the [captured output](../Immuno/Evidence/handoffs.txt).

To repeat the historical comparison, build the [previous revision](https://github.com/aghimir3/Immuno/tree/78c1b10ef788f1592aa2e1586cef536bc9784ed8) in a separate checkout and use its CLI to protect a fresh copy of the current `Immuno/Handoffs` folder. Use the same fixture commands as the test harness. The older CLI only protects the worker. Keep the old and new copies separate.

## The Next Question

Could a trusted, existing record of a merge justify a redirect for this request alone? A useful next test would require that evidence to be specific to the original ID, the replacement and the active operation. Learning that a redirect happened often would be insufficient.

The [follow-up experiment](Redirect-Evidence.md) tests this idea on a caller that already computes the destination. The original label-only merge above still stops.
