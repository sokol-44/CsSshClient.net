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

        // 0.1.26 T4: exercise the post-0.1.5 ToProfile mappings (keepalive,
        // connect timeout, answerback, proxy jump, compression) so the profile
        // plumbing downstream of the CLI parser is covered too.
        if (profile.KeepAliveInterval != (options.KeepAliveInterval ?? 15))
        {
            throw new FuzzAssertionException($"ToProfile lost KeepAliveInterval (got {profile.KeepAliveInterval}, want {options.KeepAliveInterval ?? 15})");
        }
        if (profile.ConnectTimeout != (options.ConnectTimeout ?? 10))
        {
            throw new FuzzAssertionException($"ToProfile lost ConnectTimeout (got {profile.ConnectTimeout}, want {options.ConnectTimeout ?? 10})");
        }
        if (profile.Answerback != (options.Answerback ?? string.Empty))
        {
            throw new FuzzAssertionException($"ToProfile lost Answerback (got '{profile.Answerback}', want '{options.Answerback ?? string.Empty}')");
        }
        if (profile.Compression != (options.Compression ?? "none"))
        {
            throw new FuzzAssertionException($"ToProfile lost Compression (got '{profile.Compression}', want '{options.Compression ?? "none"}')");
        }
        if (profile.ProxyJump != options.ProxyJump)
        {
            throw new FuzzAssertionException($"ToProfile lost ProxyJump (got '{profile.ProxyJump}', want '{options.ProxyJump}')");
        }
    }
}
