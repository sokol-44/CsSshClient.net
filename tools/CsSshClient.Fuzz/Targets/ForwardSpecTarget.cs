using System.Text;
using CsSshClient.Core.Models;

namespace CsSshClient.Fuzz.Targets;

/// <summary>
/// Fuzz target: <see cref="ForwardSpecParser.TryParse"/> for hostile forward specs.
/// Input = UTF-8 text split by NUL into (kind, spec) pairs; covers local/remote/dynamic.
/// Contract: TryParse never throws; false => error; true => valid invariant fields.
/// </summary>
internal static class ForwardSpecTarget
{
    /// <summary>Parses one hostile forward-spec input.</summary>
    /// <param name="data">NUL-separated UTF-8: kind-byte/spec text.</param>
    public static void Run(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0) return;
        var kind = (ForwardKind)(data[0] % 3);
        var text = Encoding.UTF8.GetString(data[1..]);

        // Also try splitting as "kind\0spec" style payloads.
        var parts = text.Split('\0');
        foreach (var spec in parts)
        {
            var ok = ForwardSpecParser.TryParse(spec, kind, out var forward, out var error);
            if (!ok)
            {
                if (string.IsNullOrEmpty(error))
                    throw new FuzzAssertionException("ForwardSpecParser returned false without error");
                continue;
            }

            if (error is not null)
                throw new FuzzAssertionException($"ForwardSpecParser returned true with error '{error}'");
            if (forward.Kind != kind)
                throw new FuzzAssertionException("ForwardSpecParser lost kind");
            if (forward.BoundPort is < 0 or > 65535)
                throw new FuzzAssertionException($"ForwardSpecParser produced invalid bound port {forward.BoundPort}");
            if (kind == ForwardKind.Dynamic)
            {
                if (forward.DestinationHost.Length != 0 || forward.DestinationPort != 0)
                    throw new FuzzAssertionException("Dynamic forward must not carry destination");
            }
            else
            {
                if (string.IsNullOrWhiteSpace(forward.DestinationHost))
                    throw new FuzzAssertionException("Non-dynamic forward lost destination host");
                if (forward.DestinationPort is < 1 or > 65535)
                    throw new FuzzAssertionException($"ForwardSpecParser produced invalid destination port {forward.DestinationPort}");
            }
        }
    }
}