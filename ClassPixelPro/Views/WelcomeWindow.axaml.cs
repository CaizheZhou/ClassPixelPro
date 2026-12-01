using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Labs.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using ClassPixelPro.Core;
using ClassPixelPro.Core.Controls;
using ClassPixelPro.Core.Helpers.UI;
using ClassPixelPro.Core.Models.UI;
using ClassPixelPro.Helpers;
using ClassPixelPro.Shared;
using ClassPixelPro.ViewModels;
using ClassPixelPro.Views.WelcomePages;
using DynamicData;
using FluentAvalonia.UI.Controls;
using Microsoft.Extensions.Logging;
using WindowsShortcutFactory;

namespace ClassPixelPro.Views;

public partial class WelcomeWindow : MyWindow, INavigationPageFactory
{
   
    public static readonly ICommand WelcomeNavigateBackCommand = new RoutedCommand(nameof(WelcomeNavigateBackCommand));
    
    public static readonly ICommand WelcomeNavigateForwardCommand = new RoutedCommand(nameof(WelcomeNavigateForwardCommand));
    
    public static readonly ICommand FinishWelcomeWizardCommand = new RoutedCommand(nameof(FinishWelcomeWizardCommand));

    public WelcomeViewModel ViewModel { get; } = IAppHost.GetService<WelcomeViewModel>();

    public List<Type> Pages { get; set; } = [];

    public bool IsOnboarding { get; set; } = false;

    public bool IsRefreshing { get; set; } = false;
    
    private Dictionary<Type, object?> PageCache { get; } = new();

    
    public WelcomeWindow()
    {
        InitializeComponent();
        DataContext = this;
        if (OperatingSystem.IsMacOS())
        {
            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaChromeHints = ExtendClientAreaChromeHints.PreferSystemChrome;
            ExtendClientAreaTitleBarHeightHint = -1;
            SystemDecorations = SystemDecorations.Full;
        }
        SetWelcomeExperience(false, true, false);
    }

    public void SetWelcomeExperience(bool isRefreshing, bool isOnboarding, bool isRefreshCompleted)
    {
        Pages = [   
            typeof(WelcomePage),
            typeof(LicensePage),
            typeof(RefreshingPage),
            typeof(GeneralPage),
            typeof(ColorThemePage),
            typeof(AppearancePage),
            typeof(SystemPage),
            typeof(FinishPage)
        ];
        if (isRefreshCompleted || !isRefreshing)
        {
            Pages.Remove(typeof(RefreshingPage));
        }
        if (isRefreshCompleted || !isOnboarding)
        {
            Pages.Remove(typeof(WelcomePage));
            Pages.Remove(typeof(LicensePage));
        }
        if (!isOnboarding)
        {
            Pages.Remove(typeof(SystemPage));
        }
        
        ViewModel.IsOnboarding = IsOnboarding = isOnboarding;
        IsRefreshing = isRefreshing;
    }
    
    // Create a page based on a Type, but you can create it however you want
    public Control? GetPage(Type srcType)
    {
        if (PageCache.TryGetValue(srcType, out var v) && v is Control control)
        {
            return control;
        }
        var page =  Activator.CreateInstance(srcType);
        if (page is IWelcomePage welcomePage)
        {
            welcomePage.ViewModel = ViewModel;
        }

        ViewModel.CurrentPage = srcType;
        PageCache[srcType] = page;
        return page as Control;
    }

    // Create a page based on an object, such as a view model
    public Control? GetPageFromObject(object target)
    {
        return null;
    }

    private void Control_OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (AppBase.Current.PackagingType == "deb")
        {
            ViewModel.CreateStartupShortcut = false;
        }
        
