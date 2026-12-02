# DeviceLedger · 器籍

WPF 写的工业上位机，管设备台账、配方、整机作业、加工履历、实时监控、报警、工单、用户和 AI 辅助诊断。

核心思路很简单：每次作业用的什么参数、跑出什么数据、判合格还是不合格、报过哪些警，都落库留档，之后按设备能查回来。

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)
![WPF](https://img.shields.io/badge/WPF-Windows-0078D6)
![Modbus](https://img.shields.io/badge/Modbus-TCP-2E7D32)
![DB](https://img.shields.io/badge/DB-SQLite%20%7C%20SQL%20Server-CC2927)
![License](https://img.shields.io/badge/License-MIT-lightgrey)

## 功能

- **设备台账**：分类管理，设备编号唯一（软删除后同编号可重建），每台设备存 Modbus 从站号、起始地址、寄存器数量
- **配方管理**：温度、压力、转速三个工艺参数，增删改查与关键字分页
- **加工执行**：选配方 → 写寄存器下发 → 1Hz 回读 → 达标判定 → 合格/不合格归档
- **加工履历**：按设备查历史作业，含过程数据极值均值、判定结论、异常原因
- **实时监控**：温度、压力、转速三条曲线，保留最近 60 个点
- **报警**：阈值判断 + 死区 + 抑制窗口，支持确认与自动恢复
- **工单**：报警或人工创建，状态机限制流转，附带处理日志
- **用户**：BCrypt 密码校验，管理员 / 操作员两种角色
- **AI 助手**：检索历史相似工单，大模型给处理建议

## 截图

> 待补，按文件名放进 `docs/images/`。

| | |
|---|---|
| ![登录](docs/images/login.png) 登录 | ![设备台账](docs/images/device.png) 设备台账 |
| ![实时监控](docs/images/realtime.png) 实时监控 | ![加工执行](docs/images/job.png) 加工执行 |

## 技术栈

| 分类 | 选型 |
|---|---|
| 语言框架 | C# / .NET 10（客户端 net10.0-windows）/ WPF |
| MVVM | CommunityToolkit.Mvvm 8.4.2 |
| 数据访问 | EF Core 10.0.12，SQLite / SQL Server 双提供程序 |
| 工业通信 | NModbus 3.0.83（Modbus TCP 主站） |
| 界面 | HandyControl 3.5.1、LiveCharts2 2.0.5、自写控件库 |
| 服务端 | ASP.NET Core、Swagger、Serilog |
| AI | Semantic Kernel 1.80.1 + OpenAI 兼容接口 |
| 测试 | NUnit |

## 快速开始

需要 Windows 10/11 和 .NET 10 SDK，不需要另装数据库。

```bash
git clone https://github.com/whys0Serious/IndustrialDeviceHub.git
cd IndustrialDeviceHub
dotnet build
```

开两个终端，先起虚拟设备，再起客户端：

```bash
dotnet run --project src/DeviceHub.Simulator   # 3 个 Modbus 从站，监听 502
dotnet run --project src/DeviceHub.Client
```

首次启动会在客户端输出目录生成 `data/device.db`，建表并写入默认管理员。

默认账号 `admin` / `admin123`，登录后自己去用户管理里改。

跑一遍完整流程：配方管理里建一个配方 → 加工中心选中它 → 启动 → 仿真器按写入的目标值上下波动 → 20 秒内自动判定并写入加工履历。

## 配置

`src/DeviceHub.Client/appsettings.json`：

| 段 | 说明 |
|---|---|
| `Database` | 用哪个数据库，SQLite 文件放哪 |
| `Modbus` | 主站地址端口、轮询周期，默认 127.0.0.1:502、1000ms |
| `Alarm` | 温度上限、压力上限、转速下限、抑制秒数 |
| `Ai` | 仅服务端用到，Key 留空则 AI 功能不可用 |

```jsonc
"Database": { "Provider": "Sqlite", "SqlitePath": "data/device.db" },
"Modbus":   { "Host": "127.0.0.1", "Port": 502, "PollingIntervalMs": 1000 },
"Alarm":    { "TemperatureMax": 80, "PressureMax": 1200, "SpeedMin": 1000, "SuppressIntervalSeconds": 30 }
```

每台设备是否参与采集由台账里的“启用监控”决定，采失败只影响这台设备并记警告，不影响其他设备。

## 数据库切换

客户端默认 SQLite，改 `Database` 段就能换 SQL Server：

```jsonc
"Database": { "Provider": "SqlServer" },
"ConnectionStrings": {
  "Default": "Server=localhost\\SQLEXPRESS;Database=DeviceHub;Trusted_Connection=True;TrustServerCertificate=True;"
}
```

- SQLite 路径按程序所在目录解析，相对路径也能用
- 两边不共用数据，切过去是一套新库，要重新建台账
- SQLite 用 `EnsureCreated` 建表，SQL Server 走原有迁移

## 打包

```bash
dotnet publish src/DeviceHub.Client -c Release -r win-x64 ^
  --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true
```

产出单文件 exe，拷到没装 .NET 的工控机就能跑，配合默认 SQLite 不用装数据库。

## 项目结构

```
IndustrialDeviceHub/
├── docs/                      # 设计说明、截图
└── src/
    ├── DeviceHub.Client/         # WPF 客户端，18 个业务界面
    ├── DeviceHub.Controls/       # 无边框窗口、状态灯、报警横幅等自写控件
    ├── DeviceHub.Core/           # 实体、DTO、接口契约、工单状态机
    ├── DeviceHub.Infrastructure/ # EF Core、Modbus 主站与轮询、缓存、业务服务
    ├── DeviceHub.Api/            # 只读查询接口 + AI 代理，带 Swagger
    ├── DeviceHub.Simulator/      # 虚拟设备，无硬件也能跑全流程
    └── DeviceHub.Tests/          # NUnit 用例
```

依赖方向单向：`Controls`、`Client`、`Api` 依赖 `Core` 与 `Infrastructure`，`Infrastructure` 只依赖 `Core`。

## 实现要点

- 数据库装配收敛在 `DatabaseConfigurator` 一处，业务和仓储层不碰提供程序。设备编号的唯一约束两种方言分开处理：SQL Server 在 `OnModelCreating` 里用过滤索引，SQLite 由初始化器执行 `CREATE UNIQUE INDEX ... WHERE "IsDeleted" = 0`，避免软删除后重建同编号设备失败。
- 报警靠 `AlarmTracker` 记录每台设备每种报警的上一条状态，只在触发和恢复两个时刻写库，持续超标不重复落表；恢复要越过死区（温度 2℃、压力 20kPa、转速 50RPM），同设备同类型 30 秒内不重复写。
- 采集在 `BackgroundService` 里按周期轮询，只往 `ConcurrentDictionary` 缓存里写；界面用 `DispatcherTimer` 每秒拉一次，不碰后台线程。每个周期新建一个 DI Scope 取 DbContext，避免长生命周期上下文冲突；连不上设备就记条 Debug 日志等下一个周期，仿真器没起客户端也能正常进主界面。
- 作业记录存的是配方快照（目标值直接写进 `JobRecord`），配方以后改了，历史记录不受影响。
- ViewModel 和 View 靠 `[ViewModel]` 特性和类名约定反射注册，不手写一张越来越长的注册表。
- 异常分 UI 线程、进程级、未观察的 Task 三条通道兜底：业务异常弹中文提示，其他异常写 `Logs/error-日期.log`，界面只提示重试。
- AI 部分自己写检索：故障描述切 2-gram 关键词，按在历史工单里的命中率打分取前三条，再交给大模型组织建议；没有向量库，Semantic Kernel 只用它的 ChatCompletion。

## 测试

```bash
dotnet test src/DeviceHub.Tests
```

主要是工单状态机的合法与非法迁移、仓储和服务层用例，以及一次 Modbus 连接读写。

## 已知限制

- 通信只有 Modbus TCP，RTU 没做，`IDeviceCommunication` 已经抽好接口
- 作业流程里的从站号和寄存器地址还是固定在代码里的（1 号站，写 10/11/12，读 0/1/2），台账里的字段还没接进流程
- 作业一次跑一台设备，没有并发调度
- SQLite 用 `EnsureCreated`，改表结构要删库重建
- 服务端接口没有鉴权，只有只读查询和 AI 代理
- 没做报表导出和班次统计
- 没做容器化，客户端要接串口和现场网口，装容器里没意义

## License

MIT

> （注：部分内容由豆包 AI 生成）