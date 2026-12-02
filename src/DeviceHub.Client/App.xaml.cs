using DeviceHub.Client.Extensions;
using DeviceHub.Client.Themes;
using DeviceHub.Client.Views;
using DeviceHub.Controls.Controls;
using DeviceHub.Core.DTOs;
using DeviceHub.Core.Interfaces;
using DeviceHub.Infrastructure.Data;
using DeviceHub.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Data.Common;
using System.IO;
using System.Windows;

namespace DeviceHub.Client;

public partial class App : Application
{
    private readonly IHost _host;

    public static IServiceProvider Services => ((App)Current)._host.Services;

    public App()
    {
        GlobalExceptionHandler.Register();//注册全局异常处理

        _host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration(cfg =>
            {
                // 用 exe 所在目录，避免从快捷方式/开机自启启动时工作目录不同导致读不到配置
                cfg.SetBasePath(AppContext.BaseDirectory);
                cfg.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
            })
            .ConfigureServices((ctx, services) =>
            {
                services.AddClientServices(ctx.Configuration);
            })
            .Build();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            await _host.StartAsync();

            using (var scope = _host.Services.CreateScope())
            {
                var services = scope.ServiceProvider;

                // 建库建表：SQLite 走 EnsureCreated，SQL Server 走迁移
                var dbOptions = DatabaseConfigurator.ReadOptions(
                    services.GetRequiredService<IConfiguration>());
                var db = services.GetRequiredService<DeviceHubDbContext>();
                await DatabaseInitializer.InitializeAsync(db, dbOptions, msg => System.Diagnostics.Debug.WriteLine(msg));

                var authService = services.GetRequiredService<IAuthService>();
                await authService.EnsureDefaultAdminAsync();
            }

            ThemeManager.ApplyTheme(AppTheme.Light);
            //先创建主窗口
            var mainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            //显示登录窗口
            var loginWindow = _host.Services.GetRequiredService<LoginView>();
            var loginResult = loginWindow.ShowDialog();
            if (loginResult != true)
            {
                Shutdown();
                return;
            }
            //登录成功后再显示主窗口
            mainWindow.Show();
        }
        catch (DbException ex)
        {
            // 数据库异常（SQLite 文件不可用 / SQL Server 未启动）
            MessageBox.Show(
                "数据库初始化失败，请检查：\n\n" +
                "1. 若使用 SQLite：程序目录下 data 文件夹是否可写、数据库文件是否被占用\n" +
                "2. 若使用 SQL Server：服务是否已启动、连接字符串是否正确\n" +
                "3. appsettings.json 中 Database:Provider 与实际环境是否一致\n\n" +
                $"技术细节：{ex.Message}",
                "数据库初始化失败",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            Shutdown(-1);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"启动失败：{ex.Message}", "错误",
            MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        try
        {
            await _host.StopAsync(TimeSpan.FromSeconds(3));
        }
        catch (OperationCanceledException)
        {
            //正常取消
        }
        finally
        {
            _host.Dispose();
        }
        base.OnExit(e);
    }
}