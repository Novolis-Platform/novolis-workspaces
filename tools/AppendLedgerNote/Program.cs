using Novolis.Workspaces.Ledger;

if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: AppendLedgerNote <ledger-root> <id> <text>");
    return 1;
}

var ledger = WorkLedger.Open(args[0]);
ledger.AppendObservation(args[1], "note", args[2]);
Console.WriteLine($"Appended observation to {args[1]}.");
return 0;
