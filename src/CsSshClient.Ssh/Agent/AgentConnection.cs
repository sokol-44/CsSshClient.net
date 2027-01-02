using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net.Sockets;

namespace CsSshClient.Ssh.Agent;

/// <summary>
/// OpenSSH agent protocol exception (FAILURE reply, malformed message, or
/// transport error with context). Messages are secret-free by construction:
/// the agent protocol carries only public keys, comments, and signatures.
/// </summary>
public sealed class SshAgentException : Exception
{
    /// <summary>Creates an agent protocol error.</summary>
    /// <param name="message">Human-readable reason (no secrets).</param>
    public SshAgentException(string message) : base(message) { }

    /// <summary>Creates an agent protocol error wrapping a transport failure.</summary>
    /// <param name="message">Human-readable reason (no secrets).</param>
    /// <param name="inner">Underlying transport exception.</param>
    public SshAgentException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Framed, serialized request/response channel to an ssh-agent (spec §2):
/// uint32 big-endian length prefix + payload, OpenSSH <c>AGENT_MAX_LEN</c>
/// cap, one in-flight request at a time (producer/consumer under a semaphore).
/// The <see cref="Stream"/> constructor is the mock-test seam; production
/// transports are <see cref="NamedPipeClientStream"/> (busy-retry built into
/// Connect) and AF_UNIX sockets.
/// </summary>
public sealed class AgentConnection : IDisposable
{
    /// <summary>OpenSSH AGENT_MAX_LEN: reject absurd length prefixes (fuzz safety).</summary>
    public const int MaxMessageLength = 256 * 1024;

    /// <summary>Default connect timeout (spec §2: agents can be busy or absent).</summary>
    public static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(2);

    /// <summary>Default per-read/write timeout so a wedged agent cannot stall auth.</summary>
    public static readonly TimeSpan DefaultIoTimeout = TimeSpan.FromSeconds(5);

    private readonly Stream _stream;
    private readonly SemaphoreSlim _ioLock = new(1, 1);
    private bool _disposed;

    /// <summary>Wraps an already-connected stream (test seam / custom transport).</summary>
    /// <param name="stream">Connected duplex stream; owned and disposed by this instance.</param>
    public AgentConnection(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
    }

    /// <summary>
    /// Opens the endpoint with timeouts. Named-pipe connect retries
    /// ERROR_PIPE_BUSY internally until the timeout (spec §2); a missing pipe
    /// (service stopped, spec §4) surfaces as <see cref="SshAgentException"/>
    /// with an actionable hint instead of a raw TimeoutException.
    /// </summary>
    /// <param name="endpoint">Resolved endpoint.</param>
    /// <param name="connectTimeout">Connect budget; null = default 2 s.</param>
    /// <returns>Connected channel; caller owns disposal.</returns>
    public static AgentConnection Open(AgentEndpoint endpoint, TimeSpan? connectTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        var timeout = connectTimeout ?? DefaultConnectTimeout;

        try
        {
            if (endpoint.Kind == AgentTransportKind.NamedPipe)
            {
                // \\.\pipe\<name> → server ".", name = remainder.
                var name = endpoint.Path[@"\\.\pipe\".Length..];
                var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.None);
                try
                {
                    pipe.Connect((int)timeout.TotalMilliseconds);
                    // NOTE: pipe streams do not support Read/WriteTimeout
                    // (CanTimeout=false); I/O budgets are enforced per request
                    // via async cancellation in Request().
                    return new AgentConnection(pipe);
                }
                catch
                {
                    pipe.Dispose(); // never leak the handle on failed connect
                    throw;
                }
            }

            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                socket.SendTimeout = (int)DefaultIoTimeout.TotalMilliseconds;
                socket.ReceiveTimeout = (int)DefaultIoTimeout.TotalMilliseconds;
                // Blocking Connect has no timeout overload; bound it via the task.
                using var cts = new CancellationTokenSource(timeout);
                // Sync agent API runs on an SSH worker thread; async connect supplies the timeout.
#pragma warning disable VSTHRD002
                socket.ConnectAsync(new UnixDomainSocketEndPoint(endpoint.Path), cts.Token)
                    .AsTask().GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
                return new AgentConnection(new NetworkStream(socket, ownsSocket: true));
            }
            catch
            {
                socket.Dispose(); // failed connect: release the socket
                throw;
            }
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or SocketException or OperationCanceledException)
        {
            // Spec §4: stopped/disabled service or wrong security context must
            // produce actionable text, not a crash. The caller (SshNetSession)
            // treats this as "agent unavailable" and falls back to other auth.
            throw new SshAgentException(
                $"agent at {endpoint.Path} unavailable ({ex.GetType().Name}: {ex.Message}). " +
                "On Windows check the agent: Get-Service ssh-agent; Start-Service ssh-agent " +
                "(or start your agent, e.g. KeeAgent). SSH_AUTH_SOCK overrides the default pipe.", ex);
        }
    }

