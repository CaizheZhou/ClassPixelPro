using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ClassPixelPro.Core;
using ClassPixelPro.Core.Abstractions.Controls;
using ClassPixelPro.Core.Abstractions.Services;
using ClassPixelPro.Core.Abstractions.Services.Management;
using ClassPixelPro.Core.Models.Components;
using ClassPixelPro.Core.Services.Registry;
using ClassPixelPro.Shared;
using ClassPixelPro.Shared.Helpers;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Sentry;

namespace ClassPixelPro.Services;

using ComponentSettingsList = ObservableCollection<ComponentSettings>;

public class ComponentsService : ObservableRecipient, IComponentsService
{
    public static readonly string ComponentSettingsPath = Path.Combine(CommonDirectories.AppConfigPath, "ComponentLayouts/");

    private ComponentProfile _currentComponents = new();
    private IReadOnlyList<string> _componentConfigs = new List<string>();

    public static ComponentProfile DefaultComponentProfile { get; } = new()
    {
        Lines =
        {
            new MainWindowLineSettings()
            {
                Children =
                {
                    new ComponentSettings
                    {
                        Id = "df3f8295-21f6-482e-bada-fa0e5f14bb66"
                    },
                    new ComponentSettings
                    {
                        Id = "1db2017d-e374-4bc6-9d57-0b4adf03a6b8"
                    }
                }
            }
        }
    };

    private string SelectedConfigFullPath =>
        Path.GetFullPath(Path.Combine(ComponentSettingsPath, SettingsService.Settings.CurrentComponentConfig + ".json"));

    private string CurrentConfigFullPath =>
        Path.GetFullPath(Path.Combine(ComponentSettingsPath, CurrentConfigName + ".json"));

    private SettingsService SettingsService { get; }
    public ILogger<ComponentsService> Logger { get; }
    public IManagementService ManagementService { get; }

    private string CurrentConfigName { get; set; } = "Default";

