using DeviceHub.Core.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace DeviceHub.Infrastructure.Data
{
    /// <summary>
    /// EF Core 数据库上下文。
    /// 负责：
    /// 1. 暴露 DbSet（Devices、DeviceCategories）
    /// 2. 自动扫描并应用实体配置（IEntityTypeConfiguration）
    /// 3. 作为迁移的入口
    /// </summary>
    public class DeviceHubDbContext : DbContext
    {
        /// <summary>
        /// 构造函数注入DbContextOptions
        /// </summary>
        public DeviceHubDbContext(DbContextOptions<DeviceHubDbContext> options)
            : base(options){}

        /// <summary>
        /// 设备表
        /// </summary>
        public DbSet<Device> Devices => Set<Device>();

        /// <summary>
        /// 设备分类表
        /// </summary>
        public DbSet<DeviceCategory> DeviceCategories => Set<DeviceCategory>();

        /// <summary>
        /// 警报记录表
        /// </summary>
        public DbSet<Alarm> Alarms => Set<Alarm>();
        /// <summary>
        /// 工单表
        /// </summary>
        public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
        /// <summary>
        /// 工单日志表
        /// </summary>
        public DbSet<WorkOrderLog> WorkOrderLogs => Set<WorkOrderLog>();
        /// <summary>
        /// 用户表
        /// </summary>
        public DbSet<User> Users => Set<User>();

        /// <summary>
        /// 工艺配方表
        /// </summary>
        public DbSet<Recipe> Recipes { get; set; }
        /// <summary>
        /// 整机作业记录表
        /// </summary>
        public DbSet<JobRecord> JobRecords { get; set; }

        /// <summary>
        /// 模型创建时调用
        /// ApplyConfigurationsFromAssembly会自动扫描当前程序集所有实现了IEntityTypeConfiguration的类
        /// 新增实体配置不用改 DbContext
        /// </summary>
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(DeviceHubDbContext).Assembly);

            // 设备编码唯一索引：只对未删除记录唯一。
            // SQL Server 用迁移里的过滤索引（[IsDeleted] = 0）；
            // SQLite 的部分索引由初始化器执行原生 SQL 创建（见 DatabaseInitializer）。
            if (Database.IsSqlServer())
            {
                modelBuilder.Entity<Device>()
                    .HasIndex(d => d.Code)
                    .HasDatabaseName("IX_Devices_Code")
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0");
            }

            base.OnModelCreating(modelBuilder);
        }
    }
}
