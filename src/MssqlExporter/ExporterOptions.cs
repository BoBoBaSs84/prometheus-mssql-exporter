using BB84.SourceGenerators.Attributes;
using Microsoft.Data.SqlClient;

namespace MssqlExporter;

/// <summary>
/// Exporter configuration, built and validated from environment variables.
/// </summary>
[GenerateEnvironmentVariables("MSSQL")]
public sealed partial record ExporterOptions
{
    public required string Server { get; init; }
    public required string User { get; init; }
    public required string Password { get; init; }
    public int Port { get; init; } = 1433;
    public bool Encrypt { get; init; } = true;
    public bool TrustServerCertificate { get; init; } = true;
    public int ConnectTimeoutMs { get; init; } = 15000;
    public int ExposePort { get; init; } = 4000;
    public bool CollectDefaultMetrics { get; init; } = true;
    public int QueryTimeoutMs { get; init; } = 30000;
    public bool ProbeEnabled { get; init; } = true;

    /// <summary>
    /// Builds the connection string, optionally overriding host and port (used by <c>/probe</c>).
    /// SqlClient takes whole seconds, so the connect timeout is rounded up.
    /// </summary>
    public string BuildConnectionString(string? server = null, int? port = null)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = $"{server ?? Server},{port ?? Port}",
            UserID = User,
            Password = Password,
            Encrypt = Encrypt ? SqlConnectionEncryptOption.Mandatory : SqlConnectionEncryptOption.Optional,
            TrustServerCertificate = TrustServerCertificate,
            ConnectTimeout = (int)Math.Ceiling(ConnectTimeoutMs / 1000.0),
            Pooling = false,
        };
        return builder.ConnectionString;
    }
}