        MainFrame.Navigate(Pages[0]);
    }

    private void CommandBindingNavigateForward_OnExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        var current = ViewModel.CurrentPage ?? Pages[0];
        var index = Math.Min(Pages.IndexOf(current) + 1, Pages.Count - 1);
        var type = Pages[index];
        ViewModel.CurrentPage = type;
        MainFrame.Navigate(type);
    }

    private void CommandBindingNavigateBack_OnExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        var current = ViewModel.CurrentPage ?? Pages[0];
        var index = Math.Max(Pages.IndexOf(current) - 1, 0);
        var type = Pages[index];
        ViewModel.CurrentPage = type;
        MainFrame.Navigate(type);
    }

    [SupportedOSPlatform("windows")]
    private async Task CreateShortcutsWindows()
    {
        var startupPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "ClassPixelPro.lnk");
        var startMenuPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "ClassPixelPro.lnk");
        var desktopPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ClassPixelPro.lnk");
        using var shortcut = new WindowsShortcut();
        shortcut.Path = AppBase.ExecutingEntrance;
        shortcut.WorkingDirectory = Path.GetDirectoryName(AppBase.ExecutingEntrance);
        if (ViewModel.CreateStartupShortcut)
            shortcut.Save(startupPath);
        if (ViewModel.CreateStartMenuShortcut)
            shortcut.Save(startMenuPath);
        if (ViewModel.CreateDesktopShortcut)
            shortcut.Save(desktopPath);
        if (ViewModel.RegisterUrlScheme)
            UriProtocolRegisterHelper.Register();
        if (ViewModel is { CreateClassSwapShortcut: true, RegisterUrlScheme: true })
            await ShortcutHelpers.CreateClassSwapShortcutAsync();
    }
    
    private async Task CreateShortcutsFreedesktop()
    {
        var startupPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".config/autostart/cn.classpixelpro.app.desktop");
        var startMenuPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local/share/applications/cn.classpixelpro.app.desktop");
        var desktopPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ClassPixelPro.desktop");

        // isAutostart: true 让 Exec 带 --autostartup 参数（自启动模式下检测到已在运行直接退出，
        // 避免重复启动第二个实例）。此前漏传会把自启动项写成普通启动项。
        if (ViewModel.CreateStartupShortcut)
            await ShortcutHelpers.CreateFreedesktopShortcutAsync(startupPath, true);
        if (ViewModel.CreateStartMenuShortcut)
            await ShortcutHelpers.CreateFreedesktopShortcutAsync(startMenuPath);
        if (ViewModel.CreateDesktopShortcut)
            await ShortcutHelpers.CreateFreedesktopShortcutAsync(desktopPath);

        if (ViewModel.CreateStartupShortcut || ViewModel.CreateStartMenuShortcut || ViewModel.CreateDesktopShortcut)
        {
            await ShortcutHelpers.CopyFreeDesktopIconAsync();
        }
    }

    private async void CommandBindingFinishWizard_OnExecuted(object? sender, ExecutedRoutedEventArgs e)
    {
        ViewModel.CanClose = true;
        ViewModel.IsWizardCompleted = true;
        if (IsOnboarding)
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    await CreateShortcutsWindows();
                }

                if (OperatingSystem.IsLinux())
                {
                    await CreateShortcutsFreedesktop();
                }
            }
            catch (Exception ex)
            {
                App.GetService<ILogger<WelcomeWindow>>().LogError(ex, "无法创建快捷方式。");
            }
            ViewModel.TutorialService.ResetTutorialCompletedState();
            ViewModel.SettingsService.Settings.RefreshingToastIsOnboardingGuide = false;
        }

        if (IsRefreshing)
        {
            ViewModel.SettingsService.Settings.LeftRefreshingToastCounts = 0;
        }
        
        Close();
    }

    private async void Window_OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (ViewModel.CanClose || e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown || !IsOnboarding)
        {
            return;
        }

        e.Cancel = true;
        var r = await new ContentDialog()
        {
            Title = "退出 ClassPixelPro",
            Content = "您需要完成设置才能开始使用本应用。关闭此窗口将直接退出应用。",
            PrimaryButtonText = "退出",
            SecondaryButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary
        }.ShowAsync(this);
        if (r != ContentDialogResult.Primary)
        {
            return;
        }

        ViewModel.CanClose = true;
        Close();
    }
}