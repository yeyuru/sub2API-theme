package service

import (
	"context"
	"fmt"
	"sort"
)

// UpstreamQuotaAccess 描述管理员授予用户的上游额度查看范围。
type UpstreamQuotaAccess struct {
	Enabled    bool    `json:"enabled"`
	AccountIDs []int64 `json:"account_ids"`
}

// UpstreamQuotaAccessRepository 是独立于用户鉴权热路径的窄仓储接口。
type UpstreamQuotaAccessRepository interface {
	GetUpstreamQuotaAccess(ctx context.Context, userID int64) (*UpstreamQuotaAccess, error)
	UpdateUpstreamQuotaAccess(ctx context.Context, userID int64, access UpstreamQuotaAccess) error
}

// GetUpstreamQuotaAccess 返回用户额度可见范围。未配置时按默认拒绝处理。
func (s *UserService) GetUpstreamQuotaAccess(ctx context.Context, userID int64) (*UpstreamQuotaAccess, error) {
	repo, ok := s.userRepo.(UpstreamQuotaAccessRepository)
	if !ok {
		return nil, fmt.Errorf("upstream quota access repository is unavailable")
	}
	return repo.GetUpstreamQuotaAccess(ctx, userID)
}

// UpdateUpstreamQuotaAccess 去重并排序账号白名单后持久化。
func (s *UserService) UpdateUpstreamQuotaAccess(ctx context.Context, userID int64, enabled bool, accountIDs []int64) (*UpstreamQuotaAccess, error) {
	repo, ok := s.userRepo.(UpstreamQuotaAccessRepository)
	if !ok {
		return nil, fmt.Errorf("upstream quota access repository is unavailable")
	}

	seen := make(map[int64]struct{}, len(accountIDs))
	cleaned := make([]int64, 0, len(accountIDs))
	for _, accountID := range accountIDs {
		if accountID <= 0 {
			continue
		}
		if _, exists := seen[accountID]; exists {
			continue
		}
		seen[accountID] = struct{}{}
		cleaned = append(cleaned, accountID)
	}
	sort.Slice(cleaned, func(i, j int) bool { return cleaned[i] < cleaned[j] })
	if !enabled {
		cleaned = []int64{}
	}

	access := UpstreamQuotaAccess{Enabled: enabled, AccountIDs: cleaned}
	if err := repo.UpdateUpstreamQuotaAccess(ctx, userID, access); err != nil {
		return nil, fmt.Errorf("update upstream quota access: %w", err)
	}
	return &access, nil
}
