using DeviceHub.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DeviceHub.Infrastructure.Data
{
    /// <summary>
    /// 数据库连接与提供程序的统一装配点。
    /// 客户端与 Api 共用，切库只改配置，不动业务代码。
    /// </summary>
    public static class DatabaseConfigurator
    {
        /// <summary>
        /// 读取 Database 配置；未配置该节时按连接字符串推断，兼容老配置
        /// </summary>
        public static DatabaseOptions ReadOptions(IConfiguration configuration)
        {
            var section = configuration.GetSection(DatabaseOptions.SectionName);

            if (section.Exists())
            {
                return section.Get<DatabaseOptions>() ?? new DatabaseOptions();
            }

            var legacy = configuration.GetConnectionString("Default") ?? string.Empty;
            var options = new DatabaseOptions
            {
                Provider = legacy.Contains("Server=", StringComparison.OrdinalIgnoreCase)
                    ? DatabaseOptions.ProviderKind.SqlServer
                    : DatabaseOptions.ProviderKind.Sqlite
            };
            return options;
        }

        /// <summary>
        /// 解析 SQLite 文件的绝对路径，并确保目录存在
        /// </summary>
        public static string ResolveSqlitePath(DatabaseOptions options)
        {
            var path = string.IsNullOrWhiteSpace(options.SqlitePath)
                ? "data/device.db"
                : options.SqlitePath;

            var fullPath = Path.IsPathRooted(path)
                ? path
                : Path.Combine(AppContext.BaseDirectory, path);

            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            return fullPath;
        }

        /// <summary>
        /// 按配置生成连接字符串
        /// </summary>
        public static string BuildConnectionString(IConfiguration configuration, DatabaseOptions options)
        {
            if (options.IsSqlite)
            {
                // Cache=Shared：同一进程内多上下文共享连接缓存；WAL 在初始化时开启
                return $"Data Source={ResolveSqlitePath(options)};Cache=Shared";
            }

            var connectionString = configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Database:Provider=SqlServer 时必须配置 ConnectionStrings:Default");
            }

            return connectionString;
        }

        /// <summary>
        /// 把提供程序应用到 DbContextOptionsBuilder
        /// </summary>
        public static void Apply(
            DbContextOptionsBuilder optionsBuilder,
            DatabaseOptions options,
            string connectionString)
        {
            if (options.IsSqlite)
            {
                optionsBuilder.UseSqlite(connectionString);
            }
            else
            {
                optionsBuilder.UseSqlServer(connectionString);
            }
        }

        /// <summary>
        /// 供日志展示的简短描述
        /// </summary>
        public static string Describe(DatabaseOptions options)
        {
            return options.IsSqlite
                ? $"SQLite：{ResolveSqlitePath(options)}"
                : "SQL Server：ConnectionStrings:Default";
        }
    }
}
