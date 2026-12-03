using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DeviceHub.Client.Attributes;
using DeviceHub.Controls.Controls;
using DeviceHub.Client.Models;
using DeviceHub.Core.DTOs;
using DeviceHub.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;

namespace DeviceHub.Client.ViewModels
{
    [ViewModel(ServiceLifetime.Transient)]
    public partial class DeviceEditViewModel : ObservableObject, IDialogAware
    {
        private readonly IDeviceService _deviceService;
        private readonly IDeviceCategoryService _categoryService;

        public DeviceEditViewModel(IDeviceService deviceService, IDeviceCategoryService categoryService)
        {
            _deviceService = deviceService;
            _categoryService = categoryService;

            StatusOptions = DeviceStatusModel.AllOptions
                .Where(o => o.Value != (Core.Enums.DeviceStatus)(-1))
                .ToList();
        }

        /// <summary>
        /// 请求关闭对话框
        /// true = 保存，false = 取消
        /// </summary>
        public event Action<bool>? RequestClose;

        /// <summary>
        /// 新增或修改
        /// </summary>

        private int? _editingId;

        [ObservableProperty]
        private string _title = "新增设备";


        [ObservableProperty]
        private string _name = string.Empty;

        [ObservableProperty]
        private string _code = string.Empty;

        [ObservableProperty]
        private DeviceStatusModel? _selectedStatus;

        [ObservableProperty]
        private DeviceCategoryDto? _selectedCategory;

        [ObservableProperty]
        private string? _remark;

        /// <summary>
        /// 是否参与轮询采集
        /// </summary>
        [ObservableProperty]
        private bool _enableMonitoring;

        /// <summary>
        /// Modbus 从站号（1-247）
        /// </summary>
        [ObservableProperty]
        private string _slaveIdText = string.Empty;

        /// <summary>
        /// 起始寄存器地址
        /// </summary>
        [ObservableProperty]
        private string _startAddressText = "0";

        /// <summary>
        /// 读取的寄存器数量
        /// </summary>
        [ObservableProperty]
        private string _registerCountText = "10";

        public IReadOnlyList<DeviceStatusModel> StatusOptions { get; }

        public ObservableCollection<DeviceCategoryDto> CategoryOptions { get; } = new();


        [ObservableProperty]
        private bool _isSaving;

        [ObservableProperty]
        private string? _errorMessage;

        public async Task InitializeAsync(int? deviceId)
        {
            _editingId = deviceId;

            await LoadCategoriesAsync();

            if (deviceId.HasValue)
            {
                Title = "编辑设备";
                await LoadDeviceAsync(deviceId.Value);
            }
            else
            {
                Title = "新增设备";
                SelectedStatus = StatusOptions.FirstOrDefault();
                SelectedCategory = CategoryOptions.FirstOrDefault();
            }
        }


        /// <summary>
        /// 保存设备信息
        /// </summary>
        /// <returns></returns>

        [RelayCommand]
        private async Task SaveAsync()
        {
            if (!Validate()) return;
            if (!TryReadMonitoring(out var slaveId, out var startAddress, out var registerCount)) return;

            IsSaving = true;
            ErrorMessage = null;

            try
            {
                if (_editingId.HasValue)
                {
                    var request = new UpdateDeviceDto
                    {
                        Name = Name.Trim(),
                        Code = Code.Trim(),
                        Status = SelectedStatus!.Value,
                        CategoryId = SelectedCategory!.Id,
                        Remark = Remark?.Trim(),
                        EnableMonitoring = EnableMonitoring,
                        ModbusSlaveId = slaveId,
                        ModbusStartAddress = startAddress,
                        ModbusRegisterCount = registerCount
                    };
                    await _deviceService.UpdateAsync(_editingId.Value, request);
                }
                else
                {
                    var request = new CreateDeviceDto
                    {
                        Name = Name.Trim(),
                        Code = Code.Trim(),
                        Status = SelectedStatus!.Value,
                        CategoryId = SelectedCategory!.Id,
                        Remark = Remark?.Trim(),
                        EnableMonitoring = EnableMonitoring,
                        ModbusSlaveId = slaveId,
                        ModbusStartAddress = startAddress,
                        ModbusRegisterCount = registerCount
                    };
                    await _deviceService.CreateAsync(request);
                }

                RequestClose?.Invoke(true);
            }
            finally
            {
                IsSaving = false;
            }
        }
        /// <summary>
        /// 关闭窗口行为
        /// </summary>

