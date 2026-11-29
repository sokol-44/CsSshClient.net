namespace LightSshClient.Core.Models;

public sealed record SessionProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = string.Empty;
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = 22;
    public string Username { get; init; } = string.Empty;
    public string? PrivateKeyPath { get; init; }
    public string FontFamily { get; init; } = "Cascadia Mono, Consolas, Monospace";
    public double FontSize { get; init; } = 14.0;
    public int ScrollbackLines { get; init; } = 5000;
    public DateTimeOffset LastUsedUtc { get; init; } = DateTimeOffset.UtcNow;
}
