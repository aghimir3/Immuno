# Immuno and the Wrong-Record Problem

*A study of record selection in C#, Python and TypeScript*

The Immuno Project, 20 December 2026. Research preprint, 8 pages.

[Read the paper (PDF)](Immuno-Research-Paper.pdf) · [Download the editable manuscript (Word)](Immuno-Research-Paper.docx?raw=1) · [Download the replication package (ZIP)](Immuno-Replication.zip?raw=1)

## Findings

A user can open tickets 42 and 99. If the user chooses 42 and the worker reads 99, both records pass the same permission check. What evidence would let the worker catch the switch?

In 24 controlled cases, we varied the caller’s selection, the ID at function entry and the lookup key. When the function received the correct ID, the guard allowed all six matching lookups and stopped all six substitutions. When the function received the wrong ID, six calls returned the wrong record and six blocked a correction.

A separate C# host kept the original selection before dispatch. It released both matching deliveries and stopped both mismatches. These counts describe the synthetic cases in the study. They cannot estimate error rates in deployed applications.

## Reproduce the Study

The [replication package](Immuno-Replication.zip?raw=1) includes the exact source used in the study (`e50b796`), instructions, a PowerShell script, three CSV tables, console output, selected GitHub Actions logs and a BibTeX record. After extracting the package, run `./Reproduce.ps1 -Results ./rerun` in PowerShell 7 on Windows. The script checks the bundled source and builds it in a temporary directory. You can reproduce the study without the original Git history.

## Suggested Citation

The Immuno Project. “Immuno and the Wrong-Record Problem.” Research preprint, December 20, 2026. [GitHub](https://github.com/aghimir3/Immuno/tree/main/Research/Paper).
