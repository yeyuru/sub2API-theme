using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Sub2ApiDesktop
{
    internal sealed partial class MainWindow
    {
        private TextBlock adminUsersMetric;
        private TextBlock adminKeysMetric;
        private TextBlock adminAccountsMetric;
        private TextBlock adminRequestsMetric;
        private TextBlock adminRpmMetric;
        private TextBlock adminErrorMetric;

        private readonly ObservableCollection<UpstreamRow> upstreamRows = new ObservableCollection<UpstreamRow>();
        private DataGrid upstreamGrid;
        private TextBox upstreamSearch;
        private ComboBox upstreamPlatform;
        private ComboBox upstreamStatus;

        private readonly ObservableCollection<RouteCandidateRow> routeRows = new ObservableCollection<RouteCandidateRow>();
        private DataGrid routeGrid;
        private TextBox routeModel;
        private ComboBox routeProtocol;
        private CheckBox routeLuna;
        private TextBlock routeResult;

        private readonly ObservableCollection<AdminUserRow> adminUserRows = new ObservableCollection<AdminUserRow>();
        private DataGrid usersGrid;
        private TextBox usersSearch;
        private ComboBox usersStatus;
        private int usersPage = 1;
        private int usersTotal;
        private TextBlock usersPageText;

        private readonly ObservableCollection<AvailableItemRow> opsRows = new ObservableCollection<AvailableItemRow>();
        private DataGrid opsGrid;
        private TextBlock opsThroughput;
        private TextBlock opsLatency;
        private TextBlock opsAvailability;
        private TextBlock opsErrors;
        private ComboBox opsRange;
        private CheckBox opsPause;

        private TextBlock configExportStatus;

        private UIElement BuildAdminDashboardPage()
        {
            var root = new StackPanel();
            root.Children.Add(Ui.PageHeader("管理概览", Ui.Button("刷新", async delegate { await LoadAdminDashboardAsync(); }, false)));
            var metrics = new UniformGrid { Columns = 3, Rows = 2 };
            adminUsersMetric = Metric(metrics, "用户", "—", Theme.Highlight);
            adminKeysMetric = Metric(metrics, "API Key", "—", Theme.Success);
            adminAccountsMetric = Metric(metrics, "上游账号", "—", Theme.Gold);
            adminRequestsMetric = Metric(metrics, "今日请求", "—", Theme.Highlight);
            adminRpmMetric = Metric(metrics, "实时 RPM", "—", Theme.Success);
            adminErrorMetric = Metric(metrics, "错误率", "—", Theme.Danger);
            root.Children.Add(metrics);
            var shortcuts = new WrapPanel();
            shortcuts.Children.Add(Ui.Button("添加上游", delegate { Navigate("upstreams"); OpenCreateUpstream(); }, true));
            shortcuts.Children.Add(Ui.Button("路由预览", delegate { Navigate("routes"); }, false));
            shortcuts.Children.Add(Ui.Button("用户管理", delegate { Navigate("users"); }, false));
            shortcuts.Children.Add(Ui.Button("运维监控", delegate { Navigate("ops"); }, false));
            shortcuts.Children.Add(Ui.Button("Web 完整后台", delegate { OpenUrl(AppPaths.ApiBase + "/admin/dashboard"); }, false));
            root.Children.Add(Ui.Card(shortcuts));
            return root;
        }

        partial void RefreshAdminDashboard()
        {
            if (adminUsersMetric == null) return;
            var ignored = LoadAdminDashboardAsync();
        }

        private async Task LoadAdminDashboardAsync()
        {
            if (!RequireSession(true) || adminUsersMetric == null) return;
            try
            {
                var statsTask = Api.GetAsync("/api/v1/admin/dashboard/stats", true, false);
                var realtimeTask = Api.GetAsync("/api/v1/admin/dashboard/realtime", true, false);
                await Task.WhenAll(statsTask, realtimeTask);
                var stats = Json.Object(statsTask.Result);
                var realtime = Json.Object(realtimeTask.Result);
                adminUsersMetric.Text = Json.Long(stats, "total_users", "users").ToString("N0", CultureInfo.InvariantCulture);
                adminKeysMetric.Text = Json.Long(stats, "total_api_keys", "api_keys").ToString("N0", CultureInfo.InvariantCulture);
                adminAccountsMetric.Text = Json.Long(stats, "total_accounts", "accounts").ToString("N0", CultureInfo.InvariantCulture);
                adminRequestsMetric.Text = Json.Long(stats, "today_requests", "total_requests", "requests").ToString("N0", CultureInfo.InvariantCulture);
                adminRpmMetric.Text = Json.Decimal(realtime, "requests_per_minute", "rpm").ToString("0.0", CultureInfo.InvariantCulture);
                adminErrorMetric.Text = Json.Decimal(realtime, "error_rate").ToString("0.00", CultureInfo.InvariantCulture) + "%";
            }
            catch (Exception exception) { Notify("读取管理概览失败：" + exception.Message, true); }
        }

        private UIElement BuildUpstreamsPage()
        {
            var root = new StackPanel();
            upstreamSearch = Ui.TextBox(string.Empty); upstreamSearch.Width = 175;
            upstreamPlatform = Ui.ComboBox("全部平台", "openai", "anthropic", "gemini", "grok");
            upstreamStatus = Ui.ComboBox("全部状态", "active", "inactive", "error");
            root.Children.Add(Ui.PageHeader("上游账号", Ui.Actions(
                upstreamSearch, upstreamPlatform, upstreamStatus,
                Ui.Button("查询", delegate { RefreshUpstreams(); }, false),
                Ui.Button("添加", delegate { OpenCreateUpstream(); }, true),
                Ui.Button("刷新", async delegate { await LoadUpstreamsAsync(); }, false))));
            upstreamGrid = Ui.DataGrid();
            upstreamGrid.ItemsSource = upstreamRows;
            upstreamGrid.Columns.Add(Ui.Column("名称", "Name", 155));
            upstreamGrid.Columns.Add(Ui.Column("平台", "Platform", 90));
            upstreamGrid.Columns.Add(Ui.Column("Base URL", "BaseUrl", 210));
            upstreamGrid.Columns.Add(Ui.Column("价格", "Price", 75));
            upstreamGrid.Columns.Add(Ui.Column("来源", "PriceSource", 70));
            upstreamGrid.Columns.Add(Ui.Column("Luna", "Luna", 70));
            upstreamGrid.Columns.Add(Ui.Column("优先级", "Priority", 70));
            upstreamGrid.Columns.Add(Ui.Column("权重", "Weight", 70));
            upstreamGrid.Columns.Add(Ui.Column("健康", "Health", 85));
            upstreamGrid.Columns.Add(Ui.Column("状态", "Status", 80));
            root.Children.Add(Ui.Card(upstreamGrid));
            var actions = new WrapPanel();
            actions.Children.Add(Ui.Button("编辑", delegate { EditSelectedUpstream(); }, false));
            actions.Children.Add(Ui.Button("测试连接", async delegate { await TestSelectedUpstreamAsync(); }, true));
            actions.Children.Add(Ui.Button("同步模型", async delegate { await SyncSelectedUpstreamAsync(); }, false));
            actions.Children.Add(Ui.Button("启用/禁用", async delegate { await ToggleSelectedUpstreamAsync(); }, false));
            actions.Children.Add(Ui.Button("复制账号", async delegate { await DuplicateSelectedUpstreamAsync(); }, false));
            actions.Children.Add(Ui.DangerButton("删除", async delegate { await DeleteSelectedUpstreamAsync(); }));
            root.Children.Add(Ui.Card(actions));
            return root;
        }

        partial void RefreshUpstreams()
        {
            if (upstreamGrid == null) return;
            var ignored = LoadUpstreamsAsync();
        }

        private async Task LoadUpstreamsAsync()
        {
            if (!RequireSession(true) || upstreamGrid == null) return;
            try
            {
                var query = new Dictionary<string, string>
                {
                    { "page", "1" }, { "page_size", "500" }, { "search", upstreamSearch.Text.Trim() },
                    { "platform", upstreamPlatform.SelectedIndex <= 0 ? string.Empty : Convert.ToString(upstreamPlatform.SelectedItem) },
                    { "status", upstreamStatus.SelectedIndex <= 0 ? string.Empty : Convert.ToString(upstreamStatus.SelectedItem) },
                    { "sort_by", "rate_multiplier" }, { "sort_order", "asc" }
                };
                var data = await Api.GetAsync("/api/v1/admin/accounts" + Json.Query(query), true, false);
                upstreamRows.Clear();
                foreach (var item in Json.Items(data))
                {
                    var row = ParseUpstream(Json.Object(item));
                    if (row != null) upstreamRows.Add(row);
                }
                Notify("已读取 " + upstreamRows.Count + " 个上游账号。", false);
            }
            catch (Exception exception) { Notify("读取上游失败：" + exception.Message, true); }
        }

        private static UpstreamRow ParseUpstream(IDictionary<string, object> item)
        {
            if (item == null) return null;
            var credentials = Json.Dict(item, "credentials");
            var extra = Json.Dict(item, "extra");
            var profile = Json.Dict(item, "routing_profile");
            var type = Json.String(item, "type");
            var baseUrl = Json.String(profile, "base_url");
            if (string.IsNullOrEmpty(baseUrl)) baseUrl = Json.String(credentials, "base_url");
            var price = Json.Decimal(profile, "price_multiplier", "normalized_price");
            if (price == 0 && Json.Value(item, "rate_multiplier") != null) price = Json.Decimal(item, "rate_multiplier");
            var weight = Json.Decimal(profile, "weight", "routing_weight");
            if (weight == 0) weight = Json.Decimal(extra, "routing_weight");
            if (weight == 0) weight = Json.Decimal(credentials, "routing_weight");
            if (weight == 0) weight = 1;
            var lunaRaw = Json.Value(profile, "luna_models");
            if (lunaRaw == null) lunaRaw = Json.Value(extra, "luna_models");
            var error = Json.String(item, "error_message", "last_error");
            var healthy = Json.Bool(profile, "healthy") || string.IsNullOrEmpty(error);
            return new UpstreamRow
            {
                Id = Json.Long(item, "id"), Name = Json.String(item, "name"), Platform = Json.String(item, "platform"), Type = type,
                BaseUrl = string.IsNullOrEmpty(baseUrl) ? "已配置" : baseUrl, Status = Json.String(item, "status"), Price = price,
                PriceSource = string.IsNullOrEmpty(Json.String(profile, "price_source")) ? (string.IsNullOrEmpty(Json.String(extra, "rate_source")) ? "手动" : Json.String(extra, "rate_source")) : Json.String(profile, "price_source"),
                Luna = Json.JoinList(lunaRaw).Length > 0 || Json.Bool(profile, "luna_supported") ? "支持" : "不支持",
                Priority = Json.Int(item, "priority"), Weight = weight, Health = healthy ? "正常" : "异常", LastError = error, Source = item
            };
        }

        private UpstreamRow SelectedUpstream() { return upstreamGrid == null ? null : upstreamGrid.SelectedItem as UpstreamRow; }

        private void OpenCreateUpstream()
        {
            if (!RequireSession(true)) return;
            var dialog = new UpstreamDialog(null) { Owner = this };
            if (dialog.ShowDialog() == true) CreateUpstream(dialog.Payload);
        }

        private async void CreateUpstream(IDictionary<string, object> payload)
        {
            try { await Api.PostAsync("/api/v1/admin/accounts", payload, true, false); await LoadUpstreamsAsync(); Notify("上游已添加。", false); }
            catch (Exception exception) { Notify("添加上游失败：" + exception.Message, true); }
        }

        private void EditSelectedUpstream()
        {
            var row = SelectedUpstream();
            if (row == null) { Notify("请先选择上游。", true); return; }
            var dialog = new UpstreamDialog(row) { Owner = this };
            if (dialog.ShowDialog() == true) UpdateUpstream(row.Id, dialog.Payload);
        }

        private async void UpdateUpstream(long id, IDictionary<string, object> payload)
        {
            try { await Api.PutAsync("/api/v1/admin/accounts/" + id, payload, true, false); await LoadUpstreamsAsync(); Notify("上游已更新，路由将使用新配置。", false); }
            catch (Exception exception) { Notify("更新上游失败：" + exception.Message, true); }
        }

        private async Task TestSelectedUpstreamAsync()
        {
            var row = SelectedUpstream();
            if (row == null) { Notify("请先选择上游。", true); return; }
            try
            {
                var result = Json.Object(await Api.PostAsync("/api/v1/admin/accounts/" + row.Id + "/test", null, true, false));
                var ok = Json.Bool(result, "success");
                Notify((ok ? "连接正常" : "连接失败") + " · " + Json.String(result, "message") + (Json.Long(result, "latency_ms") > 0 ? " · " + Json.Long(result, "latency_ms") + "ms" : string.Empty), !ok);
                await LoadUpstreamsAsync();
            }
            catch (Exception exception) { Notify("连通性测试失败：" + exception.Message, true); }
        }

        private async Task SyncSelectedUpstreamAsync()
        {
            var row = SelectedUpstream();
            if (row == null) { Notify("请先选择上游。", true); return; }
            try
            {
                var result = await Api.PostAsync("/api/v1/admin/accounts/" + row.Id + "/sync-models", null, true, false);
                new TextPreviewDialog("模型同步结果", Json.Serialize(result)) { Owner = this }.ShowDialog();
                Notify("模型同步完成。", false);
            }
            catch (Exception exception) { Notify("模型同步失败：" + exception.Message, true); }
        }

        private async Task ToggleSelectedUpstreamAsync()
        {
            var row = SelectedUpstream();
            if (row == null) { Notify("请先选择上游。", true); return; }
            var status = row.Status == "active" ? "inactive" : "active";
            await Api.PutAsync("/api/v1/admin/accounts/" + row.Id, new Dictionary<string, object> { { "status", status } }, true, false);
            await LoadUpstreamsAsync();
            Notify(status == "active" ? "上游已启用。" : "上游已禁用。", false);
        }

        private async Task DuplicateSelectedUpstreamAsync()
        {
            var row = SelectedUpstream();
            if (row == null) { Notify("请先选择上游。", true); return; }
            try { await Api.PostAsync("/api/v1/admin/accounts/" + row.Id + "/duplicate", null, true, false); await LoadUpstreamsAsync(); Notify("上游已复制。", false); }
            catch (Exception exception) { Notify("复制失败：" + exception.Message, true); }
        }

        private async Task DeleteSelectedUpstreamAsync()
        {
            var row = SelectedUpstream();
            if (row == null) { Notify("请先选择上游。", true); return; }
            if (MessageBox.Show(this, "确定删除上游“" + row.Name + "”吗？关联路由可能失效。", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { await Api.DeleteAsync("/api/v1/admin/accounts/" + row.Id, true, false); await LoadUpstreamsAsync(); Notify("上游已删除。", false); }
            catch (Exception exception) { Notify("删除失败：" + exception.Message, true); }
        }

        private UIElement BuildRoutesPage()
        {
            var root = new StackPanel();
            routeModel = Ui.TextBox("gpt-5.6-luna"); routeModel.Width = 210;
            routeProtocol = Ui.ComboBox("openai", "anthropic", "gemini");
            routeLuna = new CheckBox { Content = "要求 Luna", IsChecked = true, Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0) };
            root.Children.Add(Ui.PageHeader("价格与路由", Ui.Actions(routeModel, routeProtocol, routeLuna, Ui.Button("预览", async delegate { await PreviewRouteAsync(); }, true), Ui.Button("刷新上游", async delegate { await LoadUpstreamsForRoutesAsync(); }, false))));
            routeResult = Ui.Text("输入模型后点击预览。", 13, Theme.Muted, FontWeights.Normal);
            routeResult.Margin = new Thickness(0, 0, 0, 12);
            root.Children.Add(routeResult);
            routeGrid = Ui.DataGrid();
            routeGrid.ItemsSource = routeRows;
            routeGrid.Columns.Add(Ui.Column("顺序", "Rank", 60));
            routeGrid.Columns.Add(Ui.Column("上游", "Name", 170));
            routeGrid.Columns.Add(Ui.Column("平台", "Platform", 85));
            routeGrid.Columns.Add(Ui.Column("价格", "Price", 80));
            routeGrid.Columns.Add(Ui.Column("优先级", "Priority", 70));
            routeGrid.Columns.Add(Ui.Column("权重", "Weight", 70));
            routeGrid.Columns.Add(Ui.Column("Luna", "Luna", 75));
            routeGrid.Columns.Add(Ui.Column("健康", "Health", 75));
            routeGrid.Columns.Add(Ui.Column("结果", "Result", 90));
            routeGrid.Columns.Add(Ui.Column("原因", "Reason", 0));
            root.Children.Add(Ui.Card(routeGrid));
            root.Children.Add(Ui.Card(Ui.Actions(
                Ui.Button("Web 模型映射", delegate { OpenUrl(AppPaths.ApiBase + "/admin/groups"); }, false),
                Ui.Button("Web 价格设置", delegate { OpenUrl(AppPaths.ApiBase + "/admin/settings"); }, false),
                Ui.Button("上游管理", delegate { Navigate("upstreams"); }, false))));
            return root;
        }

        partial void RefreshRoutes()
        {
            if (routeGrid == null) return;
            var ignored = LoadUpstreamsForRoutesAsync();
        }

        private async Task LoadUpstreamsForRoutesAsync()
        {
            if (upstreamRows.Count == 0)
            {
                try
                {
                    var data = await Api.GetAsync("/api/v1/admin/accounts?page=1&page_size=500&sort_by=rate_multiplier&sort_order=asc", true, false);
                    upstreamRows.Clear();
                    foreach (var item in Json.Items(data)) { var row = ParseUpstream(Json.Object(item)); if (row != null) upstreamRows.Add(row); }
                }
                catch (Exception exception) { Notify("读取路由候选失败：" + exception.Message, true); }
            }
        }

        private async Task PreviewRouteAsync()
        {
            if (!RequireSession(true)) return;
            if (string.IsNullOrWhiteSpace(routeModel.Text)) { Notify("请输入公共模型名。", true); return; }
            var useLocalPreview = false;
            try
            {
                var payload = new Dictionary<string, object>
                {
                    { "public_model", routeModel.Text.Trim() }, { "client_protocol", Convert.ToString(routeProtocol.SelectedItem) }, { "requires_luna", routeLuna.IsChecked == true }
                };
                var data = await Api.PostAsync("/api/v1/admin/routes/price-preview", payload, true, false);
                RenderRoutePreview(data, false);
            }
            catch (ApiCallException exception)
            {
                if (exception.StatusCode == 404)
                {
                    useLocalPreview = true;
                    Notify("当前后端尚未加载路由预览接口，暂时显示配置排序。", true);
                }
                else Notify("路由预览失败：" + exception.Message, true);
            }
            catch (Exception exception) { Notify("路由预览失败：" + exception.Message, true); }
            if (useLocalPreview)
            {
                await LoadUpstreamsForRoutesAsync();
                RenderLocalRoutePreview();
            }
        }

        private void RenderRoutePreview(object data, bool local)
        {
            routeRows.Clear();
            var root = Json.Object(data);
            var candidates = root == null ? Json.Items(data) : Json.List(Json.Value(root, "candidates"));
            var index = 0;
            foreach (var item in candidates)
            {
                index++;
                var value = Json.Object(item);
                if (value == null) continue;
                routeRows.Add(new RouteCandidateRow
                {
                    Rank = Json.Int(value, "rank") == 0 ? index : Json.Int(value, "rank"), Name = Json.String(value, "name", "account_name"), Platform = Json.String(value, "platform"),
                    Price = Json.Decimal(value, "normalized_price", "price", "rate_multiplier"), Priority = Json.Int(value, "priority"), Weight = Json.Decimal(value, "weight"),
                    Luna = Json.Bool(value, "luna_supported", "supports_luna") ? "支持" : "不支持", Health = Json.Bool(value, "healthy", "is_healthy") ? "正常" : "异常",
                    Result = Json.Bool(value, "selected") ? "已选择" : (Json.Bool(value, "eligible") ? "候选" : "已排除"), Reason = Json.String(value, "reason", "exclusion_reason")
                });
            }
            routeResult.Text = routeRows.Count == 0 ? "没有可用候选。" : "选中：" + (root == null ? routeRows[0].Name : Json.String(root, "selected_account_name", "selected_name")) + " · 候选 " + routeRows.Count;
            routeResult.Foreground = routeRows.Count == 0 ? Theme.Warning : Theme.Success;
        }

        private void RenderLocalRoutePreview()
        {
            routeRows.Clear();
            var requireLuna = routeLuna.IsChecked == true;
            var ordered = new List<UpstreamRow>(upstreamRows);
            ordered.Sort(delegate(UpstreamRow a, UpstreamRow b)
            {
                var price = a.Price.CompareTo(b.Price); if (price != 0) return price;
                var priority = a.Priority.CompareTo(b.Priority); if (priority != 0) return priority;
                return a.Name.CompareTo(b.Name);
            });
            var rank = 0;
            var selected = false;
            foreach (var item in ordered)
            {
                rank++;
                var reason = string.Empty;
                if (item.Status != "active") reason = "账号未启用";
                else if (requireLuna && item.Luna != "支持") reason = "不支持 Luna";
                else if (item.Health != "正常") reason = "健康状态异常";
                var eligible = string.IsNullOrEmpty(reason);
                var chosen = eligible && !selected;
                if (chosen) selected = true;
                routeRows.Add(new RouteCandidateRow { Rank = rank, Name = item.Name, Platform = item.Platform, Price = item.Price, Priority = item.Priority, Weight = item.Weight, Luna = item.Luna, Health = item.Health, Result = chosen ? "配置首选" : (eligible ? "配置候选" : "已排除"), Reason = reason });
            }
            routeResult.Text = selected ? "配置排序首选：" + FindSelectedRouteName() : "没有符合条件的配置候选。";
            routeResult.Foreground = selected ? Theme.Warning : Theme.Danger;
        }

        private string FindSelectedRouteName()
        {
            foreach (var row in routeRows) if (row.Result == "配置首选") return row.Name;
            return "—";
        }

        private UIElement BuildUsersPage()
        {
            var root = new StackPanel();
            usersSearch = Ui.TextBox(string.Empty); usersSearch.Width = 190;
            usersStatus = Ui.ComboBox("全部状态", "active", "disabled");
            root.Children.Add(Ui.PageHeader("用户管理", Ui.Actions(usersSearch, usersStatus,
                Ui.Button("查询", delegate { usersPage = 1; RefreshUsers(); }, false), Ui.Button("创建", delegate { OpenCreateUser(); }, true), Ui.Button("刷新", async delegate { await LoadUsersAsync(); }, false))));
            usersGrid = Ui.DataGrid(); usersGrid.ItemsSource = adminUserRows;
            usersGrid.Columns.Add(Ui.Column("邮箱", "Email", 200)); usersGrid.Columns.Add(Ui.Column("用户名", "Username", 130)); usersGrid.Columns.Add(Ui.Column("角色", "Role", 80));
            usersGrid.Columns.Add(Ui.Column("状态", "Status", 85)); usersGrid.Columns.Add(Ui.Column("余额", "Balance", 90)); usersGrid.Columns.Add(Ui.Column("并发", "Concurrency", 70));
            usersGrid.Columns.Add(Ui.Column("分组", "Group", 120)); usersGrid.Columns.Add(Ui.Column("最近使用", "LastUsed", 145)); usersGrid.Columns.Add(Ui.Column("创建时间", "CreatedAt", 145));
            root.Children.Add(Ui.Card(usersGrid));
            usersPageText = Ui.Text("第 1 页", 12, Theme.Muted, FontWeights.Normal);
            root.Children.Add(Ui.Card(Ui.Actions(
                Ui.Button("编辑", delegate { EditSelectedUser(); }, false), Ui.Button("启用/禁用", async delegate { await ToggleSelectedUserAsync(); }, false),
                Ui.Button("查看 API Key", async delegate { await ShowSelectedUserKeysAsync(); }, false),
                Ui.Button("上一页", delegate { if (usersPage > 1) { usersPage--; RefreshUsers(); } }, false),
                Ui.Button("下一页", delegate { if (usersPage * 20 < usersTotal) { usersPage++; RefreshUsers(); } }, false), usersPageText)));
            return root;
        }

        partial void RefreshUsers()
        {
            if (usersGrid == null) return;
            var ignored = LoadUsersAsync();
        }

        private async Task LoadUsersAsync()
        {
            if (!RequireSession(true) || usersGrid == null) return;
            try
            {
                var query = new Dictionary<string, string> { { "page", usersPage.ToString(CultureInfo.InvariantCulture) }, { "page_size", "20" }, { "search", usersSearch.Text.Trim() }, { "status", usersStatus.SelectedIndex <= 0 ? string.Empty : Convert.ToString(usersStatus.SelectedItem) } };
                var data = await Api.GetAsync("/api/v1/admin/users" + Json.Query(query), true, false);
                var dict = Json.Object(data); usersTotal = dict == null ? Json.Items(data).Count : (int)Json.Long(dict, "total", "total_count");
                adminUserRows.Clear();
                foreach (var item in Json.Items(data))
                {
                    var value = Json.Object(item); if (value == null) continue;
                    var group = Json.Dict(value, "group");
                    adminUserRows.Add(new AdminUserRow
                    {
                        Id = Json.Long(value, "id"), Email = Json.String(value, "email"), Username = Json.String(value, "username"), Role = Json.String(value, "role"), Status = Json.String(value, "status"),
                        Balance = Json.Decimal(value, "balance"), Concurrency = Json.Int(value, "concurrency", "current_concurrency"), Group = group == null ? Json.String(value, "group_name") : Json.String(group, "name"),
                        LastUsed = Ui.DisplayDate(Json.String(value, "last_used_at")), CreatedAt = Ui.DisplayDate(Json.String(value, "created_at")), Source = value
                    });
                }
                if (usersTotal == 0) usersTotal = adminUserRows.Count;
                usersPageText.Text = "第 " + usersPage + " 页 · 共 " + usersTotal;
            }
            catch (Exception exception) { Notify("读取用户失败：" + exception.Message, true); }
        }

        private AdminUserRow SelectedUser() { return usersGrid == null ? null : usersGrid.SelectedItem as AdminUserRow; }
        private void OpenCreateUser() { if (!RequireSession(true)) return; var dialog = new UserDialog(null) { Owner = this }; if (dialog.ShowDialog() == true) SaveUser(0, dialog.Payload); }
        private void EditSelectedUser() { var row = SelectedUser(); if (row == null) { Notify("请先选择用户。", true); return; } var dialog = new UserDialog(row) { Owner = this }; if (dialog.ShowDialog() == true) SaveUser(row.Id, dialog.Payload); }
        private async void SaveUser(long id, IDictionary<string, object> payload)
        {
            try
            {
                if (id == 0) await Api.PostAsync("/api/v1/admin/users", payload, true, false); else await Api.PutAsync("/api/v1/admin/users/" + id, payload, true, false);
                await LoadUsersAsync(); Notify(id == 0 ? "用户已创建。" : "用户已更新。", false);
            }
            catch (Exception exception) { Notify("保存用户失败：" + exception.Message, true); }
        }

        private async Task ToggleSelectedUserAsync()
        {
            var row = SelectedUser(); if (row == null) { Notify("请先选择用户。", true); return; }
            if (row.Role == "admin" && row.Email == Session.Email) { Notify("不能在桌面端禁用当前管理员。", true); return; }
            var status = row.Status == "active" ? "disabled" : "active";
            await Api.PutAsync("/api/v1/admin/users/" + row.Id, new Dictionary<string, object> { { "status", status } }, true, false);
            await LoadUsersAsync(); Notify(status == "active" ? "用户已启用。" : "用户已禁用。", false);
        }

        private async Task ShowSelectedUserKeysAsync()
        {
            var row = SelectedUser(); if (row == null) { Notify("请先选择用户。", true); return; }
            try { var data = await Api.GetAsync("/api/v1/admin/users/" + row.Id + "/api-keys", true, false); new TextPreviewDialog(row.Email + " · API Key", Json.Serialize(data)) { Owner = this }.ShowDialog(); }
            catch (Exception exception) { Notify("读取用户 API Key 失败：" + exception.Message, true); }
        }

        private UIElement BuildOpsPage()
        {
            var root = new StackPanel();
            opsRange = Ui.ComboBox("1h", "6h", "24h", "7d");
            opsPause = new CheckBox { Content = "暂停", Foreground = Theme.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            root.Children.Add(Ui.PageHeader("运维监控", Ui.Actions(opsRange, opsPause, Ui.Button("刷新", async delegate { await LoadOpsAsync(); }, true), Ui.Button("Web 运维页", delegate { OpenUrl(AppPaths.ApiBase + "/admin/ops"); }, false))));
            var metrics = new UniformGrid { Columns = 4, Rows = 1 };
            opsThroughput = Metric(metrics, "吞吐", "—", Theme.Highlight); opsLatency = Metric(metrics, "P95 延迟", "—", Theme.Gold); opsAvailability = Metric(metrics, "可用率", "—", Theme.Success); opsErrors = Metric(metrics, "错误", "—", Theme.Danger);
            root.Children.Add(metrics);
            opsGrid = Ui.DataGrid(); opsGrid.ItemsSource = opsRows;
            opsGrid.Columns.Add(Ui.Column("事件", "Name", 210)); opsGrid.Columns.Add(Ui.Column("类型", "Type", 110)); opsGrid.Columns.Add(Ui.Column("数量/比例", "Rate", 100)); opsGrid.Columns.Add(Ui.Column("状态", "Status", 100)); opsGrid.Columns.Add(Ui.Column("详情", "Models", 0));
            root.Children.Add(Ui.Card(opsGrid));
            return root;
        }

        partial void RefreshOps()
        {
            if (opsGrid == null || (opsPause != null && opsPause.IsChecked == true)) return;
            var ignored = LoadOpsAsync();
        }

        private async Task LoadOpsAsync()
        {
            if (!RequireSession(true) || opsGrid == null || opsPause.IsChecked == true) return;
            try
            {
                var range = Convert.ToString(opsRange.SelectedItem);
                var overview = Json.Object(await Api.GetAsync("/api/v1/admin/ops/dashboard/overview?time_range=" + Uri.EscapeDataString(range), true, false));
                opsThroughput.Text = Json.Decimal(overview, "requests_per_minute", "rpm", "throughput").ToString("0.0", CultureInfo.InvariantCulture);
                opsLatency.Text = Json.Decimal(overview, "p95_latency_ms", "latency_p95", "average_latency_ms").ToString("0", CultureInfo.InvariantCulture) + " ms";
                opsAvailability.Text = Json.Decimal(overview, "availability", "success_rate").ToString("0.00", CultureInfo.InvariantCulture) + "%";
                opsErrors.Text = Json.Long(overview, "error_count", "errors").ToString("N0", CultureInfo.InvariantCulture);
                opsRows.Clear();
                foreach (var key in new[] { "recent_errors", "upstream_errors", "alerts" })
                {
                    foreach (var item in Json.List(Json.Value(overview, key)))
                    {
                        var value = Json.Object(item); if (value == null) continue;
                        opsRows.Add(new AvailableItemRow { Name = Json.String(value, "message", "name", "account_name"), Type = key, Rate = Json.String(value, "count", "rate"), Status = Json.String(value, "status", "severity"), Models = SecretFilter.Clean(Json.String(value, "reason", "error", "detail")) });
                    }
                }
            }
            catch (ApiCallException exception)
            {
                if (exception.StatusCode == 404) { opsRows.Clear(); opsRows.Add(new AvailableItemRow { Name = "运维监控未启用", Type = "设置", Status = "未启用", Models = "请在 Web 系统设置中开启 Ops Monitoring。" }); Notify("运维监控未启用。", true); }
                else Notify("读取运维数据失败：" + exception.Message, true);
            }
            catch (Exception exception) { Notify("读取运维数据失败：" + exception.Message, true); }
        }

        private UIElement BuildConfigPage()
        {
            var root = new StackPanel();
            root.Children.Add(Ui.PageHeader("配置中心", null));
            configExportStatus = Ui.Text("尚未导出", 13, Theme.Muted, FontWeights.Normal);
            var export = new StackPanel();
            export.Children.Add(Ui.Text("安全配置包", 16, Theme.Text, FontWeights.Bold));
            export.Children.Add(configExportStatus);
            export.Children.Add(Ui.Actions(Ui.Button("导出安全配置", async delegate { await ExportSafeConfigAsync(); }, true), Ui.Button("备份目录", delegate { OpenFolder(AppPaths.BackupDirectory); }, false)));
            root.Children.Add(Ui.Card(export));
            var web = new WrapPanel();
            web.Children.Add(Ui.Button("系统设置", delegate { OpenUrl(AppPaths.ApiBase + "/admin/settings"); }, false));
            web.Children.Add(Ui.Button("邮件配置", delegate { OpenUrl(AppPaths.ApiBase + "/admin/settings/email"); }, false));
            web.Children.Add(Ui.Button("OAuth 配置", delegate { OpenUrl(AppPaths.ApiBase + "/admin/settings/oauth"); }, false));
            web.Children.Add(Ui.Button("套餐与支付", delegate { OpenUrl(AppPaths.ApiBase + "/admin/subscriptions"); }, false));
            web.Children.Add(Ui.Button("公告", delegate { OpenUrl(AppPaths.ApiBase + "/admin/announcements"); }, false));
            root.Children.Add(Ui.Card(web));
            return root;
        }

        private async Task ExportSafeConfigAsync()
        {
            if (!RequireSession(true)) return;
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "Sub2API 安全配置 (*.zip)|*.zip", FileName = "sub2api-config-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip" };
            if (dialog.ShowDialog() != true) return;
            try
            {
                configExportStatus.Text = "正在生成…";
                var bytes = await Api.DownloadAsync("/api/v1/admin/config/exports/safe", new Dictionary<string, object>(), true);
                File.WriteAllBytes(dialog.FileName, bytes);
                string hash;
                using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
                File.WriteAllText(dialog.FileName + ".sha256", hash + "  " + Path.GetFileName(dialog.FileName) + Environment.NewLine, Encoding.ASCII);
                configExportStatus.Text = "已导出 · SHA-256 " + hash.Substring(0, 12) + "…";
                Notify("安全配置和校验文件已导出。", false);
            }
            catch (Exception exception) { configExportStatus.Text = "导出失败"; Notify("导出安全配置失败：" + exception.Message, true); }
        }
    }
}
