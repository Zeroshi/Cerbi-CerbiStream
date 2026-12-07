using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using CerbiStream.Configuration;
using log4net.Config;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;
using Serilog;
using System.Reflection;
using ILogger = Microsoft.Extensions.Logging.ILogger;

// Real-sink BenchmarkDotNet suite. Unlike CerbiStream.BenchmarkTests (external), every logger
// keeps its real provider and writes to a real sink (console redirected to TextWriter.Null, or file).
if (args.Length > 0 && args[0] == "verify") { Verify.Run(); return; }
BenchmarkSwitcher.FromAssembly(typeof(RealSinkBench).Assembly).Run(args);

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 10)]
[MinColumn, MaxColumn, MeanColumn, MedianColumn]
public class RealSinkBench
{
    const string Dir = "/tmp/cerbi-realsink-bench-files";
    const string Tpl = "Order {OrderId} processed in {Ms} ms";
    int _i;

    ILogger _melConsole, _serilogConsole, _nlogConsole, _log4netConsole;
    ILogger _cerbiSync, _cerbiAsyncConsole, _cerbiForPerformance, _cerbiLeanPlainConsole;
    ILogger _serilogAsyncConsole;
    ILogger _serilogFile, _serilogAsyncFile, _nlogFile, _log4netFile;
    ILogger _govOverSerilogFile, _govOverMelConsole;
    readonly List<IDisposable> _disposables = new();
    TextWriter _origOut;

    static ILogger FromServices(Action<IServiceCollection> cfg, List<IDisposable> keep)
    {
        var s = new ServiceCollection();
        cfg(s);
        var p = s.BuildServiceProvider();
        keep.Add(p);
        return p.GetRequiredService<ILoggerFactory>().CreateLogger("Bench");
    }

