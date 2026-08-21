package admin

import (
	"archive/zip"
	"bytes"
	"encoding/json"
	"fmt"
	"net/http"
	"net/url"
	"sort"
	"strings"
	"time"

	"github.com/Wei-Shaw/sub2api/internal/pkg/response"
	"github.com/Wei-Shaw/sub2api/internal/service"

	"github.com/gin-gonic/gin"
)

type desktopPricePreviewRequest struct {
	PublicModel    string `json:"public_model" binding:"required"`
	ClientProtocol string `json:"client_protocol" binding:"required,oneof=openai anthropic gemini"`
	RequiresLuna   bool   `json:"requires_luna"`
}

type desktopPricePreviewCandidate struct {
	Rank            int     `json:"rank"`
	AccountID       int64   `json:"account_id"`
	Name            string  `json:"name"`
	Platform        string  `json:"platform"`
	MappedModel     string  `json:"mapped_model"`
	NormalizedPrice float64 `json:"normalized_price"`
	Priority        int     `json:"priority"`
	Weight          float64 `json:"weight"`
	LunaSupported   bool    `json:"luna_supported"`
	Healthy         bool    `json:"healthy"`
	Eligible        bool    `json:"eligible"`
	Selected        bool    `json:"selected"`
	Reason          string  `json:"reason,omitempty"`
}

// PreviewPriceRoute 返回价格路由的候选解释，不占用并发槽，也不修改账号运行状态。
func (h *AccountHandler) PreviewPriceRoute(c *gin.Context) {
	var req desktopPricePreviewRequest
	if err := c.ShouldBindJSON(&req); err != nil {
		response.BadRequest(c, "Invalid request: "+err.Error())
		return
	}
	accounts, _, err := h.adminService.ListAccounts(c.Request.Context(), 1, 10000, req.ClientProtocol, "", "", "", 0, "", "rate_multiplier", "asc")
	if err != nil {
		response.ErrorFrom(c, err)
		return
	}

	candidates := make([]desktopPricePreviewCandidate, 0, len(accounts))
	for i := range accounts {
		account := &accounts[i]
		candidate := desktopPricePreviewCandidate{
			AccountID:       account.ID,
			Name:            account.Name,
			Platform:        account.Platform,
			MappedModel:     account.GetMappedModel(req.PublicModel),
			NormalizedPrice: account.GetRoutingPrice(),
			Priority:        account.Priority,
			Weight:          account.GetRoutingWeight(),
			LunaSupported:   desktopAccountSupportsLuna(account, req.PublicModel),
			Healthy:         account.IsSchedulable(),
			Eligible:        true,
		}
		switch {
		case !account.IsActive():
			candidate.Eligible = false
			candidate.Reason = "账号未启用"
		case !account.IsModelSupported(req.PublicModel):
			candidate.Eligible = false
			candidate.Reason = "模型不匹配"
		case req.RequiresLuna && !candidate.LunaSupported:
			candidate.Eligible = false
			candidate.Reason = "未确认支持 Luna"
		case !candidate.Healthy:
			candidate.Eligible = false
			candidate.Reason = desktopAccountUnavailableReason(account)
		}
		candidates = append(candidates, candidate)
	}

	sort.SliceStable(candidates, func(i, j int) bool {
		a, b := candidates[i], candidates[j]
		if a.Eligible != b.Eligible {
			return a.Eligible
		}
		if a.NormalizedPrice != b.NormalizedPrice {
			return a.NormalizedPrice < b.NormalizedPrice
		}
		if a.Priority != b.Priority {
			return a.Priority < b.Priority
		}
		if a.Weight != b.Weight {
			return a.Weight > b.Weight
		}
		return a.AccountID < b.AccountID
	})

	selectedName := ""
	for i := range candidates {
		candidates[i].Rank = i + 1
		if selectedName == "" && candidates[i].Eligible {
			candidates[i].Selected = true
			selectedName = candidates[i].Name
		}
	}
	response.Success(c, gin.H{
		"public_model":          req.PublicModel,
		"client_protocol":       req.ClientProtocol,
		"requires_luna":         req.RequiresLuna,
		"selected_account_name": selectedName,
		"selection_note":        "同价同优先级候选在真实请求中按 routing_weight 选择",
		"candidates":            candidates,
	})
}

func desktopAccountSupportsLuna(account *service.Account, requestedModel string) bool {
	if account == nil {
		return false
	}
	if mapped, matched := account.ResolveMappedModel(requestedModel); matched && strings.Contains(strings.ToLower(mapped), "luna") {
		return true
	}
	if account.Extra == nil {
		return false
	}
	raw, ok := account.Extra["luna_models"]
	if !ok {
		return false
	}
	requested := strings.ToLower(strings.TrimSpace(requestedModel))
	for _, model := range desktopStringSlice(raw) {
		normalized := strings.ToLower(strings.TrimSpace(model))
		if normalized == "*" || normalized == requested || strings.Contains(requested, normalized) || strings.Contains(normalized, requested) {
			return true
		}
	}
	return false
}

func desktopStringSlice(raw any) []string {
	switch value := raw.(type) {
	case []string:
		return value
	case []any:
		out := make([]string, 0, len(value))
		for _, item := range value {
			if text, ok := item.(string); ok && strings.TrimSpace(text) != "" {
				out = append(out, text)
			}
		}
		return out
	case string:
		return strings.FieldsFunc(value, func(r rune) bool { return r == ',' || r == '\n' || r == '\r' })
	default:
		return nil
	}
}

