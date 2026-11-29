# Threading & Rendering Rules

- `ShellStream` reads run on a background thread. XtermSharp is not thread-safe: guard `Feed`, `Resize`, and render reads with a `System.Threading.Lock`, and never await I/O while holding it.
- `DataReceived` memory is valid only for the callback duration; copy if retaining it.
- Batch UI redraws with a ~16 ms DispatcherTimer and a dirty flag; never `Dispatcher.UIThread.Post` per network packet.
- Cancelling the read loop before disposing `ShellStream` / `SshClient` is required to avoid `ObjectDisposedException` races.
