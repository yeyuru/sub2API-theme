package handler

import (
	"context"
	"sort"
	"strconv"
	"sync"
	"time"

	"github.com/Wei-Shaw/sub2api/internal/pkg/response"
	middleware2 "github.com/Wei-Shaw/sub2api/internal/server/middleware"
	"github.com/Wei-Shaw/sub2api/internal/service"

	"github.com/gin-gonic/gin"
)

const maxVisibleUpstreamQuotaAccounts = 100

// UpstreamQuotaHandler 提供用户上游额度只读视图及管理员授权接口。
type UpstreamQuotaHandler struct {
	userService         *service.UserService
	adminService        service.AdminService
	accountUsageService *service.AccountUsageService
}

func NewUpstreamQuotaHandler(
	userService *service.UserService,
	adminService service.AdminService,
	accountUsageService *service.AccountUsageService,
) *UpstreamQuotaHandler {
	return &UpstreamQuotaHandler{
		userService:         userService,
		adminService:        adminService,
		accountUsageService: accountUsageService,
	}
}

type updateUpstreamQuotaAccessRequest struct {
	Enabled    bool    `json:"enabled"`
	AccountIDs []int64 `json:"account_ids"`
}

type upstreamQuotaWindow struct {
	Key           string     `json:"key"`
	Label         string     `json:"label"`
	Utilization   *float64   `json:"utilization,omitempty"`
	UsedRequests  *int64     `json:"used_requests,omitempty"`
	LimitRequests *int64     `json:"limit_requests,omitempty"`
	Remaining     *int64     `json:"remaining,omitempty"`
	Limit         *int64     `json:"limit,omitempty"`
	ResetsAt      *time.Time `json:"resets_at,omitempty"`
}

type upstreamQuotaCredit struct {
	Name           string  `json:"name"`
	Amount         float64 `json:"amount"`
	MinimumBalance float64 `json:"minimum_balance,omitempty"`
}

type upstreamQuotaAccount struct {
	ID               int64                 `json:"id"`
	Name             string                `json:"name"`
	Platform         string                `json:"platform"`
	Status           string                `json:"status"`
	Schedulable      bool                  `json:"schedulable"`
	Available        bool                  `json:"available"`
	Source           string                `json:"source,omitempty"`
	UpdatedAt        *time.Time            `json:"updated_at,omitempty"`
	SubscriptionTier string                `json:"subscription_tier,omitempty"`
	Windows          []upstreamQuotaWindow `json:"windows"`
	Credits          []upstreamQuotaCredit `json:"credits"`
	Message          string                `json:"message,omitempty"`
}

// GetAdminAccess GET /admin/users/:id/upstream-quota-access
func (h *UpstreamQuotaHandler) GetAdminAccess(c *gin.Context) {
	userID, ok := parsePositiveID(c.Param("id"))
	if !ok {
		response.BadRequest(c, "Invalid user ID")
		return
	}
	if _, err := h.userService.GetByID(c.Request.Context(), userID); err != nil {
		response.ErrorFrom(c, err)
		return
	}
	access, err := h.userService.GetUpstreamQuotaAccess(c.Request.Context(), userID)
	if err != nil {
		response.ErrorFrom(c, err)
		return
	}
	response.Success(c, access)
}

// UpdateAdminAccess PUT /admin/users/:id/upstream-quota-access
func (h *UpstreamQuotaHandler) UpdateAdminAccess(c *gin.Context) {
	userID, ok := parsePositiveID(c.Param("id"))
	if !ok {
		response.BadRequest(c, "Invalid user ID")
		return
	}
	var req updateUpstreamQuotaAccessRequest
	if err := c.ShouldBindJSON(&req); err != nil {
		response.BadRequest(c, "Invalid request: "+err.Error())
		return
	}
	if len(req.AccountIDs) > maxVisibleUpstreamQuotaAccounts {
		response.BadRequest(c, "Too many upstream accounts")
		return
	}
	if _, err := h.userService.GetByID(c.Request.Context(), userID); err != nil {
		response.ErrorFrom(c, err)
		return
	}

	cleaned := uniquePositiveIDs(req.AccountIDs)
	if req.Enabled && len(cleaned) > 0 {
		accounts, err := h.adminService.GetAccountsByIDs(c.Request.Context(), cleaned)
		if err != nil {
			response.ErrorFrom(c, err)
			return
		}
		if len(accounts) != len(cleaned) {
			response.BadRequest(c, "One or more upstream accounts do not exist")
			return
		}
	}
	access, err := h.userService.UpdateUpstreamQuotaAccess(c.Request.Context(), userID, req.Enabled, cleaned)
	if err != nil {
		response.ErrorFrom(c, err)
		return
	}
	response.Success(c, access)
}

