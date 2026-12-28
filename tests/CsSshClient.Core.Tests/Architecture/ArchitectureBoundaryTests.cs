using System.Reflection;
using CsSshClient.Core.Models;
using Xunit;

namespace CsSshClient.Core.Tests.Architecture;

/// <summary>
/// Lightweight architecture guardrails (CS-06): keep Core independent of Desktop/Ssh/UI/SSH.NET.
/// Reflection-based on purpose (no new NuGet dependency).
/// </summary>
public sealed class ArchitectureBoundaryTests
{
    /// <summary>Core Assembly Does Not Reference Disallowed Assemblies.</summary>
    [Fact]
    public void CoreAssembly_DoesNotReference_DisallowedAssemblies()
    {
        var core = typeof(SessionProfile).Assembly;
        var referenced = core.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();

        string[] disallowed =
        [
            "CsSshClient.Desktop",
            "CsSshClient.Ssh",
            "SSH.NET",
            "Renci.SshNet",
            "Avalonia",
            "Avalonia.Desktop",
            "Avalonia.Controls"
        ];

        var violations = referenced
            .Where(name => disallowed.Any(bad => name.Equals(bad, StringComparison.OrdinalIgnoreCase) || name.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        Assert.True(violations.Length == 0, $"Core must not reference disallowed assemblies: {string.Join(", ", violations)}");
    }

    /// <summary>Core Assembly Public Types Do Not Expose Disallowed Namespaces.</summary>
    [Fact]
    public void CoreAssembly_PublicTypes_DoNotExposeDisallowedNamespaces()
    {
        var core = typeof(SessionProfile).Assembly;
        string[] disallowedNamespaces = ["Avalonia", "Renci.SshNet", "CsSshClient.Desktop", "CsSshClient.Ssh"];

        var violations = new List<string>();
        foreach (var type in core.GetExportedTypes())
        {
            InspectType(type, disallowedNamespaces, violations);
        }

        Assert.True(violations.Count == 0, "Core public API exposes disallowed namespace types:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    /// <summary>Inspect Type.</summary>
    /// <param name="type">The type.</param>
    /// <param name="disallowedNamespaces">The disallowed namespaces.</param>
    /// <param name="violations">The violations.</param>
    private static void InspectType(Type type, string[] disallowedNamespaces, List<string> violations)
    {
        CheckType(type.BaseType, type.FullName + " : base", disallowedNamespaces, violations);
        foreach (var iface in type.GetInterfaces())
        {
            CheckType(iface, type.FullName + " : interface", disallowedNamespaces, violations);
        }

        foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            CheckType(prop.PropertyType, type.FullName + "." + prop.Name, disallowedNamespaces, violations);
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            CheckType(method.ReturnType, type.FullName + "." + method.Name + " return", disallowedNamespaces, violations);
            foreach (var p in method.GetParameters())
            {
                CheckType(p.ParameterType, type.FullName + "." + method.Name + "(" + p.Name + ")", disallowedNamespaces, violations);
            }
        }
    }

    /// <summary>Check Type.</summary>
    /// <param name="type">The type.</param>
    /// <param name="context">The context.</param>
    /// <param name="disallowedNamespaces">The disallowed namespaces.</param>
    /// <param name="violations">The violations.</param>
    private static void CheckType(Type? type, string context, string[] disallowedNamespaces, List<string> violations)
    {
        if (type is null) return;
        var ns = type.Namespace ?? string.Empty;
        if (disallowedNamespaces.Any(bad => ns.Equals(bad, StringComparison.Ordinal) || ns.StartsWith(bad + ".", StringComparison.Ordinal)))
        {
            violations.Add(context + " -> " + type.FullName);
        }

        if (type.IsGenericType)
        {
            foreach (var arg in type.GetGenericArguments())
            {
                CheckType(arg, context + "<generic>", disallowedNamespaces, violations);
            }
        }

        if (type.HasElementType)
        {
            CheckType(type.GetElementType(), context + " element", disallowedNamespaces, violations);
        }
    }
}

