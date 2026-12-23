using MssqlExporter.Binding;

namespace MssqlExporter.Collectors;

/// <summary>
/// Backup recency per database and backup type. Requires read access to
/// msdb.dbo.backupset (see README "Required permissions").
/// <c>age_seconds</c> is -1 when no backup of that type has ever been taken.
/// </summary>
internal static class Backups
{
    public static IReadOnlyList<Collector> All { get; } =
    [
        new(
            "mssql_backups",
            new Dictionary<string, GaugeSpec>
            {
                ["mssql_database_backup_age_seconds"] = new(
                    "Seconds since the most recent backup of this type (-1 = never)",
                    LabelNames: ["database", "type"]),
                ["mssql_database_last_backup_timestamp"] = new(
                    "Unix timestamp of the most recent backup of this type (0 = never)",
                    LabelNames: ["database", "type"]),
            },
            // backup_finish_date is server local time; subtract the UTC offset for a Unix timestamp.
            // shortcut: uses the current offset, so a backup from before a DST change is off by one hour; upgrade if that matters for alerts.
            // backupset is aggregated in a derived table so the history is read once per scrape instead of
            // once per (database, type) join probe.
            // shortcut: the derived table still reads all of backupset; purge the history regularly
            // (msdb.dbo.sp_delete_backuphistory, see README) if the scrape starts hitting MSSQL_QUERY_TIMEOUT_MS.
            """
SELECT d.name, bt.[type],
  DATEDIFF(SECOND, b.last_backup, GETDATE()),
  DATEDIFF_BIG(SECOND, '19700101', b.last_backup) - DATEDIFF(SECOND, GETUTCDATE(), GETDATE())
FROM sys.databases d
CROSS JOIN (VALUES ('D', 'full'), ('I', 'diff'), ('L', 'log')) AS bt(code, [type])
LEFT JOIN (
  SELECT database_name, [type], MAX(backup_finish_date) AS last_backup
  FROM msdb.dbo.backupset
  GROUP BY database_name, [type]
) b ON b.database_name = d.name AND b.[type] = bt.code
WHERE d.database_id <> 2
""",
            (rows, gauges) =>
            {
                foreach (var row in rows)
                {
                    (string, string)[] labels = [("database", CollectorUtil.AsString(row[0])), ("type", CollectorUtil.AsString(row[1]))];
                    gauges.Set("mssql_database_backup_age_seconds", CollectorUtil.AsDouble(row[2]) ?? -1, labels);
                    gauges.Set("mssql_database_last_backup_timestamp", CollectorUtil.AsDouble(row[3]) ?? 0, labels);
                }
            }),
    ];
}