    /// <summary>
    /// Sends one framed request and reads the framed reply. Serialized: agent
    /// protocol is strictly request/response, and auth may run concurrently
    /// with nothing else — the semaphore makes that invariant explicit.
    /// </summary>
    /// <param name="payload">Request payload (message type byte + fields).</param>
    /// <returns>Reply payload (message type byte + fields).</returns>
    public byte[] Request(byte[] payload)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.Length == 0 || payload.Length > MaxMessageLength)
        {
            throw new SshAgentException($"invalid request length {payload.Length} (1..{MaxMessageLength})");
        }

        _ioLock.Wait();
        try
        {
            // One budget for the whole exchange. Async I/O + cancellation is
            // the ONLY timeout mechanism pipes support (CanTimeout=false);
            // blocking GetResult is safe here — auth runs on a worker thread.
            using var cts = new CancellationTokenSource(DefaultIoTimeout);

            // Write: uint32 BE length + payload, then flush (pipes buffer).
            var header = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(header, (uint)payload.Length);
            // Sync agent API runs on an SSH worker thread; async I/O with
            // cancellation is the only per-request timeout on named pipes.
#pragma warning disable VSTHRD002
            _stream.WriteAsync(header, cts.Token).AsTask().GetAwaiter().GetResult();
            _stream.WriteAsync(payload, cts.Token).AsTask().GetAwaiter().GetResult();
            _stream.FlushAsync(cts.Token).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002

            // Read: length prefix validated BEFORE allocating (hostile-agent safety).
            var lenBytes = ReadExactly(4, cts.Token);
            var len = BinaryPrimitives.ReadUInt32BigEndian(lenBytes);
            if (len == 0 || len > MaxMessageLength)
            {
                throw new SshAgentException($"agent reply length {len} outside 1..{MaxMessageLength} (malformed or hostile agent)");
            }
            return ReadExactly((int)len, cts.Token);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // Transport died mid-exchange or exceeded the I/O budget (agent
            // stopped, pipe broken, wedged): wrap with context; SshNetSession
            // decides fallback.
            throw new SshAgentException($"agent I/O failed or timed out ({DefaultIoTimeout.TotalSeconds:0} s): {ex.Message}", ex);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    /// <summary>Reads exactly <paramref name="count"/> bytes, tolerating partial reads (spec §5).</summary>
    private byte[] ReadExactly(int count, CancellationToken ct)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
#pragma warning disable VSTHRD002 // sync agent helper on SSH worker thread; cancellation bounds each read
            var read = _stream.ReadAsync(buffer.AsMemory(offset, count - offset), ct).AsTask().GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
            if (read == 0)
            {
                // EOF mid-message: the agent closed the pipe/socket early.
                throw new SshAgentException($"agent closed the connection after {offset}/{count} bytes (truncated reply)");
            }
            offset += read;
        }
        return buffer;
    }

    /// <summary>Closes the transport.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return; // idempotent: session teardown may double-dispose
        }
        _disposed = true;
        _stream.Dispose();
        _ioLock.Dispose();
    }
}