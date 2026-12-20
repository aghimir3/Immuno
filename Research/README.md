# The Idea Behind Immuno

What if each part of an application could recognize a problem locally, stop the affected request and let the rest of the application keep working?

## Research Paper

[**Immuno and the Wrong-Record Problem**](Paper/Immuno-Research-Paper.pdf) examines when a local check can preserve a caller’s choice in C#, Python and TypeScript. The [paper and replication materials](Paper/) include the editable manuscript, test results, rerun script and citation.

## Guides and Experiments

The [operation handoff experiment](Operation-Handoffs.md) follows up on the paper with a test of the installer. It measures whether the worker actually ran when a caller passed the wrong ID, and shows where an inferred rule can be wrong.

The [redirect experiment](Redirect-Evidence.md) asks when a different ID is correct. It tests an existing merge lookup, a stale delivery after revocation and the case where the merge record itself is wrong.

Start with the [interactive demo](https://aghimir3.github.io/Immuno/) or read the guides below. Each guide also works offline from its HTML file in this directory. The following experiments are independent of the installer.

- [Software Immune System](https://aghimir3.github.io/Immuno/Research/software-immune-system.html) explores the biological analogy, related research and limits of the idea.
- [Immuno Runtime](https://aghimir3.github.io/Immuno/Research/Runtime/StartHere.html) walks through the C# implementation of selection, permissions, cancellation and retry.
- [Seedling](https://aghimir3.github.io/Immuno/Research/Seedling/StartHere.html) explores how small programs can grow from examples.

The smaller C# demos in this directory accompany the research notes.