    public ComponentsService(SettingsService settingsService, ILogger<ComponentsService> logger, IManagementService managementService)
    {
        SettingsService = settingsService;
        Logger = logger;
        ManagementService = managementService;
        SettingsService.Settings.PropertyChanged += SettingsOnPropertyChanged;

        if (!Directory.Exists(ComponentSettingsPath))
        {
            Directory.CreateDirectory(ComponentSettingsPath);
        }

        RefreshConfigs();
        LoadConfig();
        RefreshConfigs();
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingsService.Settings.CurrentComponentConfig))
            return;
        SaveConfig();
        LoadConfig();
    }

    public async Task LoadManagementConfig()
    {
        if (!ManagementService.IsManagementEnabled || ManagementService.Connection == null)
        {
            return;
        }
        
        IsManagementMode = true;
        try
        {
            if (!ManagementService.Manifest.ComponentsSource.IsNewerAndNotNull(ManagementService.Versions
                    .ComponentsVersion))
            {
                return;
            }
            CurrentComponents = await ManagementService.Connection
                .SaveJsonAsync<ComponentProfile>(ManagementService.Manifest.ComponentsSource.Value!,
                    Management.ManagementService.ManagementComponentsPath);
            ManagementService.Versions.ComponentsVersion = ManagementService.Manifest.ComponentsSource.Version;
            // 修复 P1-18：原实现更新了 Versions.ComponentsVersion 但没有调用 SaveSettings()，
            // 版本号只在内存，下次启动从磁盘读到旧值 → 每次启动重复拉取。
            // 在此处落盘确保版本号持久化。
            try
            {
                ManagementService.SaveSettings();
                Logger.LogTrace("已保存集控版本号（组件配置更新后）");
            }
            catch (Exception exSave)
            {
                Logger.LogWarning(exSave, "保存集控版本号失败（组件配置更新后）");
            }
        }
        catch (Exception e)
        {
            Logger.LogError(e, "无法从集控拉取组件配置");
            CurrentComponents =
                ConfigureFileHelper.LoadConfig<ComponentProfile>(Management.ManagementService
                    .ManagementComponentsPath);
        }
        LoadConfig();
    
    }

    private void LoadConfig()
    {
        if (!IsManagementMode)
        {
            if (!File.Exists(SelectedConfigFullPath))
            {
                CurrentComponents = ConfigureFileHelper.CopyObject(DefaultComponentProfile);
                SaveConfig();
            }
            else
            {
                CurrentComponents = ConfigureFileHelper.LoadConfig<ComponentProfile>(SelectedConfigFullPath);
            }
        }
        
        CurrentConfigName = SettingsService.Settings.CurrentComponentConfig;
        CurrentComponents.Lines.CollectionChanged += (s, e) => ConfigureFileHelper.SaveConfig(CurrentConfigFullPath, CurrentComponents);

        var migrated = false;
        foreach (var i in CurrentComponents.Lines.SelectMany(x => x.Children))
        {
            if (!ComponentRegistryService.MigrationPairs.TryGetValue(new Guid(i.Id), out var targetGuid))
            {
                if (i.AssociatedComponentInfo.ComponentType != null)
                    LoadComponentSettings(i, i.AssociatedComponentInfo.ComponentType.BaseType!);
                continue;
            }
            
            Logger.LogInformation("迁移组件 {} -> {}", i.Id, targetGuid);
            i.IsMigrated = true;
            i.MigrationSource = new Guid(i.Id);
            i.Id = targetGuid.ToString();
            migrated = true;
        }

        if (migrated)
        {
            SaveConfig();
        }
    }

    public void SaveConfig()
    {
        ConfigureFileHelper.SaveConfig(CurrentConfigFullPath, CurrentComponents);
    }

    public IReadOnlyList<string> ComponentConfigs
    {
        get => _componentConfigs;
        set
        {
            if (Equals(value, _componentConfigs)) return;
            _componentConfigs = value;
            OnPropertyChanged();
        }
    }

    public void RefreshConfigs()
    {
        ComponentConfigs = Directory.GetFiles(ComponentSettingsPath, "*.json").Select(Path.GetFileNameWithoutExtension).SkipWhile(x => x is null).ToList()!;
    }

    public bool IsManagementMode { get; set; } = false;


    public ComponentProfile CurrentComponents
    {
        get => _currentComponents;
        set
        {
            if (Equals(value, _currentComponents)) return;
            _currentComponents = value;
            OnPropertyChanged();
        }
    }

    public ComponentBase? GetComponent(ComponentSettings settings, bool isSettings)
    {
        var sb = Stopwatch.StartNew();
        var type = isSettings ? settings.AssociatedComponentInfo.SettingsType : settings.AssociatedComponentInfo.ComponentType;
        if (type == null)
        {
            return null;
        }

        var c = IAppHost.Host?.Services.GetService(type);
        if (c is not ComponentBase component)
        {
            return null;
        }


        var baseType = type.BaseType;
        var migrated = settings.IsMigrated && !isSettings;
        if (migrated)
        {
            if (baseType?.GetGenericArguments().Length > 0)
            {
                var settingsType = baseType.GetGenericArguments().First();
                var componentSettings = Activator.CreateInstance(settingsType);
                settings.Settings = componentSettings;
                component.SettingsInternal = componentSettings;
            }
            component.OnMigrated(settings.MigrationSource, settings.Settings);
        } 
        if (baseType?.GetGenericArguments().Length > 0 && !migrated)
        {
            var componentSettings = LoadComponentSettings(settings, baseType);

            component.SettingsInternal = componentSettings;
        }
        sb.Stop();
        if (sb.Elapsed >= TimeSpan.FromMilliseconds(500))
        {
            Logger.LogWarning("组件 {}/{} ({}) 初始化消耗了太长时间，耗时为 {}ms", settings.Id, isSettings ? "settings" : "component", settings.AssociatedComponentInfo.Name, sb.ElapsedMilliseconds);
        }
        return component;
    }

    internal static object? LoadComponentSettings(ComponentSettings settings, Type baseType)
    {
        var settingsType = baseType.GetGenericArguments().FirstOrDefault();
        if (settingsType == null)
        {
            return null;
        }
        var componentSettings = settings.Settings ?? Activator.CreateInstance(settingsType);
        if (componentSettings is JsonElement json)
        {
            try
            {
                componentSettings = json.Deserialize(settingsType);
            }
            catch ( Exception e )
            {
                // Web 下发的组件设置可能含非法值（如非空 DateTime 字段的 null、字符串枚举名）。
                // 如果让异常抛出，会在 ComponentsService 构造函数内炸掉 → 应用启动即死（12-05 事故）。
                // 单个组件的设置解析失败只影响它自己：回落默认实例，其余组件照常加载。
                // static 方法无法访问实例 Logger；此处失败已由调用方（LoadConfig 循环）可见，
                // 单组件静默降级即可（不写日志避免静态上下文依赖）
                System.Diagnostics.Debug.WriteLine($"组件 {settings.Id} 设置解析失败，使用默认设置: {e.Message}");
                componentSettings = Activator.CreateInstance(settingsType);
            }
        }
        settings.Settings = componentSettings;
        return componentSettings;
    }
}