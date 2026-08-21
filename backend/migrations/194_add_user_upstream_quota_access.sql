-- 上游额度查看权限采用独立表，避免把展示权限混入用户鉴权热路径。
CREATE TABLE IF NOT EXISTS user_upstream_quota_access (
    user_id BIGINT PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
    enabled BOOLEAN NOT NULL DEFAULT FALSE,
    account_ids JSONB NOT NULL DEFAULT '[]'::jsonb,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT user_upstream_quota_access_account_ids_array
        CHECK (jsonb_typeof(account_ids) = 'array')
);
