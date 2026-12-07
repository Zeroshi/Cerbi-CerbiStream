using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace CerbiStream.Tests;

/// <summary>
/// Asserts the lean CerbiStream core restore graph has no cloud/vendor SDKs.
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
    public void CoreProjectAssets_HaveNoForbiddenCloudVendorPackages()
    {
        var assetsFiles = FindCoreProjectAssets().ToArray();
        Assert.True(
            assetsFiles.Length > 0,
            "Expected LoggingStandards/obj/**/project.assets.json after restore/build. " +
            "Run `dotnet restore LoggingStandards/CerbiStream.csproj` before these tests.");

        var offenders = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var assetsPath in assetsFiles)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(assetsPath));
            if (!doc.RootElement.TryGetProperty("libraries", out var libraries))
                continue;

            foreach (var library in libraries.EnumerateObject())
            {
                // library names look like "AWSSDK.SQS/4.0.2.14"
                var id = library.Name.Split('/')[0];
                if (IsForbidden(id))
                    offenders.Add($"{id} (from {Path.GetFileName(Path.GetDirectoryName(assetsPath))}/{Path.GetFileName(assetsPath)})");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "CerbiStream core project.assets.json contains forbidden packages:\n - " +
            string.Join("\n - ", offenders));
    }

    [Fact]
    public void CoreAssembly_Directory_HasNoForbiddenCloudVendorDllsBesideCore()
    {
        // When tests reference add-ons, those DLLs sit next to the test host — so we inspect only
        // the CerbiStream.dll reference closure plus the packed nupkg when present.
        var packed = FindPackedCoreNupkg();
        if (packed == null)
        {
            // Pack step may not have run in this test invocation; assets.json check is authoritative.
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

    private static IEnumerable<string> FindCoreProjectAssets()
    {
        var roots = new[]
        {
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "LoggingStandards", "obj")),
            Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "LoggingStandards", "obj")),
        };

        foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            foreach (var file in Directory.GetFiles(root, "project.assets.json", SearchOption.AllDirectories))
                yield return file;
        }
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
