using CommunityToolkit.Mvvm.ComponentModel;
using DeviceHub.Client.Attributes;
using DeviceHub.Core.DTOs;
using DeviceHub.Core.Interfaces;
using DeviceHub.Infrastructure.Services;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Windows.Threading;

namespace DeviceHub.Client.ViewModels
{
    [ViewModel(ServiceLifetime.Transient)]
    public partial class RealtimeMonitorViewModel : ObservableObject, IDisposable
    {
        private readonly IRealtimeDataService _realtimeService;

        private readonly IDeviceService _deviceService;
        private readonly DispatcherTimer _timer;

        /// <summary>
        /// 上一次画到曲线上的采集时间，避免同一批数据重复加点
        /// </summary>
        private DateTime _lastPointTime = DateTime.MinValue;

        /// <summary>
        /// 保留的数据点数量（60 秒 × 1Hz）
        /// </summary>
        private const int MaxPoints = 60;


        //当前选中的设备
        [ObservableProperty]
        private DeviceDto? _selectedDevice;


        [ObservableProperty] private string? _errorMessage;

        /// <summary>
        /// 界面提示：未启用监控、未连接、等待数据等
        /// </summary>
        [ObservableProperty] private string _monitorHint = string.Empty;

        public ObservableCollection<DeviceDto> DeviceOptions { get; } = new();

        //初始化加载启用监控的设备
        public async Task InitializeAsync()
        {
            await LoadDevicesAsync();
            _timer.Start();
        }
        public RealtimeMonitorViewModel(IRealtimeDataService realtimeService, IDeviceService deviceService)
        {
            _realtimeService = realtimeService;
            _deviceService = deviceService;
            //压力曲线
            PressureValues = new ObservableCollection<DateTimePoint>();
            PressureSeries = new ISeries[]
            {
            new LineSeries<DateTimePoint>
                {
                    Name = "压力 (kPa)",
                    Values = PressureValues,
                    GeometrySize = 0,
                    Stroke = new SolidColorPaint(SKColors.DodgerBlue, 2),
                    Fill = new SolidColorPaint(SKColors.DodgerBlue.WithAlpha(30))
                }
            };
            PressureXAxes = new Axis[]
            {
                new Axis
                {
                    Labeler = value =>
                    {
                        if (value < DateTime.MinValue.Ticks || value > DateTime.MaxValue.Ticks)
                            return string.Empty;
                        return new DateTime((long)value).ToString("HH:mm:ss");
                    },
                    UnitWidth = TimeSpan.FromSeconds(1).Ticks,
                    MinStep = TimeSpan.FromSeconds(1).Ticks,
                    TextSize = 11
                }
            };
            PressureYAxes = new Axis[]
            {
                new Axis
                {
                    Name = "kPa",
                    TextSize = 11,
                    MinLimit = 0
                }
            };

            //转速曲线
            SpeedValues = new ObservableCollection<DateTimePoint>();
            SpeedSeries = new ISeries[]
            {
            new LineSeries<DateTimePoint>
                {
                    Name = "转速 (RPM)",
                    Values = SpeedValues,
                    GeometrySize = 0,
                    Stroke = new SolidColorPaint(SKColors.OrangeRed, 2),
                    Fill = new SolidColorPaint(SKColors.OrangeRed.WithAlpha(30))
                }
            };
            SpeedXAxes = new Axis[]
            {
            new Axis
                {
                    Labeler = value =>
                    {
                        if (value < DateTime.MinValue.Ticks || value > DateTime.MaxValue.Ticks)
                            return string.Empty;
                        return new DateTime((long)value).ToString("HH:mm:ss");
                    },
                    UnitWidth = TimeSpan.FromSeconds(1).Ticks,
                    MinStep = TimeSpan.FromSeconds(1).Ticks,
                    TextSize = 11
                }
            };
            SpeedYAxes = new Axis[]
            {
            new Axis
                {
                    Name = "RPM",
                    TextSize = 11,
                    MinLimit = 0
                }
            };
            // 定时刷新（每秒）
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (_, _) => Refresh();
        }

        /// <summary>
        /// 压力曲线
        /// </summary>

        public ObservableCollection<DateTimePoint> PressureValues { get; }

        public ISeries[] PressureSeries { get; }

        public Axis[] PressureXAxes { get; }

        public Axis[] PressureYAxes { get; }

        /// <summary>
        /// 转速曲线
        /// </summary>

