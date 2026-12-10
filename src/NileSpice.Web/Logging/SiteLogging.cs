using System.Security.Claims;
using System.Text.RegularExpressions;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace NileSpice.Web.Logging;

public sealed class LogFileOptions
{
    /// <summary>Where log files go, inside the site's folder. When empty, no files are written.</summary>
    public string Folder { get; set; } = "";

    public int KeepDays { get; set; } = 30;
}

/// <summary>Serilog: what happens on the site goes to the console and to one file per day.</summary>
public static partial class SiteLogging
{
    // Such as "2026-12-06 17:55:03 +02:00 INF Request: GET /book answered 200 in 5 ms, user 9b1e4c7a-52d3-4f0e-a1c8-08de34f7a2b6, ::1".
    // The error comes from ErrorEnricher rather than {Exception}, so it is written without email addresses.
    private const string Template = "{Timestamp:yyyy-MM-dd HH:mm:ss zzz} {Level:u3} {LogSource}: {Message:lj}{NewLine}{Error:l}";
    private const long MaxFileBytes = 10 * 1024 * 1024;
    private const int MaxFiles = 100;

    public static void AddSiteLogging(this WebApplicationBuilder builder)
    {
        var files = builder.Configuration.GetSection("Logs").Get<LogFileOptions>() ?? new LogFileOptions();

        builder.Services.AddSerilog((_, logger) =>
        {
            logger.ReadFrom.Configuration(builder.Configuration)
                .Enrich.FromLogContext()
                .Enrich.With<SingleLineEnricher>()
                .Enrich.With<SourceEnricher>()
                .Enrich.With<ErrorEnricher>()
                .WriteTo.Console(outputTemplate: Template);

            if (string.IsNullOrWhiteSpace(files.Folder)) return;
            logger.WriteTo.File(
                Path.Combine(builder.Environment.ContentRootPath, files.Folder, "site-.log"),
                outputTemplate: Template,
                rollingInterval: RollingInterval.Day,
                rollOnFileSizeLimit: true,
                fileSizeLimitBytes: MaxFileBytes,
                retainedFileCountLimit: MaxFiles,
                retainedFileTimeLimit: TimeSpan.FromDays(files.KeepDays),
                shared: true);
        }, preserveStaticLogger: true);
    }

    /// <summary>One line per page view. Never the part of the address after "?", because reset links keep their secret there.</summary>
    public static void UseRequestLog(this WebApplication app) => app.UseSerilogRequestLogging(options =>
    {
        options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
        options.MessageTemplate = "{RequestMethod} {RequestPath} answered {StatusCode} in {Elapsed:0} ms, user {UserId}, {IpAddress}";
        options.EnrichDiagnosticContext = (diagnostics, context) =>
        {
            diagnostics.Set("UserId", context.User.FindFirstValue(ClaimTypes.NameIdentifier));
            diagnostics.Set("IpAddress", context.Connection.RemoteIpAddress?.ToString());
        };
        options.GetLevel = (context, _, exception) => (exception, context.Response.StatusCode) switch
        {
            (not null, _) or (_, >= 500) => LogEventLevel.Error,
            (_, >= 400) => LogEventLevel.Warning,

            // Images, styles and scripts
            _ when context.GetEndpoint() is null => LogEventLevel.Debug,
            _ => LogEventLevel.Information
        };
    });

    /// <summary>
    /// A short name for where a line comes from: "Request" for page views, the class name for the site's own code, and the last
    /// two parts of the name for the rest, such as "Hosting.Lifetime".
    /// </summary>
    internal sealed class SourceEnricher : ILogEventEnricher
    {
        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
        {
            var name = logEvent.Properties.GetValueOrDefault(Constants.SourceContextPropertyName) is ScalarValue { Value: string full } ? full : "";
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("LogSource", Shorten(name)));
        }

        private static string Shorten(string name)
        {
            if (name.Length == 0) return "Site";
            if (name == "Serilog.AspNetCore.RequestLoggingMiddleware") return "Request";

            var parts = name.Split('.');
            return name.StartsWith("NileSpice.", StringComparison.Ordinal) || parts.Length < 2 ? parts[^1] : $"{parts[^2]}.{parts[^1]}";
        }
    }

    /// <summary>
    /// The error, with any email address in it hidden: some mail servers say the address back when they refuse an email, and a
    /// database error can quote the value it refused.
    /// </summary>
    internal sealed partial class ErrorEnricher : ILogEventEnricher
    {
        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
        {
            if (logEvent.Exception is null) return;
            var text = EmailAddress().Replace(logEvent.Exception.ToString(), "[email]") + Environment.NewLine;
            logEvent.AddOrUpdateProperty(new LogEventProperty("Error", new ScalarValue(text)));
        }

        [GeneratedRegex(@"[\w.+-]+@[\w-]+(?:\.[\w-]+)+")]
        private static partial Regex EmailAddress();
    }

    /// <summary>Takes line breaks out of logged values, so nobody can fake log lines with a trick address.</summary>
    internal sealed class SingleLineEnricher : ILogEventEnricher
    {
        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
        {
            var broken = logEvent.Properties
                .Where(p => p.Value is ScalarValue { Value: string text } && text.Any(char.IsControl))
                .Select(p => (p.Key, Text: (string)((ScalarValue)p.Value).Value!))
                .ToList();

            foreach (var (name, text) in broken)
            {
                var line = string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c));
                logEvent.AddOrUpdateProperty(new LogEventProperty(name, new ScalarValue(line)));
            }
        }
    }
}