// GetMyQuotas GET /user/upstream-quotas
func (h *UpstreamQuotaHandler) GetMyQuotas(c *gin.Context) {
	subject, ok := middleware2.GetAuthSubjectFromContext(c)
	if !ok {
		response.Unauthorized(c, "User not authenticated")
		return
	}
	access, err := h.userService.GetUpstreamQuotaAccess(c.Request.Context(), subject.UserID)
	if err != nil {
		response.ErrorFrom(c, err)
		return
	}
	if !access.Enabled || len(access.AccountIDs) == 0 {
		response.Success(c, gin.H{"enabled": access.Enabled, "accounts": []upstreamQuotaAccount{}})
		return
	}

	accounts, err := h.adminService.GetAccountsByIDs(c.Request.Context(), access.AccountIDs)
	if err != nil {
		response.ErrorFrom(c, err)
		return
	}
	byID := make(map[int64]*service.Account, len(accounts))
	for _, account := range accounts {
		if account != nil {
			byID[account.ID] = account
		}
	}
	ordered := make([]*service.Account, 0, len(access.AccountIDs))
	for _, accountID := range access.AccountIDs {
		if account := byID[accountID]; account != nil {
			ordered = append(ordered, account)
		}
	}

	ctx, cancel := context.WithTimeout(c.Request.Context(), 20*time.Second)
	defer cancel()
	items := h.loadQuotaAccounts(ctx, ordered)
	response.Success(c, gin.H{"enabled": true, "accounts": items})
}

func (h *UpstreamQuotaHandler) loadQuotaAccounts(ctx context.Context, accounts []*service.Account) []upstreamQuotaAccount {
	items := make([]upstreamQuotaAccount, len(accounts))
	jobs := make(chan int)
	workerCount := 6
	if len(accounts) < workerCount {
		workerCount = len(accounts)
	}
	var wg sync.WaitGroup
	for worker := 0; worker < workerCount; worker++ {
		wg.Add(1)
		go func() {
			defer wg.Done()
			for index := range jobs {
				items[index] = h.loadQuotaAccount(ctx, accounts[index])
			}
		}()
	}
sendJobs:
	for index := range accounts {
		select {
		case jobs <- index:
		case <-ctx.Done():
			break sendJobs
		}
	}
	close(jobs)
	wg.Wait()
	return items
}

func (h *UpstreamQuotaHandler) loadQuotaAccount(ctx context.Context, account *service.Account) upstreamQuotaAccount {
	item := upstreamQuotaAccount{
		ID:          account.ID,
		Name:        account.Name,
		Platform:    account.Platform,
		Status:      account.Status,
		Schedulable: account.Schedulable,
		Windows:     []upstreamQuotaWindow{},
		Credits:     []upstreamQuotaCredit{},
	}
	if h.accountUsageService == nil {
		item.Message = "额度服务暂不可用"
		return item
	}
	usage, err := h.accountUsageService.GetUsage(ctx, account.ID, false)
	if err != nil || usage == nil {
		item.Message = "暂时无法获取额度"
		return item
	}
	item.Available = true
	item.Source = usage.Source
	item.UpdatedAt = usage.UpdatedAt
	item.SubscriptionTier = usage.SubscriptionTier
	item.Windows = sanitizeQuotaWindows(usage)
	for _, credit := range usage.AICredits {
		item.Credits = append(item.Credits, upstreamQuotaCredit{
			Name: credit.CreditType, Amount: credit.Amount, MinimumBalance: credit.MinimumBalance,
		})
	}
	return item
}

