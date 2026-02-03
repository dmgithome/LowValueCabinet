using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.CentralRouter.Data;

/// <summary>
/// CentralRouter 数据库 schema 升级（SQLite）
/// 兼容早期使用 EnsureCreated 生成的数据库文件。
/// </summary>
public static class RouterDbSchema
{
    public static async Task EnsureUpgradedAsync(RouterDbContext db, CancellationToken cancellationToken = default)
    {
        var connection = db.Database.GetDbConnection();
        var shouldClose = connection.State != System.Data.ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await EnsureHostRoutesTableAsync(connection, cancellationToken);
            await EnsureSensorRoutesColumnsAsync(connection, cancellationToken);
            await EnsureCabinetRoutesColumnsAsync(connection, cancellationToken);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task EnsureHostRoutesTableAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        if (await TableExistsAsync(connection, "HostRoutes", cancellationToken))
        {
            return;
        }

        // SQLite: DATETIME 存 TEXT 即可（与现有表一致）
        await ExecuteAsync(connection, """
            CREATE TABLE IF NOT EXISTS "HostRoutes" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_HostRoutes" PRIMARY KEY AUTOINCREMENT,
                "HostIp" TEXT NOT NULL,
                "HostName" TEXT NULL,
                "LastHeartbeatAt" TEXT NULL,
                "LastRegisterAt" TEXT NULL,
                "TotalCabinets" INTEGER NOT NULL DEFAULT 0,
                "OnlineCabinets" INTEGER NOT NULL DEFAULT 0,
                "TotalSensors" INTEGER NOT NULL DEFAULT 0,
                "OnlineSensors" INTEGER NOT NULL DEFAULT 0,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NOT NULL
            );
            """, cancellationToken);

        await ExecuteAsync(connection,
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_HostRoutes_HostIp\" ON \"HostRoutes\" (\"HostIp\");",
            cancellationToken);
        await ExecuteAsync(connection,
            "CREATE INDEX IF NOT EXISTS \"IX_HostRoutes_LastHeartbeatAt\" ON \"HostRoutes\" (\"LastHeartbeatAt\");",
            cancellationToken);
    }

    private static async Task EnsureSensorRoutesColumnsAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        var columns = await GetColumnsAsync(connection, "SensorRoutes", cancellationToken);

        await EnsureColumnAsync(connection, "SensorRoutes", columns, "Name", "TEXT NULL", cancellationToken);
        await EnsureColumnAsync(connection, "SensorRoutes", columns, "OwnerOnline", "INTEGER NULL", cancellationToken);
        await EnsureColumnAsync(connection, "SensorRoutes", columns, "OwnerLastSeenAt", "TEXT NULL", cancellationToken);
    }

    private static async Task EnsureCabinetRoutesColumnsAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        var columns = await GetColumnsAsync(connection, "CabinetRoutes", cancellationToken);

        await EnsureColumnAsync(connection, "CabinetRoutes", columns, "OwnerOnline", "INTEGER NULL", cancellationToken);
        await EnsureColumnAsync(connection, "CabinetRoutes", columns, "OwnerLastSeenAt", "TEXT NULL", cancellationToken);
    }

    private static async Task EnsureColumnAsync(
        DbConnection connection,
        string table,
        HashSet<string> existingColumns,
        string columnName,
        string sqliteType,
        CancellationToken cancellationToken)
    {
        if (existingColumns.Contains(columnName))
        {
            return;
        }

        await ExecuteAsync(
            connection,
            $"ALTER TABLE \"{table}\" ADD COLUMN \"{columnName}\" {sqliteType};",
            cancellationToken);
    }

    private static async Task<HashSet<string>> GetColumnsAsync(
        DbConnection connection,
        string table,
        CancellationToken cancellationToken)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info('{table}');";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            // PRAGMA table_info: cid, name, type, notnull, dflt_value, pk
            var name = reader.GetString(1);
            columns.Add(name);
        }

        return columns;
    }

    private static async Task<bool> TableExistsAsync(
        DbConnection connection,
        string table,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name=@name LIMIT 1;";

        var param = command.CreateParameter();
        param.ParameterName = "@name";
        param.Value = table;
        command.Parameters.Add(param);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result != null;
    }

    private static async Task ExecuteAsync(
        DbConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        _ = await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