    [GlobalSetup]
    public void Setup()
    {
        Directory.CreateDirectory(Dir);
        _origOut = Console.Out;
        Console.SetOut(Verify.Enabled ? Verify.Counter : TextWriter.Null);
        var gov = Path.Combine(AppContext.BaseDirectory, "gov.json");

        _melConsole = FromServices(s => s.AddLogging(b => { b.ClearProviders(); b.AddConsole(); }), _disposables);

        _serilogConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(new LoggerConfiguration().WriteTo.Console().CreateLogger(), dispose: true);
        }), _disposables);

        _serilogAsyncConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(new LoggerConfiguration().WriteTo.Async(a => a.Console()).CreateLogger(), dispose: true);
        }), _disposables);

        var nlogCfg = new NLog.Config.LoggingConfiguration();
        nlogCfg.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, new NLog.Targets.ConsoleTarget("c") { Layout = "${longdate}|${level}|${message}" }, "console.*");
        nlogCfg.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, new NLog.Targets.FileTarget("f") { FileName = Dir + "/nlog.log", Layout = "${longdate}|${level}|${message}" }, "file.*");
        NLog.LogManager.Configuration = nlogCfg;
        _nlogConsole = NLogCat("console.Bench");
        _nlogFile = NLogCat("file.Bench");

        var repo = log4net.LogManager.CreateRepository(Guid.NewGuid().ToString());
        var layout = new log4net.Layout.PatternLayout("%date [%thread] %-5level %logger - %message%newline");
        layout.ActivateOptions();
        var ca = new log4net.Appender.ConsoleAppender { Layout = layout };
        ca.ActivateOptions();
        var fa = new log4net.Appender.RollingFileAppender
        {
            File = Dir + "/log4net.log",
            AppendToFile = true,
            StaticLogFileName = true,
            Layout = layout
        };
        fa.ActivateOptions();
        var h = (log4net.Repository.Hierarchy.Hierarchy)repo;
        var lc = (log4net.Repository.Hierarchy.Logger)h.GetLogger("console.Bench");
        lc.AddAppender(ca); lc.Level = log4net.Core.Level.Info; lc.Additivity = false;
        var lf = (log4net.Repository.Hierarchy.Logger)h.GetLogger("file.Bench");
        lf.AddAppender(fa); lf.Level = log4net.Core.Level.Info; lf.Additivity = false;
        h.Configured = true;
        _log4netConsole = new Log4NetAdapter(log4net.LogManager.GetLogger(repo.Name, "console.Bench"));
        _log4netFile = new Log4NetAdapter(log4net.LogManager.GetLogger(repo.Name, "file.Bench"));

        _cerbiSync = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o.EnableDevModeMinimal());
        }), _disposables);

        _cerbiAsyncConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o.EnableDevModeMinimal().WithAsyncConsoleOutput(true));
        }), _disposables);

        // Leanest plain production-style config: no governance, no console, no queue/scoring.
        _cerbiForPerformance = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o.ForPerformance());
        }), _disposables);

        // Same feature flags as ForPerformance but with console on, for fair sink-to-sink comparison.
        _cerbiLeanPlainConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o
                .WithConsoleOutput(true)
                .WithTelemetryEnrichment(false)
                .WithMetadataInjection(false)
                .WithGovernanceChecks(false)
                .WithDisableQueue(true));
        }), _disposables);

        _serilogFile = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(new LoggerConfiguration().WriteTo.File(Dir + "/serilog.log").CreateLogger(), dispose: true);
        }), _disposables);

        _serilogAsyncFile = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(new LoggerConfiguration().WriteTo.Async(a => a.File(Dir + "/serilog_async.log")).CreateLogger(), dispose: true);
        }), _disposables);

        var innerFile = LoggerFactory.Create(b => b.AddSerilog(
            new LoggerConfiguration().WriteTo.File(Dir + "/gov_serilog.log").CreateLogger(), dispose: true));
        _govOverSerilogFile = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiGovernanceRuntime(innerFile, profileName: "default", configPath: gov);
        }), _disposables);

        var innerCons = LoggerFactory.Create(b => b.AddConsole());
        _govOverMelConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiGovernanceRuntime(innerCons, profileName: "default", configPath: gov);
        }), _disposables);
    }

    static ILogger NLogCat(string cat) =>
        LoggerFactory.Create(b => b.AddNLog()).CreateLogger(cat);

    [GlobalCleanup]
    public void Cleanup()
    {
        Console.SetOut(_origOut);
        if (Verify.Enabled) return;
        foreach (var d in _disposables) { try { d.Dispose(); } catch { } }
        try { Directory.Delete(Dir, true); } catch { }
    }

    [Benchmark(Baseline = true), BenchmarkCategory("1-Console")]
    public void S1_MEL_Console() => _melConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_Serilog_Console() => _serilogConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_Serilog_AsyncConsole() => _serilogAsyncConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_NLog_Console() => _nlogConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_Log4Net_Console() => _log4netConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_CerbiStream_DevMinimal_Sync() => _cerbiSync.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_CerbiStream_DevMinimal_AsyncConsole() => _cerbiAsyncConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_CerbiStream_LeanPlain_Console() => _cerbiLeanPlainConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1b-LeanProd")]
    public void S1b_CerbiStream_ForPerformance() => _cerbiForPerformance.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_Serilog_File() => _serilogFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_Serilog_AsyncFile() => _serilogAsyncFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_NLog_File() => _nlogFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_Log4Net_File() => _log4netFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_SerilogFile_NoGovernance() => _serilogFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_CerbiGov_SerilogFile_NoViolation() => _govOverSerilogFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_CerbiGov_SerilogFile_PiiRedacted() =>
        _govOverSerilogFile.LogInformation("Order {OrderId} user {ssn} pw {password}", ++_i, "123-45-6789", "hunter2");

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_MELConsole_NoGovernance() => _melConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_CerbiGov_MELConsole_NoViolation() => _govOverMelConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_CerbiGov_MELConsole_PiiRedacted() =>
        _govOverMelConsole.LogInformation("Order {OrderId} user {ssn} pw {password}", ++_i, "123-45-6789", "hunter2");
}

sealed class Log4NetAdapter : ILogger
{
    readonly log4net.ILog _l;
    public Log4NetAdapter(log4net.ILog l) => _l = l;
    public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => _l.IsInfoEnabled;
    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
    {
        if (IsEnabled(logLevel)) _l.Info(formatter(state, exception));
    }
}

static class Verify
{
    public static bool Enabled;
    public static readonly CountingWriter Counter = new();
    public static TextWriter Orig = Console.Out;

    public static void Run()
    {
        Enabled = true;
        var b = new RealSinkBench();
        b.Setup();
        foreach (var m in typeof(RealSinkBench).GetMethods().Where(m => m.GetCustomAttributes(typeof(BenchmarkAttribute), false).Any()))
        {
            Counter.Reset();
            for (int i = 0; i < 1000; i++) m.Invoke(b, null);
            Thread.Sleep(200);
            Orig.WriteLine($"{m.Name,-48} console-lines={Counter.Lines,6}");
        }
    }
}

sealed class CountingWriter : TextWriter
{
    long _lines;
    public long Lines => Interlocked.Read(ref _lines);
    public void Reset() => Interlocked.Exchange(ref _lines, 0);
    public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
    public override void Write(char c) { }
    public override void Write(string s)
    {
        if (s != null && s.Contains('\n')) Interlocked.Increment(ref _lines);
    }
    public override void WriteLine(string s) => Interlocked.Increment(ref _lines);
    public override void Write(char[] b, int i, int c)
    {
        var s = new string(b, i, c);
        if (s.Contains('\n')) Interlocked.Increment(ref _lines);
    }
}
