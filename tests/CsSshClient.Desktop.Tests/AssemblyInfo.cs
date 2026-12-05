using Xunit;

// 0.1.40 T4: RuntimeStage and CrashDiagnostics are process-wide statics, so the
// Desktop suite runs serially (same reason as the Ssh suite's DebugLog tests).
[assembly: CollectionBehavior(DisableTestParallelization = true)]
