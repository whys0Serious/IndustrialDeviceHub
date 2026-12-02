using System;

namespace DeviceHub.Core.Models
{
    /// <summary>
    /// 数据库配置。
    /// Provider 决定运行时使用 SQLite 还是 SQL Server，
    /// 业务层与仓储层不需要感知具体实现。
    /// </summary>
    public class DatabaseOptions
    {
        public const string SectionName = "Database";

        /// <summary>
        /// 数据库提供程序
        /// </summary>
        public enum ProviderKind
        {
            /// <summary>单机文件数据库，零安装</summary>
            Sqlite = 0,

            /// <summary>服务端数据库，需安装 SQL Server</summary>
            SqlServer = 1
        }

        /// <summary>
        /// 数据库提供程序：Sqlite | SqlServer
        /// </summary>
        public ProviderKind Provider { get; set; } = ProviderKind.Sqlite;

        /// <summary>
        /// SQLite 数据库文件路径。
        /// 相对路径按程序所在目录（AppContext.BaseDirectory）解析。
        /// </summary>
        public string SqlitePath { get; set; } = "data/device.db";

        /// <summary>
        /// 当前是否为 SQLite
        /// </summary>
        public bool IsSqlite => Provider == ProviderKind.Sqlite;
    }
}
