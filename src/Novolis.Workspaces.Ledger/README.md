# Novolis.Workspaces.Ledger

Generic work-item ledger for a multi-repo checkout. A work item records intent against
the whole forest. Footprint and impact are computed from current SHAs and an injected
dependency graph. The library has no Novolis platform literals, no package-map format,
and no agent hooks.

## Install

```powershell
dotnet add package Novolis.Workspaces.Ledger
```

## Quick start

```csharp
var ledger = WorkLedger.Open(ledgerRoot);
var item = ledger.Create("0002", "observe-forest", "Observe the forest", "Status prints the full matrix.");
ledger.SetActive(item.Id);
ledger.AppendObservation(item.Id, "note", "Loop 2 opened.");
```
