using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Sub2ApiDesktop
{
    internal sealed partial class MainWindow
    {
        private TextBlock userBalance;
        private TextBlock userRequests;
        private TextBlock userTokens;
        private TextBlock userCost;
        private TextBlock userSuccess;
        private TextBlock userKeysMetric;
        private TextBlock dashboardGreeting;

        private readonly ObservableCollection<ApiKeyRow> apiKeyRows = new ObservableCollection<ApiKeyRow>();
        private DataGrid apiKeyGrid;
        private TextBox apiKeySearch;
        private ComboBox apiKeyStatus;
        private TextBlock apiKeyPageText;
        private int apiKeyPage = 1;
        private int apiKeyTotal;

        private readonly ObservableCollection<UsageRow> usageRows = new ObservableCollection<UsageRow>();
        private DataGrid usageGrid;
        private TextBox usageModel;
        private TextBox usageKeyId;
        private TextBlock usagePageText;
        private int usagePage = 1;
        private int usageTotal;

        private readonly ObservableCollection<AvailableItemRow> availableRows = new ObservableCollection<AvailableItemRow>();
        private DataGrid availableGrid;
        private TextBox apiExample;
        private ComboBox apiProtocol;

        private TextBlock profileEmail;
        private TextBlock profileName;
        private TextBlock profileRole;
        private TextBlock profileTotp;
        private TextBlock profileQuota;
        private PasswordBox currentPassword;
        private PasswordBox newPassword;

        private UIElement BuildUserDashboardPage()
        {
            var root = new StackPanel();
            root.Children.Add(Ui.PageHeader("我的工作台", Ui.Button("刷新", async delegate { await LoadUserDashboardAsync(); }, false)));
            var hero = new Grid();
            hero.MinHeight = 188;
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(245) });
            var hello = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 20, 0) };
            dashboardGreeting = Ui.Text("欢迎回来，" + SessionDisplayName(Session), 26, Theme.Text, FontWeights.Bold);
            hello.Children.Add(dashboardGreeting);
            var overview = Ui.Text("今日用量、服务状态与常用操作", 13, Theme.Muted, FontWeights.Normal);
            overview.Margin = new Thickness(0, 7, 0, 0);
            hello.Children.Add(overview);
            var quick = new WrapPanel { Margin = new Thickness(0, 20, 0, 0) };
            quick.Children.Add(Ui.Button("创建 API Key", delegate { Navigate("keys"); OpenCreateApiKey(); }, true));
            quick.Children.Add(Ui.Button("查看用量", delegate { Navigate("usage"); }, false));
            quick.Children.Add(Ui.Button("调用示例", delegate { Navigate("models"); }, false));
            hello.Children.Add(quick);
            hero.Children.Add(hello);
            var image = Ui.ImageAsset("character-dashboard.png", 225, 172);
            image.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(image, 1);
            hero.Children.Add(image);
            root.Children.Add(Ui.Card(hero));

            var metrics = new UniformGrid { Columns = 3, Rows = 2 };
            userBalance = Metric(metrics, "余额", "—", Theme.Highlight);
            userRequests = Metric(metrics, "今日请求", "—", Theme.Success);
            userTokens = Metric(metrics, "今日 Token", "—", Theme.Gold);
            userCost = Metric(metrics, "今日消费", "—", Theme.Highlight);
            userSuccess = Metric(metrics, "成功率", "—", Theme.Success);
            userKeysMetric = Metric(metrics, "API Key", "—", Theme.Highlight);
            root.Children.Add(metrics);

            var endpoints = new WrapPanel();
            endpoints.Children.Add(Ui.Button("OpenAI  /v1", delegate { CopyText(AppPaths.ApiBase + "/v1"); Notify("OpenAI 地址已复制。", false); }, false));
            endpoints.Children.Add(Ui.Button("Anthropic  /v1/messages", delegate { CopyText(AppPaths.ApiBase + "/v1/messages"); Notify("Anthropic 地址已复制。", false); }, false));
            endpoints.Children.Add(Ui.Button("Gemini  /v1beta", delegate { CopyText(AppPaths.ApiBase + "/v1beta"); Notify("Gemini 地址已复制。", false); }, false));
            root.Children.Add(Ui.Card(endpoints));
            return root;
        }

        private TextBlock Metric(Panel parent, string label, string value, System.Windows.Media.Brush color)
        {
            var metric = Ui.Text(value, 25, color, FontWeights.Bold);
            var stack = new StackPanel();
            stack.Children.Add(Ui.Text(label, 13, Theme.Muted, FontWeights.SemiBold));
            stack.Children.Add(metric);
            var card = Ui.Card(stack);
            card.Margin = new Thickness(0, 0, 12, 12);
            parent.Children.Add(card);
            return metric;
        }

        partial void RefreshUserDashboard()
        {
            if (userBalance == null) return;
            var ignored = LoadUserDashboardAsync();
        }

        private async Task LoadUserDashboardAsync()
        {
            if (!RequireSession(false) || userBalance == null) return;
            try
            {
                var statsTask = Api.GetAsync("/api/v1/usage/dashboard/stats", false, true);
                var profileTask = Api.GetAsync("/api/v1/user/profile", false, true);
                await Task.WhenAll(statsTask, profileTask);
                var stats = Json.Object(statsTask.Result);
                var profile = Json.Object(profileTask.Result);
                var displayName = Json.String(profile, "username", "name", "display_name");
                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    Session.DisplayName = displayName.Trim();
                    dashboardGreeting.Text = "欢迎回来，" + SessionDisplayName(Session);
                    accountText.Text = AccountLabel(Session);
                }
                userBalance.Text = "$" + Json.Decimal(profile, "balance", "quota").ToString("0.0000", CultureInfo.InvariantCulture);
                userRequests.Text = Json.Long(stats, "today_requests", "total_requests", "requests").ToString("N0", CultureInfo.InvariantCulture);
                var tokens = Json.Long(stats, "today_tokens", "total_tokens", "tokens");
                if (tokens == 0) tokens = Json.Long(stats, "input_tokens") + Json.Long(stats, "output_tokens") + Json.Long(stats, "cache_tokens");
                userTokens.Text = tokens.ToString("N0", CultureInfo.InvariantCulture);
                userCost.Text = "$" + Json.Decimal(stats, "today_cost", "actual_cost", "cost").ToString("0.0000", CultureInfo.InvariantCulture);
                var total = Json.Decimal(stats, "total_requests", "requests");
                var success = Json.Decimal(stats, "success_requests", "successful_requests");
                userSuccess.Text = total <= 0 ? "—" : (success / total * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
                userKeysMetric.Text = Json.Long(stats, "active_api_keys", "total_api_keys", "api_keys").ToString(CultureInfo.InvariantCulture);
                Notify("工作台已刷新。", false);
            }
            catch (Exception exception) { Notify("读取工作台失败：" + exception.Message, true); }
        }

        private UIElement BuildApiKeysPage()
        {
            var root = new StackPanel();
            apiKeySearch = Ui.TextBox(string.Empty);
            apiKeySearch.Width = 190;
            apiKeyStatus = Ui.ComboBox("全部状态", "active", "inactive", "quota_exhausted", "expired");
            root.Children.Add(Ui.PageHeader("API Key", Ui.Actions(
                apiKeySearch, apiKeyStatus,
                Ui.Button("查询", delegate { apiKeyPage = 1; RefreshApiKeys(); }, false),
                Ui.Button("创建", delegate { OpenCreateApiKey(); }, true),
                Ui.Button("刷新", async delegate { await LoadApiKeysAsync(); }, false))));

            apiKeyGrid = Ui.DataGrid();
            apiKeyGrid.ItemsSource = apiKeyRows;
            apiKeyGrid.Columns.Add(Ui.Column("名称", "Name", 150));
            apiKeyGrid.Columns.Add(Ui.Column("Key", "MaskedKey", 170));
            apiKeyGrid.Columns.Add(Ui.Column("分组", "Group", 120));
            apiKeyGrid.Columns.Add(Ui.Column("状态", "Status", 95));
            apiKeyGrid.Columns.Add(Ui.Column("额度", "Quota", 85));
            apiKeyGrid.Columns.Add(Ui.Column("已用", "Used", 85));
            apiKeyGrid.Columns.Add(Ui.Column("有效期", "Expiry", 145));
            apiKeyGrid.Columns.Add(Ui.Column("最近使用", "LastUsed", 150));
            root.Children.Add(Ui.Card(apiKeyGrid));

            var actions = new WrapPanel();
            actions.Children.Add(Ui.Button("复制 Key", delegate { CopySelectedApiKey(); }, false));
            actions.Children.Add(Ui.Button("编辑", delegate { EditSelectedApiKey(); }, false));
            actions.Children.Add(Ui.Button("启用/禁用", async delegate { await ToggleSelectedApiKeyAsync(); }, false));
            actions.Children.Add(Ui.Button("每日用量", async delegate { await ShowSelectedKeyUsageAsync(); }, false));
            actions.Children.Add(Ui.DangerButton("删除", async delegate { await DeleteSelectedApiKeyAsync(); }));
            apiKeyPageText = Ui.Text("第 1 页", 12, Theme.Muted, FontWeights.Normal);
            actions.Children.Add(Ui.Button("上一页", delegate { if (apiKeyPage > 1) { apiKeyPage--; RefreshApiKeys(); } }, false));
            actions.Children.Add(Ui.Button("下一页", delegate { if (apiKeyPage * 20 < apiKeyTotal) { apiKeyPage++; RefreshApiKeys(); } }, false));
            actions.Children.Add(apiKeyPageText);
            root.Children.Add(Ui.Card(actions));
            return root;
        }

        partial void RefreshApiKeys()
        {
            if (apiKeyGrid == null) return;
            var ignored = LoadApiKeysAsync();
        }

        private async Task LoadApiKeysAsync()
        {
            if (!RequireSession(false) || apiKeyGrid == null) return;
            try
            {
                var query = new Dictionary<string, string>
                {
                    { "page", apiKeyPage.ToString(CultureInfo.InvariantCulture) },
                    { "page_size", "20" },
                    { "search", apiKeySearch.Text.Trim() },
                    { "status", apiKeyStatus.SelectedIndex <= 0 ? string.Empty : Convert.ToString(apiKeyStatus.SelectedItem) },
                    { "sort_by", "created_at" },
                    { "sort_order", "desc" }
                };
                var data = await Api.GetAsync("/api/v1/keys" + Json.Query(query), false, true);
                var dataDict = Json.Object(data);
                apiKeyTotal = dataDict == null ? Json.Items(data).Count : (int)Json.Long(dataDict, "total", "total_count");
                apiKeyRows.Clear();
                foreach (var item in Json.Items(data))
                {
                    var row = ParseApiKey(Json.Object(item));
                    if (row != null) apiKeyRows.Add(row);
                }
                if (apiKeyTotal == 0) apiKeyTotal = apiKeyRows.Count;
                apiKeyPageText.Text = "第 " + apiKeyPage + " 页 · 共 " + apiKeyTotal;
            }
            catch (Exception exception) { Notify("读取 API Key 失败：" + exception.Message, true); }
        }

        private static ApiKeyRow ParseApiKey(IDictionary<string, object> item)
        {
            if (item == null) return null;
            var key = Json.String(item, "key", "api_key");
            var group = Json.Dict(item, "group");
            return new ApiKeyRow
            {
                Id = Json.Long(item, "id"),
                Name = Json.String(item, "name"),
                FullKey = key.IndexOf("***", StringComparison.Ordinal) >= 0 ? string.Empty : key,
                MaskedKey = SecretFilter.MaskKey(key),
                Group = group == null ? (string.IsNullOrEmpty(Json.String(item, "group_id")) ? "默认" : "#" + Json.String(item, "group_id")) : Json.String(group, "name"),
                Status = Json.String(item, "status"),
                Quota = Json.Decimal(item, "quota"),
                Used = Json.Decimal(item, "quota_used"),
                Expiry = Ui.DisplayDate(Json.String(item, "expires_at")),
                LastUsed = Ui.DisplayDate(Json.String(item, "last_used_at")),
                LastIp = Json.String(item, "last_used_ip"),
                Rate5h = Json.Int(item, "rate_limit_5h"),
                Rate1d = Json.Int(item, "rate_limit_1d"),
                Rate7d = Json.Int(item, "rate_limit_7d"),
                IpWhitelist = Json.JoinList(Json.Value(item, "ip_whitelist")),
                IpBlacklist = Json.JoinList(Json.Value(item, "ip_blacklist"))
            };
        }

        private void OpenCreateApiKey()
        {
            if (!RequireSession(false)) return;
            var dialog = new ApiKeyDialog(null) { Owner = this };
            if (dialog.ShowDialog() == true) CreateApiKey(dialog.Payload);
        }

        private async void CreateApiKey(IDictionary<string, object> payload)
        {
            try
            {
                var data = await Api.PostAsync("/api/v1/keys", payload, false, true);
                var created = ParseApiKey(Json.Object(data));
                await LoadApiKeysAsync();
                if (created != null && !string.IsNullOrEmpty(created.FullKey))
                {
                    CopyText(created.FullKey);
                    MessageBox.Show(this, "API Key 已创建并复制到剪贴板：\n\n" + created.FullKey + "\n\n请立即妥善保存。", "创建成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else Notify("API Key 已创建。", false);
            }
            catch (Exception exception) { Notify("创建 API Key 失败：" + exception.Message, true); }
        }

        private ApiKeyRow SelectedApiKey() { return apiKeyGrid == null ? null : apiKeyGrid.SelectedItem as ApiKeyRow; }

        private void CopySelectedApiKey()
        {
            var row = SelectedApiKey();
            if (row == null) { Notify("请先选择 API Key。", true); return; }
            if (string.IsNullOrEmpty(row.FullKey)) { Notify("后端只返回了脱敏 Key，无法复制明文。", true); return; }
            CopyText(row.FullKey);
            Notify("API Key 已复制。", false);
        }

        private void EditSelectedApiKey()
        {
            var row = SelectedApiKey();
            if (row == null) { Notify("请先选择 API Key。", true); return; }
            var dialog = new ApiKeyDialog(row) { Owner = this };
            if (dialog.ShowDialog() == true) UpdateApiKey(row.Id, dialog.Payload);
        }

        private async void UpdateApiKey(long id, IDictionary<string, object> payload)
        {
            try { await Api.PutAsync("/api/v1/keys/" + id, payload, false, true); await LoadApiKeysAsync(); Notify("API Key 已更新。", false); }
            catch (Exception exception) { Notify("更新失败：" + exception.Message, true); }
        }

        private async Task ToggleSelectedApiKeyAsync()
        {
            var row = SelectedApiKey();
            if (row == null) { Notify("请先选择 API Key。", true); return; }
            var status = row.Status == "active" ? "inactive" : "active";
            await Api.PutAsync("/api/v1/keys/" + row.Id, new Dictionary<string, object> { { "status", status } }, false, true);
            await LoadApiKeysAsync();
            Notify(status == "active" ? "API Key 已启用。" : "API Key 已禁用。", false);
        }

        private async Task DeleteSelectedApiKeyAsync()
        {
            var row = SelectedApiKey();
            if (row == null) { Notify("请先选择 API Key。", true); return; }
            if (MessageBox.Show(this, "确定删除 API Key“" + row.Name + "”吗？此操作不可恢复。", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { await Api.DeleteAsync("/api/v1/keys/" + row.Id, false, true); await LoadApiKeysAsync(); Notify("API Key 已删除。", false); }
            catch (Exception exception) { Notify("删除失败：" + exception.Message, true); }
        }

        private async Task ShowSelectedKeyUsageAsync()
        {
            var row = SelectedApiKey();
            if (row == null) { Notify("请先选择 API Key。", true); return; }
            try
            {
                var data = await Api.GetAsync("/api/v1/user/api-keys/" + row.Id + "/usage/daily", false, true);
                new TextPreviewDialog(row.Name + " · 每日用量", Json.Serialize(data)) { Owner = this }.ShowDialog();
            }
            catch (Exception exception) { Notify("读取每日用量失败：" + exception.Message, true); }
        }

        private UIElement BuildUsagePage()
        {
            var root = new StackPanel();
            usageModel = Ui.TextBox(string.Empty);
            usageModel.Width = 180;
            usageKeyId = Ui.TextBox(string.Empty);
            usageKeyId.Width = 110;
            root.Children.Add(Ui.PageHeader("使用记录", Ui.Actions(
                usageModel, usageKeyId,
                Ui.Button("查询", delegate { usagePage = 1; RefreshUsage(); }, true),
                Ui.Button("刷新", async delegate { await LoadUsageAsync(); }, false),
                Ui.Button("导出 CSV", delegate { ExportUsageCsv(); }, false))));
            usageModel.ToolTip = "模型名称";
            usageKeyId.ToolTip = "API Key ID";
            usageGrid = Ui.DataGrid();
            usageGrid.ItemsSource = usageRows;
            usageGrid.Columns.Add(Ui.Column("时间", "CreatedAt", 150));
            usageGrid.Columns.Add(Ui.Column("模型", "Model", 180));
            usageGrid.Columns.Add(Ui.Column("协议", "Protocol", 100));
            usageGrid.Columns.Add(Ui.Column("API Key", "ApiKey", 120));
            usageGrid.Columns.Add(Ui.Column("输入", "InputTokens", 85));
            usageGrid.Columns.Add(Ui.Column("输出", "OutputTokens", 85));
            usageGrid.Columns.Add(Ui.Column("费用", "Cost", 90));
            usageGrid.Columns.Add(Ui.Column("耗时 ms", "DurationMs", 90));
            usageGrid.Columns.Add(Ui.Column("状态", "Status", 90));
            root.Children.Add(Ui.Card(usageGrid));
            usagePageText = Ui.Text("第 1 页", 12, Theme.Muted, FontWeights.Normal);
            root.Children.Add(Ui.Card(Ui.Actions(
                Ui.Button("查看详情", delegate { ShowUsageDetail(); }, false),
                Ui.Button("上一页", delegate { if (usagePage > 1) { usagePage--; RefreshUsage(); } }, false),
                Ui.Button("下一页", delegate { if (usagePage * 20 < usageTotal) { usagePage++; RefreshUsage(); } }, false),
                usagePageText)));
            return root;
        }

        partial void RefreshUsage()
        {
            if (usageGrid == null) return;
            var ignored = LoadUsageAsync();
        }

        private async Task LoadUsageAsync()
        {
            if (!RequireSession(false) || usageGrid == null) return;
            try
            {
                var query = new Dictionary<string, string>
                {
                    { "page", usagePage.ToString(CultureInfo.InvariantCulture) }, { "page_size", "20" },
                    { "model", usageModel.Text.Trim() }, { "api_key_id", usageKeyId.Text.Trim() },
                    { "sort_by", "created_at" }, { "sort_order", "desc" }
                };
                var data = await Api.GetAsync("/api/v1/usage" + Json.Query(query), false, true);
                var dict = Json.Object(data);
                usageTotal = dict == null ? Json.Items(data).Count : (int)Json.Long(dict, "total", "total_count");
                usageRows.Clear();
                foreach (var item in Json.Items(data))
                {
                    var value = Json.Object(item);
                    if (value == null) continue;
                    var statusCode = Json.Int(value, "status_code", "response_status");
                    usageRows.Add(new UsageRow
                    {
                        Id = Json.Long(value, "id"), CreatedAt = Ui.DisplayDate(Json.String(value, "created_at")),
                        Model = Json.String(value, "model", "requested_model", "upstream_model"), Protocol = Json.String(value, "request_type", "protocol", "endpoint"),
                        ApiKey = SecretFilter.MaskKey(Json.String(value, "api_key", "api_key_name")), InputTokens = Json.Long(value, "input_tokens"),
                        OutputTokens = Json.Long(value, "output_tokens"), Cost = Json.Decimal(value, "actual_cost", "cost"),
                        DurationMs = Json.Long(value, "duration_ms", "latency_ms"), Status = statusCode == 0 ? Json.String(value, "status") : statusCode.ToString(CultureInfo.InvariantCulture),
                        Error = Json.String(value, "error", "error_message", "failure_reason")
                    });
                }
                if (usageTotal == 0) usageTotal = usageRows.Count;
                usagePageText.Text = "第 " + usagePage + " 页 · 共 " + usageTotal;
            }
            catch (Exception exception) { Notify("读取使用记录失败：" + exception.Message, true); }
        }

        private void ShowUsageDetail()
        {
            var row = usageGrid.SelectedItem as UsageRow;
            if (row == null) { Notify("请先选择一条记录。", true); return; }
            var text = "时间：" + row.CreatedAt + "\n模型：" + row.Model + "\n协议：" + row.Protocol + "\n输入 Token：" + row.InputTokens + "\n输出 Token：" + row.OutputTokens + "\n费用：" + row.Cost + "\n耗时：" + row.DurationMs + " ms\n状态：" + row.Status + "\n错误：" + row.Error;
            new TextPreviewDialog("请求详情", text) { Owner = this }.ShowDialog();
        }

        private void ExportUsageCsv()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "CSV 文件 (*.csv)|*.csv", FileName = "sub2api-usage-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv" };
            if (dialog.ShowDialog() != true) return;
            var builder = new StringBuilder("时间,模型,协议,输入Token,输出Token,费用,耗时,状态\r\n");
            foreach (var row in usageRows) builder.AppendLine(Csv(row.CreatedAt) + "," + Csv(row.Model) + "," + Csv(row.Protocol) + "," + row.InputTokens + "," + row.OutputTokens + "," + row.Cost.ToString(CultureInfo.InvariantCulture) + "," + row.DurationMs + "," + Csv(row.Status));
            File.WriteAllText(dialog.FileName, builder.ToString(), new UTF8Encoding(true));
            Notify("使用记录已导出。", false);
        }

        private static string Csv(string value) { return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\""; }

        private UIElement BuildModelsPage()
        {
            var root = new StackPanel();
            apiProtocol = Ui.ComboBox("OpenAI", "Anthropic", "Gemini");
            root.Children.Add(Ui.PageHeader("可用模型", Ui.Actions(apiProtocol, Ui.Button("生成示例", delegate { UpdateApiExample(); }, true), Ui.Button("刷新", async delegate { await LoadModelsAsync(); }, false))));
            availableGrid = Ui.DataGrid();
            availableGrid.ItemsSource = availableRows;
            availableGrid.Columns.Add(Ui.Column("名称", "Name", 180));
            availableGrid.Columns.Add(Ui.Column("类型", "Type", 120));
            availableGrid.Columns.Add(Ui.Column("倍率", "Rate", 90));
            availableGrid.Columns.Add(Ui.Column("状态", "Status", 100));
            availableGrid.Columns.Add(Ui.Column("模型", "Models", 0));
            root.Children.Add(Ui.Card(availableGrid));
            apiExample = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 170, Background = Theme.SurfaceAlt, Foreground = Theme.Text, BorderBrush = Theme.Border, Padding = new Thickness(12), FontFamily = new System.Windows.Media.FontFamily("Consolas") };
            var exampleStack = new StackPanel();
            exampleStack.Children.Add(Ui.Actions(Ui.Text("调用示例", 15, Theme.Text, FontWeights.Bold), Ui.Button("复制", delegate { CopyText(apiExample.Text); Notify("调用示例已复制。", false); }, false)));
            exampleStack.Children.Add(apiExample);
            root.Children.Add(Ui.Card(exampleStack));
            UpdateApiExample();
            return root;
        }

        partial void RefreshModels()
        {
            if (availableGrid == null) return;
            var ignored = LoadModelsAsync();
        }

        private async Task LoadModelsAsync()
        {
            if (!RequireSession(false) || availableGrid == null) return;
            try
            {
                var groupsTask = Api.GetAsync("/api/v1/groups/available", false, true);
                var channelsTask = Api.GetAsync("/api/v1/channels/available", false, true);
                await Task.WhenAll(groupsTask, channelsTask);
                availableRows.Clear();
                AddAvailableRows(groupsTask.Result, "分组");
                AddAvailableRows(channelsTask.Result, "渠道");
            }
            catch (Exception exception) { Notify("读取可用模型失败：" + exception.Message, true); }
        }

        private void AddAvailableRows(object data, string type)
        {
            foreach (var item in Json.Items(data))
            {
                var value = Json.Object(item);
                if (value == null) continue;
                availableRows.Add(new AvailableItemRow
                {
                    Name = Json.String(value, "name", "display_name", "platform"), Type = type,
                    Rate = Json.Decimal(value, "rate_multiplier", "rate").ToString("0.####", CultureInfo.InvariantCulture),
                    Status = string.IsNullOrEmpty(Json.String(value, "status")) ? "可用" : Json.String(value, "status"),
                    Models = Json.JoinList(Json.Value(value, "models", "available_models"))
                });
            }
        }

        private void UpdateApiExample()
        {
            if (apiExample == null || apiProtocol == null) return;
            var protocol = Convert.ToString(apiProtocol.SelectedItem);
            if (protocol == "Anthropic") apiExample.Text = "curl " + AppPaths.ApiBase + "/v1/messages ^\n  -H \"x-api-key: YOUR_API_KEY\" ^\n  -H \"anthropic-version: 2023-06-01\" ^\n  -H \"content-type: application/json\" ^\n  -d \"{\\\"model\\\":\\\"claude-sonnet-4-5\\\",\\\"max_tokens\\\":256,\\\"messages\\\":[{\\\"role\\\":\\\"user\\\",\\\"content\\\":\\\"你好\\\"}]}\"";
            else if (protocol == "Gemini") apiExample.Text = "curl \"" + AppPaths.ApiBase + "/v1beta/models/gemini-2.5-pro:generateContent?key=YOUR_API_KEY\" ^\n  -H \"content-type: application/json\" ^\n  -d \"{\\\"contents\\\":[{\\\"parts\\\":[{\\\"text\\\":\\\"你好\\\"}]}]}\"";
            else apiExample.Text = "curl " + AppPaths.ApiBase + "/v1/chat/completions ^\n  -H \"Authorization: Bearer YOUR_API_KEY\" ^\n  -H \"Content-Type: application/json\" ^\n  -d \"{\\\"model\\\":\\\"gpt-5.6-luna\\\",\\\"messages\\\":[{\\\"role\\\":\\\"user\\\",\\\"content\\\":\\\"你好\\\"}]}\"";
        }

        private UIElement BuildAccountPage()
        {
            var root = new StackPanel();
            root.Children.Add(Ui.PageHeader("账户与安全", Ui.Actions(Ui.Button("刷新", async delegate { await LoadAccountAsync(); }, false), Ui.Button("退出登录", async delegate { await LogoutAsync(); }, false))));
            var profile = new Grid();
            profile.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            profile.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            profileEmail = Ui.Text("—", 18, Theme.Text, FontWeights.Bold);
            profileName = Ui.Text("—", 13, Theme.Muted, FontWeights.Normal);
            profileRole = Ui.Text("—", 13, Theme.Highlight, FontWeights.SemiBold);
            var left = new StackPanel();
            left.Children.Add(Ui.Text("账户", 12, Theme.Muted, FontWeights.SemiBold)); left.Children.Add(profileEmail); left.Children.Add(profileName); left.Children.Add(profileRole);
            profile.Children.Add(Ui.Card(left));
            profileTotp = Ui.Text("—", 18, Theme.Text, FontWeights.Bold);
            profileQuota = Ui.Text("—", 13, Theme.Muted, FontWeights.Normal);
            var right = new StackPanel();
            right.Children.Add(Ui.Text("安全与配额", 12, Theme.Muted, FontWeights.SemiBold)); right.Children.Add(profileTotp); right.Children.Add(profileQuota);
            var rightCard = Ui.Card(right); rightCard.Margin = new Thickness(12, 0, 0, 14); Grid.SetColumn(rightCard, 1); profile.Children.Add(rightCard);
            root.Children.Add(profile);

            currentPassword = Ui.PasswordBox();
            newPassword = Ui.PasswordBox();
            var change = new StackPanel { MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left };
            change.Children.Add(Ui.Text("修改密码", 15, Theme.Text, FontWeights.Bold));
            change.Children.Add(Ui.Field("当前密码", currentPassword));
            change.Children.Add(Ui.Field("新密码", newPassword));
            change.Children.Add(Ui.Actions(Ui.Button("更新密码", async delegate { await ChangePasswordAsync(); }, true), Ui.Button("管理 TOTP", delegate { OpenUrl(AppPaths.ApiBase + "/user/profile"); }, false), Ui.Button("清除桌面登录信息", delegate { ClearSavedLogin(); }, false)));
            root.Children.Add(Ui.Card(change));
            return root;
        }

        partial void RefreshAccount()
        {
            if (profileEmail == null) return;
            var ignored = LoadAccountAsync();
        }

        private async Task LoadAccountAsync()
        {
            if (!RequireSession(false) || profileEmail == null) return;
            try
            {
                var profileTask = Api.GetAsync("/api/v1/user/profile", false, true);
                var totpTask = Api.GetAsync("/api/v1/user/totp/status", false, true);
                var quotaTask = Api.GetAsync("/api/v1/user/platform-quotas", false, true);
                await Task.WhenAll(profileTask, totpTask, quotaTask);
                var profile = Json.Object(profileTask.Result);
                var totp = Json.Object(totpTask.Result);
                profileEmail.Text = Json.String(profile, "email");
                profileName.Text = string.IsNullOrEmpty(Json.String(profile, "username")) ? "未设置用户名" : Json.String(profile, "username");
                profileRole.Text = Session.IsAdmin ? "管理员" : "普通用户";
                profileTotp.Text = Json.Bool(totp, "enabled", "totp_enabled") ? "TOTP 已启用" : "TOTP 未启用";
                profileTotp.Foreground = Json.Bool(totp, "enabled", "totp_enabled") ? Theme.Success : Theme.Warning;
                profileQuota.Text = "平台配额：" + Json.Items(quotaTask.Result).Count + " 项";
            }
            catch (Exception exception) { Notify("读取账户信息失败：" + exception.Message, true); }
        }

        private async Task ChangePasswordAsync()
        {
            if (string.IsNullOrEmpty(currentPassword.Password) || string.IsNullOrEmpty(newPassword.Password)) { Notify("请输入当前密码和新密码。", true); return; }
            try
            {
                await Api.PutAsync("/api/v1/user/password", new Dictionary<string, object> { { "old_password", currentPassword.Password }, { "new_password", newPassword.Password } }, false, true);
                currentPassword.Password = string.Empty;
                newPassword.Password = string.Empty;
                Settings.RememberPassword = false;
                Settings.AutoLogin = false;
                SettingsStore.Save(Settings);
                Vault.Clear();
                Notify("密码已更新，已清除保存的登录信息。", false);
            }
            catch (Exception exception) { Notify("修改密码失败：" + exception.Message, true); }
        }
    }
}
