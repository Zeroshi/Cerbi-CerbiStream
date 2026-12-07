using Microsoft.Extensions.Logging;
using CerbiStream.Telemetry;
using CerbiStream.Configuration;

namespace CerbiStream
{
    public static class Cerbi
    {
        /// <summary>
        /// Registers a plain (ungoverned) developer console adapter.
        /// Prefer <c>builder.Logging.AddCerbiStream()</c> for PII-safe defaults.
        /// </summary>
        [System.Obsolete("Prefer AddCerbiStream() / EnableDeveloperMode() so governance and redaction stay on.")]
        public static ILoggingBuilder AddDevLogging(this ILoggingBuilder builder)
        {
#pragma warning disable CS0618 // Intentional: legacy helper keeps prior ungovered behavior
            return builder.AddCerbiStream(options =>
            {
                options.EnableDeveloperModeWithoutTelemetry();
                TelemetryContext.ServiceName = "DevApp";
                TelemetryContext.OriginApp = "Local";
                TelemetryContext.UserType = "Developer";
            });
#pragma warning restore CS0618
        }
    }
}
