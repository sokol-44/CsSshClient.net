using System.Text;
using LightSshClient.Core.CommandLine;

namespace LightSshClient.Fuzz.Targets;

/// <summary>
/// Fuzz target: <see cref="CommandLineParser.TryParse"/> (BCL-only argv parser).
/// Input = UTF-8 argv elements separated by NUL bytes. Contract: TryParse never
/// throws and always sets error on false — any exception is a finding. On
/// success the options are exercised through <c>ToProfile()</c> so downstream
/// mapping code gets coverage too.
/// </summary>
internal static class CliTarget
{
    /// <summary>Parses one hostile argv vector.</summary>
    /// <param name="data">NUL-separated UTF-8 arguments.</param>
    public static void Run(ReadOnlySpan<byte> data)
    {
        // NUL split: argv cannot contain NUL on any real platform, so it is a
        // safe separator that libFuzzer can mutate freely.
        var text = Encoding.UTF8.GetString(data);
        var args = text.Split('\0');

        // Contract check: TryParse must not throw for ANY input.
        var ok = CommandLineParser.TryParse(args, out var options, out var error);
        if (!ok)
        {
            if (string.IsNullOrEmpty(error))
            {
                throw new FuzzAssertionException("TryParse returned false without an error message");
            }
            return;
        }
        if (error is not null)
        {
            throw new FuzzAssertionException($"TryParse returned true with error '{error}'");
        }

        // Exercise the profile mapping on every successful parse.
        var profile = options.ToProfile();
        if (profile.Port != options.Port)
        {
            throw new FuzzAssertionException("ToProfile lost the port");
        }
    }
}
