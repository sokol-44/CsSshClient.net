using System.Runtime.CompilerServices;

// Headless VM tests drive internal seams (e.g. DiagnosticsViewModel.Flush).
[assembly: InternalsVisibleTo("CsSshClient.Desktop.Tests")]
