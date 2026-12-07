using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace CerbiStream.Tests;

/// <summary>
/// Asserts the lean CerbiStream core assembly does not reference cloud/vendor SDKs.
/// </summary>
public class CoreDependencyClosureTests
{
    private static readonly string[] ForbiddenNameFragments =
    {
        "AWSSDK",
        "Azure.Messaging",
        "Azure.Storage",
        "Google.Cloud",
        "RabbitMQ",
        "Datadog",
        "ApplicationInsights",
        "SqlClient",
        "OpenTelemetry",
    };

    [Fact]
    public void CoreAssembly_HasNoForbiddenCloudVendorReferences()
    {
        var core = typeof(CerbiStream.Configuration.CerbiStreamExtensions).Assembly;
        var referenced = core.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var offenders = referenced
            .Where(IsForbidden)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.True(
            offenders.Length == 0,
            "CerbiStream core references forbidden cloud/vendor assemblies: " + string.Join(", ", offenders));
    }

    [Fact]
    public void CoreAssembly_Directory_HasNoForbiddenCloudVendorDllsBesideCore()
    {
        // When tests reference add-ons, those DLLs sit next to the test host — so we inspect only
        // the CerbiStream.dll reference closure (previous test) plus the packed nupkg when present.
        var packed = FindPackedCoreNupkg();
        if (packed == null)
        {
            // Pack step may not have run in this test invocation; reference-assembly check is enough.
            return;
        }

        var extractDir = Path.Combine(Path.GetTempPath(), "cerbistream-core-nupkg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(extractDir);
        try
        {
            System.IO.Compression.ZipFile.ExtractToDirectory(packed, extractDir);
            var dlls = Directory.GetFiles(extractDir, "*.dll", SearchOption.AllDirectories)
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Cast<string>()
                .ToArray();

            // The nupkg should only contain CerbiStream.dll per TFM — never cloud SDKs.
            var offenders = dlls.Where(IsForbidden).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.True(
                offenders.Length == 0,
                "Core nupkg contains forbidden assemblies: " + string.Join(", ", offenders));

            Assert.Contains(dlls, d => string.Equals(d, "CerbiStream", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            try { Directory.Delete(extractDir, recursive: true); } catch { /* ignore */ }
        }
    }

    private static bool IsForbidden(string assemblyName)
    {
        return ForbiddenNameFragments.Any(f =>
            assemblyName.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static string? FindPackedCoreNupkg()
    {
        var roots = new[]
        {
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "artifacts", "nupkgs")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "LoggingStandards", "bin", "Release")),
            Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "artifacts", "nupkgs")),
        };

        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            var match = Directory.GetFiles(root, "CerbiStream.*.nupkg", SearchOption.AllDirectories)
                .Where(f => !Path.GetFileName(f).Contains(".All.", StringComparison.OrdinalIgnoreCase))
                .Where(f => !Path.GetFileName(f).Contains("symbols", StringComparison.OrdinalIgnoreCase))
                .Where(f =>
                {
                    var name = Path.GetFileName(f);
                    // Exclude add-on packages: CerbiStream.Aws.*, etc.
                    var after = name.Substring("CerbiStream.".Length);
                    return char.IsDigit(after[0]);
                })
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
            if (match != null) return match;
        }

        return null;
    }
}
