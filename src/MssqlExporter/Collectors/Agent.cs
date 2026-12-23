using MssqlExporter.Binding;

namespace MssqlExporter.Collectors;

/// <summary>
/// SQL Server Agent service and job outcomes. All optional: Agent may not be
/// running and there may be no jobs. Requires read access to msdb job tables
/// (SQLAgentReaderRole or SELECT on msdb.dbo.sysjobs / sysjobhistory / sysjobactivity).
/// </summary>
internal static class Agent
{
    public static IReadOnlyList<Collector> All { get; } =
    [
        new(
            "mssql_agent_up",
            new Dictionary<string, GaugeSpec>
            {
                ["mssql_agent_up"] = new("1 if the SQL Server Agent service is running"),
            },
            """
SELECT CASE WHEN status_desc = 'Running' THEN 1 ELSE 0 END
FROM sys.dm_server_services
WHERE servicename LIKE 'SQL Server Agent%'
""",
            (rows, gauges) => gauges.Set("mssql_agent_up", CollectorUtil.AsDouble(rows[0][0])),
            Optional: true),

        new(
            "mssql_agent_jobs",
            new Dictionary<string, GaugeSpec>
            {
                ["mssql_agent_job_enabled"] = new("1 if the job is enabled", LabelNames: ["job"]),
                ["mssql_agent_job_last_run_success"] = new("Last outcome: 1=succeeded 0=failed/other -1=never run", LabelNames: ["job"]),
                ["mssql_agent_job_last_run_timestamp"] = new("Unix timestamp of the last job run (0 = never)", LabelNames: ["job"]),
                ["mssql_agent_job_last_duration_seconds"] = new("Duration of the last job run, in seconds", LabelNames: ["job"]),
                ["mssql_agent_job_running"] = new("1 if the job is currently executing", LabelNames: ["job"]),
            },
            // agent_datetime() returns server local time; subtract the UTC offset for a Unix timestamp.
            // shortcut: uses the current offset, so a run from before a DST change is off by one hour; upgrade if that matters for alerts.
            """
WITH [Activity]
AS (
    SELECT [job_id]
         , [start_execution_date]
         , [stop_execution_date]
    FROM [msdb].[dbo].[sysjobactivity]
    WHERE [session_id] = (SELECT MAX([session_id]) FROM [msdb].[dbo].[sysjobactivity])
)
SELECT [sj].[name]
     , CAST([sj].[enabled] AS INT)
     , CASE WHEN [sjs].[last_run_outcome] IS NULL OR [sjs].[last_run_outcome] = 5 THEN -1 WHEN [sjs].[last_run_outcome] = 1 THEN 1 ELSE 0 END
     , CASE WHEN [sjs].[last_run_date] = 0 THEN 0 ELSE ISNULL(DATEDIFF_BIG(SECOND, '19700101', [msdb].[dbo].[agent_datetime]([sjs].[last_run_date], [sjs].[last_run_time])) - DATEDIFF(SECOND, GETUTCDATE(), GETDATE()), 0) END
     , ISNULL(([sjs].[last_run_duration] / 10000) * 3600 + (([sjs].[last_run_duration] / 100) % 100) * 60 + ([sjs].[last_run_duration] % 100), 0)
     , CASE WHEN [a].[start_execution_date] IS NOT NULL AND [a].[stop_execution_date] IS NULL THEN 1 ELSE 0 END
FROM [msdb].[dbo].[sysjobs] AS [sj]
LEFT JOIN [msdb].[dbo].[sysjobservers] AS [sjs] ON [sjs].[job_id] = [sj].[job_id] AND [sjs].[server_id] = 0
LEFT JOIN [Activity] AS [a] ON [a].[job_id] = [sj].[job_id];
""",
            (rows, gauges) =>
            {
                foreach (var row in rows)
                {
                    var job = ("job", CollectorUtil.AsString(row[0]));
                    gauges.Set("mssql_agent_job_enabled", CollectorUtil.AsDouble(row[1]), job);
                    gauges.Set("mssql_agent_job_last_run_success", CollectorUtil.AsDouble(row[2]), job);
                    gauges.Set("mssql_agent_job_last_run_timestamp", CollectorUtil.AsDouble(row[3]), job);
                    gauges.Set("mssql_agent_job_last_duration_seconds", CollectorUtil.AsDouble(row[4]), job);
                    gauges.Set("mssql_agent_job_running", CollectorUtil.AsDouble(row[5]), job);
                }
            },
            Optional: true),
    ];
}