        public ObservableCollection<DateTimePoint> SpeedValues { get; }

        public ISeries[] SpeedSeries { get; }

        public Axis[] SpeedXAxes { get; }

        public Axis[] SpeedYAxes { get; }


        /// <summary>
        /// 温度
        /// </summary>

        [ObservableProperty]
        private double _temperature;

        [ObservableProperty]
        private double _temperatureMax = 100;   //温度上限（用于进度百分比）

        /// <summary>
        /// 当前值
        /// </summary>

        [ObservableProperty]
        private double _currentPressure;

        [ObservableProperty]
        private int _currentSpeed;

        [ObservableProperty]
        private DateTime? _lastUpdateTime;

        /// <summary>
        /// 连接状态
        /// </summary>

        [ObservableProperty]
        private bool _isConnected;

        public string ConnectionText => IsConnected ? "已连接" : "未连接";

        partial void OnIsConnectedChanged(bool value)
        {
            OnPropertyChanged(nameof(ConnectionText));
        }

        /// <summary>
        /// 生命周期
        /// </summary>

        public void Initialize()
        {
            _timer.Start();
        }

        public void Dispose()
        {
            _timer.Stop();
        }

        //设备切换时清空曲线
        partial void OnSelectedDeviceChanged(DeviceDto? value)
        {
            ClearCharts();
            MonitorHint = string.Empty;
        }


          private async Task LoadDevicesAsync()
    {
        try
        {
            var result = await _deviceService.GetPagedAsync(new DeviceQueryDto
            {
                Page = 1,
                PageSize = 200,
                // 可选：只显示启用监控的
            });

            DeviceOptions.Clear();
            foreach (var d in result.Items)
            {
                DeviceOptions.Add(d);
            }

            // 优先选中已启用监控的设备
            SelectedDevice = DeviceOptions.FirstOrDefault(d => d.EnableMonitoring)
                ?? DeviceOptions.FirstOrDefault();

            if (DeviceOptions.Count == 0)
                MonitorHint = "还没有设备，先到设备管理里新增一台";
        }
        catch(Exception ex)
        {
            ErrorMessage = $"加载设备失败：{ex.Message}";
        }
    }

        private void ClearCharts()
        {
            _lastPointTime = DateTime.MinValue;
            PressureValues.Clear();
            SpeedValues.Clear();
            Temperature = 0;
            CurrentPressure = 0;
            CurrentSpeed = 0;
            LastUpdateTime = null;
        }

        /// <summary>
        ///定时刷新
        /// </summary>

        private void Refresh()
        {
            if (SelectedDevice == null)
            {
                IsConnected = false;
                MonitorHint = "没有可显示的设备，先到设备管理里新增一台";
                return;
            }

            IsConnected = _realtimeService.IsConnected;

            // 没勾“启用监控”的设备不会被轮询，界面上得说清楚，不然就是一片 0
            if (!SelectedDevice.EnableMonitoring)
            {
                MonitorHint = "该设备未启用监控：编辑它，勾选「启用监控」并填写从站号";
                return;
            }

            if (SelectedDevice.ModbusSlaveId == null)
            {
                MonitorHint = "该设备没填从站号，采集服务会跳过它";
                return;
            }

            if (!IsConnected)
            {
                MonitorHint = "未连接到采集服务：确认仿真器或真实设备已启动，127.0.0.1:502 可通";
                return;
            }

            var data = _realtimeService.GetLatest(SelectedDevice.Id);
            if (data == null)
            {
                MonitorHint = "已连接，等待首次采集…";
                return;
            }

            // 采集没更新时不重复加点
            if (data.Timestamp == _lastPointTime) return;
            _lastPointTime = data.Timestamp;
            MonitorHint = string.Empty;

            Temperature = data.Temperature;
            CurrentPressure = data.Pressure;
            CurrentSpeed = data.Speed;

            PressureValues.Add(new DateTimePoint(data.Timestamp, data.Pressure));
            TrimOldPoints(PressureValues);


            SpeedValues.Add(new DateTimePoint(data.Timestamp, data.Speed));
            TrimOldPoints(SpeedValues);

            LastUpdateTime = data.Timestamp;
        }

        /// <summary>
        /// 保留最近 MaxPoints 个数据点
        /// </summary>
        private static void TrimOldPoints(ObservableCollection<DateTimePoint> values)
        {
            while (values.Count > MaxPoints)
            {
                values.RemoveAt(0);
            }
        }
    }
}