func sanitizeQuotaWindows(usage *service.UsageInfo) []upstreamQuotaWindow {
	windows := make([]upstreamQuotaWindow, 0, 16)
	appendProgress := func(key, label string, progress *service.UsageProgress) {
		if progress == nil {
			return
		}
		utilization := progress.Utilization
		window := upstreamQuotaWindow{Key: key, Label: label, Utilization: &utilization, ResetsAt: progress.ResetsAt}
		if progress.UsedRequests > 0 || progress.LimitRequests > 0 {
			used, limit := progress.UsedRequests, progress.LimitRequests
			window.UsedRequests, window.LimitRequests = &used, &limit
		}
		windows = append(windows, window)
	}
	appendProgress("five_hour", "5 小时", usage.FiveHour)
	appendProgress("seven_day", "7 天", usage.SevenDay)
	appendProgress("seven_day_sonnet", "7 天 Sonnet", usage.SevenDaySonnet)
	appendProgress("seven_day_fable", "7 天 Fable", usage.SevenDayFable)
	appendProgress("gemini_shared_daily", "Gemini 共享日额度", usage.GeminiSharedDaily)
	appendProgress("gemini_pro_daily", "Gemini Pro 日额度", usage.GeminiProDaily)
	appendProgress("gemini_flash_daily", "Gemini Flash 日额度", usage.GeminiFlashDaily)
	appendProgress("gemini_shared_minute", "Gemini 共享分钟额度", usage.GeminiSharedMinute)
	appendProgress("gemini_pro_minute", "Gemini Pro 分钟额度", usage.GeminiProMinute)
	appendProgress("gemini_flash_minute", "Gemini Flash 分钟额度", usage.GeminiFlashMinute)

	modelKeys := make([]string, 0, len(usage.AntigravityQuota))
	for model := range usage.AntigravityQuota {
		modelKeys = append(modelKeys, model)
	}
	sort.Strings(modelKeys)
	for _, model := range modelKeys {
		quota := usage.AntigravityQuota[model]
		if quota == nil {
			continue
		}
		utilization := float64(quota.Utilization)
		window := upstreamQuotaWindow{Key: "model:" + model, Label: model, Utilization: &utilization}
		if resetAt, err := time.Parse(time.RFC3339, quota.ResetTime); err == nil {
			window.ResetsAt = &resetAt
		}
		windows = append(windows, window)
	}
	if quota := usage.GrokRequestQuota; quota != nil {
		windows = append(windows, sanitizeRawQuotaWindow("grok_requests", "Grok 请求额度", quota.Limit, quota.Remaining, quota.ResetUnix, quota.ResetAt))
	}
	if quota := usage.GrokTokenQuota; quota != nil {
		windows = append(windows, sanitizeRawQuotaWindow("grok_tokens", "Grok Token 额度", quota.Limit, quota.Remaining, quota.ResetUnix, quota.ResetAt))
	}
	return windows
}

func sanitizeRawQuotaWindow(key, label string, limit, remaining, resetUnix *int64, resetText string) upstreamQuotaWindow {
	window := upstreamQuotaWindow{Key: key, Label: label, Limit: limit, Remaining: remaining}
	if limit != nil && remaining != nil && *limit > 0 {
		utilization := (1 - float64(*remaining)/float64(*limit)) * 100
		window.Utilization = &utilization
	}
	if resetUnix != nil && *resetUnix > 0 {
		resetAt := time.Unix(*resetUnix, 0)
		window.ResetsAt = &resetAt
	} else if parsed, err := time.Parse(time.RFC3339, resetText); err == nil {
		window.ResetsAt = &parsed
	}
	return window
}

func parsePositiveID(raw string) (int64, bool) {
	id, err := strconv.ParseInt(raw, 10, 64)
	return id, err == nil && id > 0
}

func uniquePositiveIDs(ids []int64) []int64 {
	seen := make(map[int64]struct{}, len(ids))
	out := make([]int64, 0, len(ids))
	for _, id := range ids {
		if id <= 0 {
			continue
		}
		if _, exists := seen[id]; exists {
			continue
		}
		seen[id] = struct{}{}
		out = append(out, id)
	}
	sort.Slice(out, func(i, j int) bool { return out[i] < out[j] })
	return out
}
