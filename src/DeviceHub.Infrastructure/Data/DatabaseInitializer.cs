using DeviceHub.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace DeviceHub.Infrastructure.Data
{
    /// <summary>
    /// 数据库初始化：建库建表 + 默认数据前置准备。
    /// SQLite 走 EnsureCreated（单机零安装，无迁移历史）；
    /// SQL Server 走 Migrate（沿用已有的迁移脚本）。
    /// </summary>
    public static class DatabaseInitializer
    {
        public static async Task InitializeAsync(
            DeviceHubDbContext db,
            DatabaseOptions options,
            Action<string>? log = null,
            CancellationToken cancellationToken = default)
        {
            log ??= _ => { };

            if (options.IsSqlite)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(
                    DatabaseConfigurator.ResolveSqlitePath(options))!);

                var created = await db.Database.EnsureCreatedAsync(cancellationToken);
                log(created ? "SQLite 数据库已创建" : "SQLite 数据库已就绪");

                // WAL：读写并发更好，掉电后恢复更稳（连接级设置，失败不影响启动）
                try
                {
                    await db.Database.ExecuteSqlRawAsync(
                        "PRAGMA journal_mode=WAL;", cancellationToken);
                }
                catch (Exception ex)
                {
                    log($"WAL 设置失败（不影响使用）：{ex.Message}");
                }

                // 设备编码唯一：SQLite 用部分索引，语义与 SQL Server 的过滤索引一致
                try
                {
                    await db.Database.ExecuteSqlRawAsync(
                        "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Devices_Code\" " +
                        "ON \"Devices\" (\"Code\") WHERE \"IsDeleted\" = 0;",
                        cancellationToken);
                }
                catch (Exception ex)
                {
                    log($"设备编码唯一索引创建失败（不影响使用）：{ex.Message}");
                }

                return;
            }

            // SQL Server：容器/服务刚启动时可能未就绪，重试
            var retries = 10;
            while (true)
            {
                try
                {
                    log("正在执行 SQL Server 迁移...");
                    await db.Database.MigrateAsync(cancellationToken);
                    log("SQL Server 迁移完成");
                    return;
                }
                catch (Exception ex) when (retries-- > 0 && !cancellationToken.IsCancellationRequested)
                {
                    log($"数据库未就绪，3 秒后重试（剩余 {retries} 次）：{ex.Message}");
                    await Task.Delay(3000, cancellationToken);
                }
            }
        }
    }
}