        [RelayCommand]
        private void Cancel() => RequestClose?.Invoke(false);

        /// <summary>
        /// 加载全部分类
        /// </summary>
        /// <returns></returns>
        private async Task LoadCategoriesAsync()
        {
            try
            {
                var categories = await _categoryService.GetAllAsync();
                CategoryOptions.Clear();
                foreach (var c in categories) CategoryOptions.Add(c);
            }
            catch (Exception ex)
            {
                ErrorMessage = $"加载分类失败：{ex.Message}";
            }
        }
        /// <summary>
        /// ID加载某个设备信息
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        private async Task LoadDeviceAsync(int id)
        {
            try
            {
                var device = await _deviceService.GetByIdAsync(id);
                if (device == null)
                {
                    ErrorMessage = $"设备 {id} 不存在";
                    return;
                }

                Name = device.Name;
                Code = device.Code;
                SelectedStatus = StatusOptions.FirstOrDefault(o => o.Value == device.Status);
                SelectedCategory = CategoryOptions.FirstOrDefault(c => c.Id == device.CategoryId);
                Remark = device.Remark;
                EnableMonitoring = device.EnableMonitoring;
                SlaveIdText = device.ModbusSlaveId?.ToString() ?? string.Empty;
                StartAddressText = (device.ModbusStartAddress ?? 0).ToString();
                RegisterCountText = (device.ModbusRegisterCount ?? 10).ToString();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"加载设备失败：{ex.Message}";
            }
        }
        /// <summary>
        /// 校验
        /// </summary>
        /// <returns></returns>
        private bool Validate()
        {
            if (string.IsNullOrWhiteSpace(Name)) { ErrorMessage = "设备名称不能为空"; return false; }
            if (string.IsNullOrWhiteSpace(Code)) { ErrorMessage = "设备编号不能为空"; return false; }
            if (SelectedStatus == null) { ErrorMessage = "请选择设备状态"; return false; }
            if (SelectedCategory == null) { ErrorMessage = "请选择设备分类"; return false; }
            if (Remark?.Length > 200){ ErrorMessage = $"备注不能超过 200 字符（当前 {Remark.Length} 字符）"; return false; }
            return true;
        }

        /// <summary>
        /// 解析 Modbus 参数：启用监控时从站号与寄存器数量必填
        /// </summary>
        private bool TryReadMonitoring(out byte? slaveId, out ushort? startAddress, out ushort? registerCount)
        {
            slaveId = null;
            startAddress = null;
            registerCount = null;

            if (!EnableMonitoring) return true;

            if (!byte.TryParse((SlaveIdText ?? string.Empty).Trim(), out var slave) || slave == 0 || slave > 247)
            {
                ErrorMessage = "启用监控时，从站号必须是 1-247 之间的整数";
                return false;
            }

            if (!ushort.TryParse((StartAddressText ?? string.Empty).Trim(), out var start))
            {
                ErrorMessage = "起始寄存器地址必须是 0-65535 之间的整数";
                return false;
            }

            if (!ushort.TryParse((RegisterCountText ?? string.Empty).Trim(), out var count) || count < 3 || count > 125)
            {
                ErrorMessage = "寄存器数量必须在 3-125 之间（至少 3 个：温度、压力、转速）";
                return false;
            }

            slaveId = slave;
            startAddress = start;
            registerCount = count;
            return true;
        }
    }
}
