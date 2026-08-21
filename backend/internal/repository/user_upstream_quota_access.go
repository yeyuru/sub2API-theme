package repository

import (
	"context"
	"encoding/json"
	"fmt"

	"github.com/Wei-Shaw/sub2api/internal/service"
)

var _ service.UpstreamQuotaAccessRepository = (*userRepository)(nil)

func (r *userRepository) GetUpstreamQuotaAccess(ctx context.Context, userID int64) (*service.UpstreamQuotaAccess, error) {
	access := &service.UpstreamQuotaAccess{AccountIDs: []int64{}}
	rows, err := r.sql.QueryContext(ctx, `
		SELECT enabled, account_ids
		FROM user_upstream_quota_access
		WHERE user_id = $1
	`, userID)
	if err != nil {
		return nil, fmt.Errorf("query upstream quota access: %w", err)
	}
	defer rows.Close()
	if !rows.Next() {
		if err := rows.Err(); err != nil {
			return nil, fmt.Errorf("read upstream quota access: %w", err)
		}
		return access, nil
	}

	var raw []byte
	if err := rows.Scan(&access.Enabled, &raw); err != nil {
		return nil, fmt.Errorf("scan upstream quota access: %w", err)
	}
	if len(raw) > 0 {
		if err := json.Unmarshal(raw, &access.AccountIDs); err != nil {
			return nil, fmt.Errorf("decode upstream quota account ids: %w", err)
		}
	}
	if access.AccountIDs == nil {
		access.AccountIDs = []int64{}
	}
	return access, nil
}

func (r *userRepository) UpdateUpstreamQuotaAccess(ctx context.Context, userID int64, access service.UpstreamQuotaAccess) error {
	raw, err := json.Marshal(access.AccountIDs)
	if err != nil {
		return fmt.Errorf("encode upstream quota account ids: %w", err)
	}
	_, err = r.sql.ExecContext(ctx, `
		INSERT INTO user_upstream_quota_access (user_id, enabled, account_ids, created_at, updated_at)
		VALUES ($1, $2, $3::jsonb, NOW(), NOW())
		ON CONFLICT (user_id) DO UPDATE
		SET enabled = EXCLUDED.enabled,
		    account_ids = EXCLUDED.account_ids,
		    updated_at = NOW()
	`, userID, access.Enabled, string(raw))
	if err != nil {
		return fmt.Errorf("persist upstream quota access: %w", err)
	}
	return nil
}
