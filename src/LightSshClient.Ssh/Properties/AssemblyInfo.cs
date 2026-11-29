using System.Runtime.CompilerServices;

// Expose internal helpers (AuthenticationPromptBridge) to the test project so
// prompt semantics can be verified without a live SSH server.
[assembly: InternalsVisibleTo("LightSshClient.Ssh.Tests")]