func desktopAccountUnavailableReason(account *service.Account) string {
	if account == nil {
		return "账号不存在"
	}
	if account.ErrorMessage != "" {
		return "账号错误"
	}
	if !account.Schedulable {
		return "已暂停调度"
	}
	if account.IsRateLimited() {
		return "上游限流中"
	}
	if account.IsOverloaded() {
		return "上游熔断中"
	}
	if account.TempUnschedulableUntil != nil && account.TempUnschedulableUntil.After(time.Now()) {
		return "临时不可调度"
	}
	return "当前不可调度"
}

// ExportSafeConfig 生成不包含凭据、用户密码或 API Key 明文的桌面安全配置包。
func (h *AccountHandler) ExportSafeConfig(c *gin.Context) {
	ctx := c.Request.Context()
	accounts, _, err := h.adminService.ListAccounts(ctx, 1, 10000, "", "", "", "", 0, "", "id", "asc")
	if err != nil {
		response.ErrorFrom(c, err)
		return
	}
	groups, err := h.adminService.GetAllGroupsIncludingInactive(ctx)
	if err != nil {
		response.ErrorFrom(c, err)
		return
	}

	upstreams := make([]map[string]any, 0, len(accounts))
	models := make([]map[string]any, 0, len(accounts))
	for i := range accounts {
		account := &accounts[i]
		upstreams = append(upstreams, map[string]any{
			"id": account.ID, "name": account.Name, "platform": account.Platform, "type": account.Type,
			"base_url": desktopSafeBaseURL(account.GetBaseURL()), "status": account.Status,
			"schedulable": account.Schedulable, "priority": account.Priority,
			"rate_multiplier": account.GetRoutingPrice(), "routing_weight": account.GetRoutingWeight(),
			"luna_models":  desktopStringSlice(account.Extra["luna_models"]),
			"price_source": desktopSafeExtraString(account.Extra, "rate_source"),
		})
		models = append(models, map[string]any{
			"account_id": account.ID, "account_name": account.Name, "model_mapping": account.GetModelMapping(),
		})
	}

	groupRows := make([]map[string]any, 0, len(groups))
	routes := make([]map[string]any, 0, len(groups))
	for i := range groups {
		group := &groups[i]
		groupRows = append(groupRows, map[string]any{
			"id": group.ID, "name": group.Name, "description": group.Description, "platform": group.Platform,
			"status": group.Status, "rate_multiplier": group.RateMultiplier, "sort_order": group.SortOrder,
		})
		routes = append(routes, map[string]any{
			"group_id": group.ID, "group_name": group.Name, "enabled": group.ModelRoutingEnabled, "model_routing": group.ModelRouting,
		})
	}

	manifest := map[string]any{
		"format": "sub2api-safe-config", "schema_version": 2, "generated_at": time.Now().UTC().Format(time.RFC3339),
		"includes_sensitive_data": false, "run_mode": "standard",
	}
	settings := map[string]any{"run_mode": "standard", "routing_mode": "price_first", "luna_unknown_supported": false}
	files := map[string]any{
		"manifest.json": manifest, "upstreams.json": upstreams, "models.json": models,
		"routes.json": routes, "groups.json": groupRows, "settings.json": settings,
	}

	var buffer bytes.Buffer
	writer := zip.NewWriter(&buffer)
	for name, data := range files {
		content, marshalErr := json.MarshalIndent(data, "", "  ")
		if marshalErr != nil {
			response.InternalError(c, "Failed to encode safe configuration")
			return
		}
		entry, createErr := writer.Create(name)
		if createErr != nil {
			response.InternalError(c, "Failed to create safe configuration")
			return
		}
		if _, writeErr := entry.Write(append(content, '\n')); writeErr != nil {
			response.InternalError(c, "Failed to write safe configuration")
			return
		}
	}
	readme, _ := writer.Create("README.txt")
	_, _ = readme.Write([]byte("Sub2API 安全配置包。\r\n不包含上游密钥、用户密码、JWT/TOTP、SMTP/OAuth/支付密钥或 API Key 明文。\r\n"))
	if err := writer.Close(); err != nil {
		response.InternalError(c, "Failed to finalize safe configuration")
		return
	}

	filename := fmt.Sprintf("sub2api-config-%s.zip", time.Now().Format("20060102-150405"))
	c.Header("Content-Type", "application/zip")
	c.Header("Content-Disposition", fmt.Sprintf("attachment; filename=%q", filename))
	c.Header("Cache-Control", "no-store")
	c.Data(http.StatusOK, "application/zip", buffer.Bytes())
}

func desktopSafeBaseURL(raw string) string {
	parsed, err := url.Parse(strings.TrimSpace(raw))
	if err != nil || parsed == nil {
		return ""
	}
	parsed.User = nil
	parsed.RawQuery = ""
	parsed.Fragment = ""
	return strings.TrimRight(parsed.String(), "/")
}

func desktopSafeExtraString(extra map[string]any, key string) string {
	if extra == nil {
		return "manual"
	}
	value, _ := extra[key].(string)
	if strings.TrimSpace(value) == "" {
		return "manual"
	}
	return value
}
