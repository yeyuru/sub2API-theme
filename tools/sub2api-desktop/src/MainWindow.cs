using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Sub2ApiDesktop
{
    internal sealed partial class MainWindow : Window
    {
        internal readonly LocalSettingsStore SettingsStore = new LocalSettingsStore();
        internal readonly CredentialVault Vault = new CredentialVault();
        internal LocalSettings Settings;
        internal ApiSession Session;
        internal ApiClient Api;
        internal DockerService Docker;
        internal readonly string ProjectRoot;

        private readonly ContentControl pageHost = new ContentControl();
        private readonly ScrollViewer pageScroll = new ScrollViewer();
        private readonly StackPanel navPanel = new StackPanel();
        private readonly Dictionary<string, Func<UIElement>> pageFactories = new Dictionary<string, Func<UIElement>>();
        private readonly Dictionary<string, UIElement> pageCache = new Dictionary<string, UIElement>();
        private readonly Dictionary<string, Button> navButtons = new Dictionary<string, Button>();
        private readonly DispatcherTimer statusTimer = new DispatcherTimer();
        private readonly TextBlock healthText = Ui.Text("检查中", 12, Theme.Muted, FontWeights.SemiBold);
        private readonly TextBlock accountText = Ui.Text("未登录", 12, Theme.Muted, FontWeights.SemiBold);
        private readonly TextBlock notificationText = Ui.Text(string.Empty, 12, Theme.Muted, FontWeights.Normal);
        private string currentPage = "service";
        private bool busy;

        internal ObservableCollection<ContainerRow> ContainerRows = new ObservableCollection<ContainerRow>();

        public MainWindow()
        {
            AppPaths.Ensure();
            Settings = SettingsStore.Load();
            ProjectRoot = AppPaths.FindProjectRoot();
            Docker = new DockerService(ProjectRoot, delegate { return Settings; });
            Api = new ApiClient(delegate { return Session; }, OnSessionChanged, OnSessionExpired);

            Title = "Sub2API 蓝星桌面控制台";
            Width = 1380;
            Height = 860;
            MinWidth = 1180;
            MinHeight = 760;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.Background;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            FontSize = 14;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 34,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

            BuildShell();
            RegisterPages();
            RebuildNavigation();
            Navigate("service");

            statusTimer.Interval = TimeSpan.FromSeconds(Settings.RefreshSeconds);
            statusTimer.Tick += async delegate { await RefreshServiceStatusAsync(false); };
            Loaded += OnLoaded;
            Closed += delegate { statusTimer.Stop(); };
        }

        private void BuildShell()
        {
            var shell = new Grid();
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(70) });
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Content = new Border { BorderBrush = Theme.Border, BorderThickness = new Thickness(1), Child = shell };

            shell.Children.Add(BuildWindowTitleBar());

            var top = new Grid { Background = Theme.SurfaceAlt, Margin = new Thickness(0), Height = 70 };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(255) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var brand = Ui.Text("Sub2API  蓝星控制台", 21, Theme.Text, FontWeights.Bold);
            brand.Margin = new Thickness(26, 0, 0, 0);
            top.Children.Add(brand);

            notificationText.TextTrimming = TextTrimming.CharacterEllipsis;
            notificationText.Margin = new Thickness(10, 0, 10, 0);
            Grid.SetColumn(notificationText, 1);
            top.Children.Add(notificationText);

            var healthChip = Chip(healthText, Theme.Surface);
            healthChip.Margin = new Thickness(0, 17, 10, 17);
            Grid.SetColumn(healthChip, 2);
            top.Children.Add(healthChip);

            var endpoint = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var link = new Hyperlink(new Run(AppPaths.ApiBase)) { NavigateUri = new Uri(AppPaths.ApiBase), Foreground = Theme.Highlight, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand };
            link.RequestNavigate += delegate(object sender, RequestNavigateEventArgs args) { OpenUrl(AppPaths.ApiBase); args.Handled = true; };
            endpoint.Inlines.Add(link);
            Grid.SetColumn(endpoint, 3);
            top.Children.Add(endpoint);
            var globalActions = Ui.Actions(
                Ui.Button("\u590d\u5236", delegate
                {
                    CopyText(AppPaths.ApiBase);
                    Notify("\u7f51\u5173\u5730\u5740\u5df2\u590d\u5236\u3002", false);
                }, false),
                Ui.Button("\u5237\u65b0", async delegate
                {
                    RefreshPage(currentPage);
                    await RefreshServiceStatusAsync(true);
                    Notify("\u5f53\u524d\u9875\u5df2\u5237\u65b0\u3002", false);
                }, false));
            globalActions.Margin = new Thickness(0, 0, 12, 0);
            Grid.SetColumn(globalActions, 4);
            top.Children.Add(globalActions);

            var accountChip = Chip(accountText, Theme.Surface);
            accountChip.Margin = new Thickness(0, 17, 18, 17);
            accountChip.Cursor = Cursors.Hand;
            accountChip.MouseLeftButtonUp += delegate { Navigate(Session == null ? "login" : "account"); };
            Grid.SetColumn(accountChip, 5);
            top.Children.Add(accountChip);
            Grid.SetRow(top, 1);
            shell.Children.Add(top);

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(body, 2);
            shell.Children.Add(body);

            var navLayer = new Grid { Background = Theme.Sidebar, ClipToBounds = true };
            navLayer.Children.Add(Ui.BackgroundAsset("background-sidebar.png", 0.10));
            var navScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = Brushes.Transparent,
                Content = navPanel
            };
            navPanel.Margin = new Thickness(16, 20, 16, 18);
            navLayer.Children.Add(navScroll);
            body.Children.Add(navLayer);

            pageScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            pageScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            pageScroll.PanningMode = PanningMode.VerticalOnly;
            pageScroll.Background = Brushes.Transparent;
            pageScroll.Padding = new Thickness(30, 24, 30, 30);
            pageScroll.Content = pageHost;
            pageHost.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            var contentLayer = new Grid { Background = Theme.Background, ClipToBounds = true };
            contentLayer.Children.Add(Ui.BackgroundAsset("background-shell.png", 0.13));
            contentLayer.Children.Add(pageScroll);
            Grid.SetColumn(contentLayer, 1);
            body.Children.Add(contentLayer);
        }

        private UIElement BuildWindowTitleBar()
        {
            var bar = new Grid { Background = Theme.TitleBar };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var identity = Ui.Actions(Ui.ImageAsset("app-icon-256.png", 20, 20), Ui.Text("Sub2API 蓝星桌面控制台", 12.5, Theme.Text, FontWeights.SemiBold));
            identity.Margin = new Thickness(11, 0, 0, 0);
            bar.Children.Add(identity);

            var buttons = Ui.Actions(
                WindowButton("—", delegate { WindowState = WindowState.Minimized; }, false),
                WindowButton("□", delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }, false),
                WindowButton("×", delegate { Close(); }, true));
            Grid.SetColumn(buttons, 1);
            bar.Children.Add(buttons);
            bar.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs args)
            {
                if (args.ChangedButton != MouseButton.Left) return;
                if (args.ClickCount == 2) WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                else DragMove();
            };
            return bar;
        }

        private Button WindowButton(string content, RoutedEventHandler action, bool close)
        {
            var button = new Button
            {
                Content = content,
                Width = 46,
                Height = 33,
                Background = Brushes.Transparent,
                Foreground = Theme.Text,
                BorderThickness = new Thickness(0),
                FontSize = close ? 19 : 15,
                Cursor = Cursors.Hand,
                Focusable = false
            };
            button.Click += action;
            button.MouseEnter += delegate { button.Background = close ? Theme.Danger : Theme.Hover; };
            button.MouseLeave += delegate { button.Background = Brushes.Transparent; };
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            return button;
        }

        private static Border Chip(UIElement child, Brush background)
        {
            return new Border { Background = background, BorderBrush = Theme.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Padding = new Thickness(13, 0, 13, 0), Child = child };
        }

        private void RegisterPages()
        {
            pageFactories["service"] = BuildServicePage;
            pageFactories["login"] = BuildLoginPage;
            pageFactories["logs"] = BuildLogsPage;
            pageFactories["local-settings"] = BuildLocalSettingsPage;
            pageFactories["dashboard"] = BuildUserDashboardPage;
            pageFactories["keys"] = BuildApiKeysPage;
            pageFactories["usage"] = BuildUsagePage;
            pageFactories["models"] = BuildModelsPage;
            pageFactories["account"] = BuildAccountPage;
            pageFactories["admin-dashboard"] = BuildAdminDashboardPage;
            pageFactories["upstreams"] = BuildUpstreamsPage;
            pageFactories["routes"] = BuildRoutesPage;
            pageFactories["users"] = BuildUsersPage;
            pageFactories["ops"] = BuildOpsPage;
            pageFactories["config"] = BuildConfigPage;
        }

        internal void RebuildNavigation()
        {
            navPanel.Children.Clear();
            navButtons.Clear();
            AddNavGroup("本地服务");
            AddNav("service", "服务概览");
            AddNav("logs", "运行日志");
            AddNav("local-settings", "本地设置");
            if (Session == null)
            {
                AddNavGroup("账户");
                AddNav("login", "账户登录");
            }
            else
            {
                AddNavGroup("我的空间");
                AddNav("dashboard", "我的工作台");
                AddNav("keys", "API Key");
                AddNav("usage", "使用记录");
                AddNav("models", "可用模型");
                AddNav("account", "账户与安全");
                if (Session.IsAdmin)
                {
                    AddNavGroup("管理员");
                    AddNav("admin-dashboard", "管理概览");
                    AddNav("upstreams", "上游账号");
                    AddNav("routes", "价格与路由");
                    AddNav("users", "用户管理");
                    AddNav("ops", "运维监控");
                    AddNav("config", "配置中心");
                }
            }

            var spacer = new Border { Height = 1, Background = Theme.Border, Margin = new Thickness(8, 18, 8, 14) };
            navPanel.Children.Add(spacer);
            var path = Ui.Text(string.IsNullOrEmpty(ProjectRoot) ? "未找到项目目录" : ProjectRoot, 11.5, Theme.Muted, FontWeights.Normal);
            path.Margin = new Thickness(9, 0, 6, 6);
            path.TextTrimming = TextTrimming.CharacterEllipsis;
            path.ToolTip = ProjectRoot;
            navPanel.Children.Add(path);
            SelectNav(currentPage);
        }

        private void AddNavGroup(string title)
        {
            var label = Ui.Text(title, 11.5, Theme.Muted, FontWeights.SemiBold);
            label.Margin = new Thickness(10, navPanel.Children.Count == 0 ? 0 : 16, 0, 6);
            navPanel.Children.Add(label);
        }

        private void AddNav(string key, string title)
        {
            var button = Ui.Button(title, delegate { Navigate(key); }, false);
            button.Height = 40;
            button.FontSize = 14;
            button.MinWidth = 0;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Padding = new Thickness(15, 0, 0, 0);
            button.Margin = new Thickness(0, 1, 0, 1);
            button.Background = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            navPanel.Children.Add(button);
            navButtons[key] = button;
        }

        internal void Navigate(string key)
        {
            Func<UIElement> factory;
            if (!pageFactories.TryGetValue(key, out factory)) return;
            if (!CanOpen(key))
            {
                Notify("当前账号没有此功能权限。", true);
                return;
            }
            UIElement page;
            if (!pageCache.TryGetValue(key, out page))
            {
                page = factory();
                pageCache[key] = page;
            }
            currentPage = key;
            pageHost.Content = page;
            pageScroll.ScrollToTop();
            SelectNav(key);
            RefreshPage(key);
        }

        private bool CanOpen(string key)
        {
            if (key == "service" || key == "logs" || key == "local-settings" || key == "login") return true;
            if (Session == null) return false;
            if (key == "admin-dashboard" || key == "upstreams" || key == "routes" || key == "users" || key == "ops" || key == "config") return Session.IsAdmin;
            return true;
        }

        private void SelectNav(string key)
        {
            foreach (var pair in navButtons)
            {
                pair.Value.Background = pair.Key == key ? Theme.Primary : Brushes.Transparent;
                pair.Value.Foreground = pair.Key == key ? Theme.Text : Theme.Muted;
            }
        }

        private void RefreshPage(string key)
        {
            if (key == "service") RefreshServicePage();
            else if (key == "logs") RefreshLogsPage();
            else if (key == "dashboard") RefreshUserDashboard();
            else if (key == "keys") RefreshApiKeys();
            else if (key == "usage") RefreshUsage();
            else if (key == "models") RefreshModels();
            else if (key == "account") RefreshAccount();
            else if (key == "admin-dashboard") RefreshAdminDashboard();
            else if (key == "upstreams") RefreshUpstreams();
            else if (key == "routes") RefreshRoutes();
            else if (key == "users") RefreshUsers();
            else if (key == "ops") RefreshOps();
        }

        private async void OnLoaded(object sender, RoutedEventArgs args)
        {
            statusTimer.Start();
            await RefreshServiceStatusAsync(true);
            if (Settings.AutoStartServices && !string.IsNullOrEmpty(ProjectRoot)) await StartServicesAsync(true);
            await TryAutoLoginAsync();
            if (Settings.StartMinimized) WindowState = WindowState.Minimized;
        }

        internal async Task RefreshServiceStatusAsync(bool quiet)
        {
            try
            {
                var healthy = await Docker.IsHealthyAsync();
                healthText.Text = healthy ? "服务正常" : "服务未就绪";
                healthText.Foreground = healthy ? Theme.Success : Theme.Warning;
                if (currentPage == "service") await LoadContainersAsync();
                if (!quiet) Notify(healthy ? "服务状态已刷新。" : "服务尚未就绪。", !healthy);
            }
            catch (Exception exception)
            {
                healthText.Text = "检查失败";
                healthText.Foreground = Theme.Danger;
                if (!quiet) Notify(exception.Message, true);
            }
        }

        internal async Task LoadContainersAsync()
        {
            var rows = await Docker.ContainersAsync();
            ContainerRows.Clear();
            foreach (var row in rows) ContainerRows.Add(row);
            UpdateServicePageStatus(rows.Count, await Docker.IsHealthyAsync());
        }

        internal async Task StartServicesAsync(bool automatic)
        {
            if (busy) return;
            busy = true;
            Notify(automatic ? "正在自动启动服务…" : "正在启动服务…", false);
            try
            {
                await Docker.StartAsync();
                var ready = await Docker.WaitHealthyAsync();
                Notify(ready ? "Sub2API 已就绪。" : "容器已启动，网关仍在初始化。", !ready);
                await RefreshServiceStatusAsync(true);
            }
            catch (Exception exception) { Notify("启动失败：" + SecretFilter.Clean(exception.Message), true); }
            finally { busy = false; }
        }

        internal async Task StopServicesAsync()
        {
            if (busy) return;
            busy = true;
            try
            {
                Notify("正在停止服务…", false);
                await Docker.StopAsync();
                Notify("服务已停止，数据未删除。", false);
                await RefreshServiceStatusAsync(true);
            }
            catch (Exception exception) { Notify("停止失败：" + SecretFilter.Clean(exception.Message), true); }
            finally { busy = false; }
        }

        internal async Task RestartServicesAsync()
        {
            if (busy) return;
            busy = true;
            try
            {
                Notify("正在重启服务…", false);
                await Docker.RestartAsync();
                var ready = await Docker.WaitHealthyAsync();
                Notify(ready ? "服务重启完成。" : "服务仍在初始化。", !ready);
                await RefreshServiceStatusAsync(true);
            }
            catch (Exception exception) { Notify("重启失败：" + SecretFilter.Clean(exception.Message), true); }
            finally { busy = false; }
        }

        private async Task TryAutoLoginAsync()
        {
            if (!Settings.AutoLogin || Session != null) return;
            var saved = Vault.Load();
            if (string.IsNullOrEmpty(saved.RefreshToken)) return;
            try
            {
                Notify("正在恢复登录…", false);
                var restored = await Api.RestoreAsync(saved.Email, saved.RefreshToken);
                if (restored != null)
                {
                    SetSession(restored);
                    saved.RefreshToken = restored.RefreshToken;
                    Vault.Save(saved);
                    Navigate("dashboard");
                    Notify("已自动登录。", false);
                }
            }
            catch
            {
                Settings.AutoLogin = false;
                SettingsStore.Save(Settings);
                Notify("自动登录已失效，请重新登录。", true);
            }
        }

        internal void SetSession(ApiSession session)
        {
            Session = session;
            accountText.Text = AccountLabel(session);
            accountText.Foreground = session == null ? Theme.Muted : Theme.Highlight;
            pageCache.Remove("login");
            RebuildNavigation();
        }

        private void OnSessionChanged(ApiSession session)
        {
            Dispatcher.Invoke(delegate
            {
                Session = session;
                accountText.Text = AccountLabel(session);
                var saved = Vault.Load();
                if (session != null && Settings.AutoLogin)
                {
                    saved.Email = session.Email;
                    saved.RefreshToken = session.RefreshToken;
                    Vault.Save(saved);
                }
            });
        }

        private static string SessionDisplayName(ApiSession session)
        {
            if (session == null) return "访客";
            if (!string.IsNullOrWhiteSpace(session.DisplayName)) return session.DisplayName.Trim();
            return session.IsAdmin ? "管理员" : "用户";
        }

        private static string AccountLabel(ApiSession session)
        {
            if (session == null) return "未登录";
            var role = session.IsAdmin ? "管理员" : "用户";
            var name = SessionDisplayName(session);
            return string.Equals(role, name, StringComparison.OrdinalIgnoreCase) ? role : role + " · " + name;
        }

        private void OnSessionExpired()
        {
            Dispatcher.Invoke(delegate
            {
                Session = null;
                Settings.AutoLogin = false;
                SettingsStore.Save(Settings);
                var saved = Vault.Load();
                saved.RefreshToken = string.Empty;
                Vault.Save(saved);
                accountText.Text = "未登录";
                RebuildNavigation();
                Navigate("login");
                Notify("登录已过期。", true);
            });
        }

        internal async Task LogoutAsync()
        {
            var old = Session;
            await Api.LogoutAsync(old);
            Session = null;
            Settings.AutoLogin = false;
            SettingsStore.Save(Settings);
            var saved = Vault.Load();
            saved.RefreshToken = string.Empty;
            Vault.Save(saved);
            accountText.Text = "未登录";
            pageCache.Clear();
            RebuildNavigation();
            Navigate("login");
            Notify("已退出登录。", false);
        }

        internal bool RequireSession(bool admin)
        {
            if (Session == null)
            {
                Navigate("login");
                Notify("请先登录。", true);
                return false;
            }
            if (admin && !Session.IsAdmin)
            {
                Notify("需要管理员权限。", true);
                return false;
            }
            return true;
        }

        internal void Notify(string message, bool error)
        {
            notificationText.Text = SecretFilter.Clean(message ?? string.Empty);
            notificationText.Foreground = error ? Theme.Danger : Theme.Muted;
            notificationText.ToolTip = notificationText.Text;
        }

        internal static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
            catch { }
        }

        internal static void OpenFolder(string path)
        {
            try { if (Directory.Exists(path)) Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + path + "\"", UseShellExecute = true }); }
            catch { }
        }

        internal static void CopyText(string value)
        {
            if (!string.IsNullOrEmpty(value)) Clipboard.SetText(value);
        }

        partial void UpdateServicePageStatus(int containerCount, bool healthy);
        partial void RefreshServicePage();
        partial void RefreshLogsPage();
        partial void RefreshUserDashboard();
        partial void RefreshApiKeys();
        partial void RefreshUsage();
        partial void RefreshModels();
        partial void RefreshAccount();
        partial void RefreshAdminDashboard();
        partial void RefreshUpstreams();
        partial void RefreshRoutes();
        partial void RefreshUsers();
        partial void RefreshOps();
    }
}
