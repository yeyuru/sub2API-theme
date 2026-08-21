using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sub2ApiDesktop
{
    internal sealed partial class MainWindow
    {
        private TextBlock serviceTitle;
        private TextBlock serviceSummary;
        private TextBlock serviceContainerCount;
        private DataGrid serviceGrid;

        private TextBox loginEmail;
        private PasswordBox loginPassword;
        private TextBox loginPasswordVisible;
        private TextBox loginTotp;
        private CheckBox loginRememberEmail;
        private CheckBox loginRememberPassword;
        private CheckBox loginAuto;
        private TextBlock loginStatus;
        private Button loginSubmit;
        private string loginTempToken;

        private TextBox logsBox;
        private ComboBox logsService;
        private ComboBox logsLevel;
        private TextBox logsSearch;
        private CheckBox logsPause;
        private string rawLogs = string.Empty;

        private CheckBox settingAutoStart;
        private CheckBox settingAutoDocker;
        private CheckBox settingMinimize;
        private TextBox settingLogLines;
        private TextBox settingRefresh;

        private UIElement BuildServicePage()
        {
            var root = new StackPanel();
            root.Children.Add(Ui.PageHeader("服务概览", Ui.Actions(
                Ui.Button("启动", async delegate { await StartServicesAsync(false); }, true),
                Ui.Button("停止", async delegate { await StopServicesAsync(); }, false),
                Ui.Button("重启", async delegate { await RestartServicesAsync(); }, false),
                Ui.Button("刷新", async delegate { await RefreshServiceStatusAsync(false); }, false))));

            var summary = new Grid();
            summary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            summary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            summary.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            serviceTitle = Ui.Text("检查中", 25, Theme.Warning, FontWeights.Bold);
            serviceSummary = Ui.Text("正在读取 Docker 和网关状态", 12, Theme.Muted, FontWeights.Normal);
            var serviceStack = new StackPanel();
            serviceStack.Children.Add(Ui.Text("网关", 12, Theme.Muted, FontWeights.SemiBold));
            serviceStack.Children.Add(serviceTitle);
            serviceStack.Children.Add(serviceSummary);
            var first = Ui.Card(serviceStack);
            first.Margin = new Thickness(0, 0, 12, 14);
            summary.Children.Add(first);

            serviceContainerCount = Ui.Text("0", 25, Theme.Highlight, FontWeights.Bold);
            var countStack = new StackPanel();
            countStack.Children.Add(Ui.Text("运行容器", 12, Theme.Muted, FontWeights.SemiBold));
            countStack.Children.Add(serviceContainerCount);
            countStack.Children.Add(Ui.Text("Sub2API · PostgreSQL · Redis", 12, Theme.Muted, FontWeights.Normal));
            var second = Ui.Card(countStack);
            second.Margin = new Thickness(0, 0, 12, 14);
            Grid.SetColumn(second, 1);
            summary.Children.Add(second);

            var endpointStack = new StackPanel();
            endpointStack.Children.Add(Ui.Text("统一 API 地址", 12, Theme.Muted, FontWeights.SemiBold));
            endpointStack.Children.Add(Ui.Text(AppPaths.ApiBase, 18, Theme.Highlight, FontWeights.Bold));
            endpointStack.Children.Add(Ui.Actions(
                Ui.Button("打开", delegate { OpenUrl(AppPaths.ApiBase); }, false),
                Ui.Button("复制", delegate { CopyText(AppPaths.ApiBase); Notify("API 地址已复制。", false); }, false)));
            var third = Ui.Card(endpointStack);
            Grid.SetColumn(third, 2);
            summary.Children.Add(third);
            root.Children.Add(summary);

            serviceGrid = Ui.DataGrid();
            serviceGrid.MinHeight = 180;
            serviceGrid.MaxHeight = 300;
            serviceGrid.ItemsSource = ContainerRows;
            serviceGrid.Columns.Add(Ui.Column("容器", "Name", 190));
            serviceGrid.Columns.Add(Ui.Column("状态", "State", 90));
            serviceGrid.Columns.Add(Ui.Column("运行信息", "Status", 0));
            serviceGrid.Columns.Add(Ui.Column("端口", "Ports", 250));
            var gridStack = new StackPanel();
            gridStack.Children.Add(Ui.Text("组件状态", 15, Theme.Text, FontWeights.Bold));
            serviceGrid.Margin = new Thickness(0, 10, 0, 0);
            gridStack.Children.Add(serviceGrid);
            root.Children.Add(Ui.Card(gridStack));

            var quick = new WrapPanel();
            quick.Children.Add(Ui.Button("打开管理后台", delegate { OpenUrl(AppPaths.ApiBase + "/admin/dashboard"); }, true));
            quick.Children.Add(Ui.Button("复制 OpenAI Base URL", delegate { CopyText(AppPaths.ApiBase + "/v1"); Notify("OpenAI Base URL 已复制。", false); }, false));
            quick.Children.Add(Ui.Button("项目目录", delegate { OpenFolder(ProjectRoot); }, false));
            quick.Children.Add(Ui.Button("诊断工具", delegate { Navigate("local-settings"); }, false));
            root.Children.Add(Ui.Card(quick));
            return root;
        }

        partial void RefreshServicePage()
        {
            if (serviceGrid == null) return;
            var ignored = LoadContainersAsync();
        }

        partial void UpdateServicePageStatus(int containerCount, bool healthy)
        {
            if (serviceTitle == null) return;
            serviceTitle.Text = healthy ? "正常" : (containerCount > 0 ? "启动中" : "未运行");
            serviceTitle.Foreground = healthy ? Theme.Success : (containerCount > 0 ? Theme.Warning : Theme.Muted);
            serviceSummary.Text = healthy ? "数据库、缓存和网关已就绪" : (containerCount > 0 ? "容器已启动，等待健康检查" : "点击启动即可运行");
            serviceContainerCount.Text = containerCount.ToString(CultureInfo.InvariantCulture);
        }

        private UIElement BuildLoginPage()
        {
            var root = new StackPanel();
            root.Children.Add(Ui.PageHeader("账户登录", Ui.Button("管理网页", delegate { OpenUrl(AppPaths.ApiBase + "/login"); }, false)));
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(560) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var form = new StackPanel { MaxWidth = 520 };
            loginEmail = Ui.TextBox(Settings.RememberEmail ? Settings.RememberedEmail : string.Empty);
            loginPassword = Ui.PasswordBox();
            loginPasswordVisible = Ui.TextBox(string.Empty);
            loginPasswordVisible.Visibility = Visibility.Collapsed;
            loginTotp = Ui.TextBox(string.Empty);
            loginTotp.Visibility = Visibility.Collapsed;
            var saved = Vault.Load();
            if (Settings.RememberPassword && !string.IsNullOrEmpty(saved.Password)) loginPassword.Password = saved.Password;
            form.Children.Add(Ui.Field("邮箱", loginEmail));

            var passwordArea = new Grid();
            passwordArea.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            passwordArea.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var passwordLabel = Ui.Text("密码", 12, Theme.Muted, FontWeights.SemiBold);
            passwordLabel.Margin = new Thickness(0, 0, 0, 5);
            passwordArea.Children.Add(passwordLabel);
            var passwordGrid = new Grid();
            passwordGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            passwordGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetRow(passwordGrid, 1);
            passwordGrid.Children.Add(loginPassword);
            passwordGrid.Children.Add(loginPasswordVisible);
            var showPassword = new CheckBox { Content = "显示", Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            showPassword.Checked += delegate
            {
                loginPasswordVisible.Text = loginPassword.Password;
                loginPassword.Visibility = Visibility.Collapsed;
                loginPasswordVisible.Visibility = Visibility.Visible;
            };
            showPassword.Unchecked += delegate
            {
                loginPassword.Password = loginPasswordVisible.Text;
                loginPasswordVisible.Visibility = Visibility.Collapsed;
                loginPassword.Visibility = Visibility.Visible;
            };
            Grid.SetColumn(showPassword, 1);
            passwordGrid.Children.Add(showPassword);
            passwordArea.Children.Add(passwordGrid);
            passwordArea.Margin = new Thickness(0, 0, 0, 12);
            form.Children.Add(passwordArea);

            var totpField = Ui.Field("TOTP 验证码", loginTotp);
            form.Children.Add(totpField);
            loginRememberEmail = new CheckBox { Content = "记住邮箱", IsChecked = Settings.RememberEmail, Foreground = Theme.Text, Margin = new Thickness(0, 4, 18, 0) };
            loginRememberPassword = new CheckBox { Content = "记住密码", IsChecked = Settings.RememberPassword, Foreground = Theme.Text, Margin = new Thickness(0, 4, 18, 0) };
            loginAuto = new CheckBox { Content = "自动登录", IsChecked = Settings.AutoLogin, Foreground = Theme.Text, Margin = new Thickness(0, 4, 18, 0) };
            form.Children.Add(Ui.Actions(loginRememberEmail, loginRememberPassword, loginAuto));

            loginStatus = Ui.Text("", 12, Theme.Muted, FontWeights.Normal);
            loginStatus.Margin = new Thickness(0, 18, 0, 12);
            form.Children.Add(loginStatus);
            loginSubmit = Ui.Button("登录", async delegate { await SubmitLoginAsync(); }, true);
            form.Children.Add(Ui.Actions(
                loginSubmit,
                Ui.Button("清除登录信息", delegate { ClearSavedLogin(); }, false),
                Ui.Button("找回密码", delegate { OpenUrl(AppPaths.ApiBase + "/forgot-password"); }, false)));
            var formCard = Ui.Card(form);
            formCard.Padding = new Thickness(26);
            grid.Children.Add(formCard);

            var artPanel = new Grid { MinHeight = 540 };
            artPanel.Children.Add(Ui.ImageAsset("character-login.png", 440, 520));
            var artCard = Ui.Card(artPanel);
            artCard.Background = Theme.Brush("#DDE7ED");
            artCard.Margin = new Thickness(16, 0, 0, 14);
            Grid.SetColumn(artCard, 1);
            grid.Children.Add(artCard);
            root.Children.Add(grid);
            return root;
        }

        private async Task SubmitLoginAsync()
        {
            if (loginSubmit == null || busy) return;
            var email = loginEmail.Text.Trim();
            var password = loginPassword.Visibility == Visibility.Visible ? loginPassword.Password : loginPasswordVisible.Text;
            var totp = loginTotp.Text.Trim();
            if (string.IsNullOrEmpty(email) || (string.IsNullOrEmpty(password) && string.IsNullOrEmpty(loginTempToken)))
            {
                SetLoginStatus("请输入邮箱和密码。", true);
                return;
            }
            if (!string.IsNullOrEmpty(loginTempToken) && string.IsNullOrEmpty(totp))
            {
                SetLoginStatus("请输入 TOTP 验证码。", true);
                return;
            }
            busy = true;
            loginSubmit.IsEnabled = false;
            SetLoginStatus("正在登录…", false);
            try
            {
                ApiSession session;
                if (!string.IsNullOrEmpty(loginTempToken)) session = await Api.Login2FaAsync(loginTempToken, totp, email);
                else session = await Api.LoginAsync(email, password);
                SaveLoginPreferences(session, password);
                loginTempToken = string.Empty;
                SetSession(session);
                Navigate("dashboard");
                Notify("登录成功。", false);
            }
            catch (TwoFactorRequiredException exception)
            {
                loginTempToken = exception.TempToken;
                loginTotp.Visibility = Visibility.Visible;
                SetLoginStatus("账号已验证，请输入 TOTP。", false);
            }
            catch (Exception exception) { SetLoginStatus("登录失败：" + exception.Message, true); }
            finally
            {
                busy = false;
                loginSubmit.IsEnabled = true;
            }
        }

        private void SaveLoginPreferences(ApiSession session, string password)
        {
            Settings.RememberEmail = loginRememberEmail.IsChecked == true;
            Settings.RememberPassword = loginRememberPassword.IsChecked == true;
            Settings.AutoLogin = loginAuto.IsChecked == true;
            Settings.RememberedEmail = Settings.RememberEmail ? session.Email : string.Empty;
            SettingsStore.Save(Settings);
            if (Settings.RememberPassword || Settings.AutoLogin)
            {
                Vault.Save(new CredentialRecord
                {
                    Email = session.Email,
                    Password = Settings.RememberPassword ? password : string.Empty,
                    RefreshToken = Settings.AutoLogin ? session.RefreshToken : string.Empty
                });
            }
            else Vault.Clear();
        }

        private void ClearSavedLogin()
        {
            Vault.Clear();
            Settings.RememberedEmail = string.Empty;
            Settings.RememberEmail = true;
            Settings.RememberPassword = false;
            Settings.AutoLogin = false;
            SettingsStore.Save(Settings);
            if (loginEmail != null) loginEmail.Text = string.Empty;
            if (loginPassword != null) loginPassword.Password = string.Empty;
            if (loginPasswordVisible != null) loginPasswordVisible.Text = string.Empty;
            Notify("已清除保存的登录信息。", false);
        }

        private void SetLoginStatus(string message, bool error)
        {
            if (loginStatus == null) return;
            loginStatus.Text = SecretFilter.Clean(message);
            loginStatus.Foreground = error ? Theme.Danger : Theme.Muted;
        }

        private UIElement BuildLogsPage()
        {
            var root = new StackPanel();
            logsService = Ui.ComboBox("sub2api", "postgres", "redis", "全部");
            logsLevel = Ui.ComboBox("全部级别", "错误", "警告");
            logsSearch = Ui.TextBox(string.Empty);
            logsSearch.Width = 210;
            logsPause = new CheckBox { Content = "暂停刷新", Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0) };
            root.Children.Add(Ui.PageHeader("运行日志", Ui.Actions(
                logsService, logsLevel, logsSearch, logsPause,
                Ui.Button("刷新", async delegate { await LoadLogsAsync(); }, true),
                Ui.Button("导出", delegate { ExportLogs(); }, false))));
            logsBox = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                MinHeight = 600,
                Background = Theme.Brush("#041327"),
                Foreground = Theme.Text,
                BorderBrush = Theme.Border,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Padding = new Thickness(14)
            };
            logsSearch.TextChanged += delegate { ApplyLogFilter(); };
            logsLevel.SelectionChanged += delegate { ApplyLogFilter(); };
            root.Children.Add(Ui.Card(logsBox));
            return root;
        }

        partial void RefreshLogsPage()
        {
            if (logsBox == null || (logsPause != null && logsPause.IsChecked == true)) return;
            var ignored = LoadLogsAsync();
        }

        private async Task LoadLogsAsync()
        {
            if (logsBox == null) return;
            try
            {
                var service = logsService.SelectedItem == null ? "sub2api" : logsService.SelectedItem.ToString();
                rawLogs = await Docker.LogsAsync(service, Settings.LogLines);
                ApplyLogFilter();
                if (logsPause.IsChecked != true)
                {
                    logsBox.CaretIndex = logsBox.Text.Length;
                    logsBox.ScrollToEnd();
                }
            }
            catch (Exception exception) { Notify("读取日志失败：" + exception.Message, true); }
        }

        private void ApplyLogFilter()
        {
            if (logsBox == null) return;
            var search = logsSearch == null ? string.Empty : logsSearch.Text.Trim();
            var level = logsLevel == null || logsLevel.SelectedItem == null ? "全部级别" : logsLevel.SelectedItem.ToString();
            var builder = new StringBuilder();
            foreach (var line in (rawLogs ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!string.IsNullOrEmpty(search) && line.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (level == "错误" && line.IndexOf("error", StringComparison.OrdinalIgnoreCase) < 0 && line.IndexOf("错误", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (level == "警告" && line.IndexOf("warn", StringComparison.OrdinalIgnoreCase) < 0 && line.IndexOf("警告", StringComparison.OrdinalIgnoreCase) < 0) continue;
                builder.AppendLine(line);
            }
            logsBox.Text = SecretFilter.Clean(builder.ToString());
        }

        private void ExportLogs()
        {
            if (logsBox == null) return;
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "日志文件 (*.log)|*.log|文本文件 (*.txt)|*.txt", FileName = "sub2api-logs-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log" };
            if (dialog.ShowDialog() != true) return;
            File.WriteAllText(dialog.FileName, SecretFilter.Clean(logsBox.Text), Encoding.UTF8);
            Notify("日志已导出。", false);
        }

        private UIElement BuildLocalSettingsPage()
        {
            var root = new StackPanel();
            root.Children.Add(Ui.PageHeader("本地设置", null));
            var form = new StackPanel { MaxWidth = 650, HorizontalAlignment = HorizontalAlignment.Left };
            settingAutoStart = new CheckBox { Content = "启动桌面端时自动启动 Sub2API", IsChecked = Settings.AutoStartServices, Foreground = Theme.Text, Margin = new Thickness(0, 5, 0, 10) };
            settingAutoDocker = new CheckBox { Content = "Docker 未运行时自动启动 Docker Desktop", IsChecked = Settings.AutoStartDocker, Foreground = Theme.Text, Margin = new Thickness(0, 5, 0, 10) };
            settingMinimize = new CheckBox { Content = "启动完成后最小化窗口", IsChecked = Settings.StartMinimized, Foreground = Theme.Text, Margin = new Thickness(0, 5, 0, 18) };
            settingLogLines = Ui.TextBox(Settings.LogLines.ToString(CultureInfo.InvariantCulture));
            settingRefresh = Ui.TextBox(Settings.RefreshSeconds.ToString(CultureInfo.InvariantCulture));
            form.Children.Add(settingAutoStart);
            form.Children.Add(settingAutoDocker);
            form.Children.Add(settingMinimize);
            form.Children.Add(Ui.Field("日志最大行数（50-2000）", settingLogLines));
            form.Children.Add(Ui.Field("状态刷新间隔（5-120 秒）", settingRefresh));
            form.Children.Add(Ui.Actions(Ui.Button("保存", delegate { SaveLocalSettings(); }, true)));
            root.Children.Add(Ui.Card(form));

            var tools = new WrapPanel();
            tools.Children.Add(Ui.Button("项目目录", delegate { OpenFolder(ProjectRoot); }, false));
            tools.Children.Add(Ui.Button("运行目录", delegate { OpenFolder(AppPaths.RuntimeRoot); }, false));
            tools.Children.Add(Ui.Button("备份目录", delegate { OpenFolder(AppPaths.BackupDirectory); }, false));
            tools.Children.Add(Ui.Button("生成诊断包", async delegate { await CreateDiagnosticAsync(); }, true));
            root.Children.Add(Ui.Card(tools));
            return root;
        }

        private void SaveLocalSettings()
        {
            int lines;
            int seconds;
            if (!int.TryParse(settingLogLines.Text.Trim(), out lines) || lines < 50 || lines > 2000 || !int.TryParse(settingRefresh.Text.Trim(), out seconds) || seconds < 5 || seconds > 120)
            {
                Notify("日志行数或刷新间隔超出范围。", true);
                return;
            }
            Settings.AutoStartServices = settingAutoStart.IsChecked == true;
            Settings.AutoStartDocker = settingAutoDocker.IsChecked == true;
            Settings.StartMinimized = settingMinimize.IsChecked == true;
            Settings.LogLines = lines;
            Settings.RefreshSeconds = seconds;
            SettingsStore.Save(Settings);
            statusTimer.Interval = TimeSpan.FromSeconds(seconds);
            Notify("本地设置已保存。", false);
        }

        private async Task CreateDiagnosticAsync()
        {
            try
            {
                Notify("正在生成诊断包…", false);
                var path = await Docker.CreateDiagnosticAsync();
                OpenFolder(path);
                Notify("脱敏诊断包已生成。", false);
            }
            catch (Exception exception) { Notify("诊断失败：" + exception.Message, true); }
        }
    }
}
