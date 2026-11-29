// DebugLog (0.1.2) is process-wide static state: a parallel test class could
// observe SessionDiagnosticsTests' Trace level or captured lines, so the whole
// assembly runs serially.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
