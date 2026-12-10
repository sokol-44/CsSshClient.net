namespace CsSshClient.Fuzz;

/// <summary>
/// Assertion failure surfaced to the libFuzzer harness as a crash (unexpected
/// invariant violation worth recording as a finding).
/// </summary>
/// <param name="message">Invariant description.</param>
internal sealed class FuzzAssertionException(string message) : Exception(message);
