using CerbiClientLogging.Classes.Databases;

namespace CerbiStream.SqlServer;

/// <summary>SQL Server destination helpers for CerbiStream.</summary>
public static class CerbiLoggerBuilderSqlServerExtensions
{
    /// <summary>
    /// Creates an <see cref="AzureSqlDatabase"/> sender. Callers can pass it to
    /// <see cref="CerbiLoggerBuilder.WithQueueSender"/> or use it directly as <c>ISendMessage</c>.
    /// </summary>
    public static CerbiLoggerBuilder UseSqlServer(this CerbiLoggerBuilder builder, string connectionString, string tableOrName = "CerbiLogs")
    {
        return builder.WithQueueSender(new AzureSqlDatabase(connectionString), "SqlServer", connectionString, tableOrName);
    }
}
