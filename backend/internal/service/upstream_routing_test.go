package service

import (
	"context"
	"testing"

	"github.com/stretchr/testify/require"
)

func TestGenericUpstreamUsesStandardProtocolCredentialSemantics(t *testing.T) {
	tests := []struct {
		name     string
		platform string
		baseURL  string
	}{
		{name: "anthropic", platform: PlatformAnthropic, baseURL: "https://anthropic-relay.example.com"},
		{name: "openai", platform: PlatformOpenAI, baseURL: "https://openai-relay.example.com"},
		{name: "gemini", platform: PlatformGemini, baseURL: "https://gemini-relay.example.com"},
	}
	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			account := &Account{
				Platform: tt.platform,
				Type:     AccountTypeUpstream,
				Credentials: map[string]any{
					"base_url": tt.baseURL,
					"api_key":  "secret",
				},
			}
			require.True(t, account.IsGenericUpstream())
			require.True(t, account.IsAPIKeyLike())
			require.Equal(t, "secret", account.GetCredential("api_key"))
			switch tt.platform {
			case PlatformAnthropic:
				require.Equal(t, tt.baseURL, account.GetBaseURL())
			case PlatformOpenAI:
				require.Equal(t, tt.baseURL, account.GetOpenAIBaseURL())
			case PlatformGemini:
				require.Equal(t, tt.baseURL, account.GetGeminiBaseURL("https://default.example.com"))
			}
		})
	}
}

func TestGenericUpstreamAccessTokenUsesAPIKey(t *testing.T) {
	service := &GatewayService{}
	for _, platform := range []string{PlatformAnthropic, PlatformOpenAI, PlatformGemini} {
		t.Run(platform, func(t *testing.T) {
			token, tokenType, err := service.GetAccessToken(context.Background(), &Account{
				Platform: platform,
				Type:     AccountTypeUpstream,
				Credentials: map[string]any{
					"api_key": "upstream-secret",
				},
			})
			require.NoError(t, err)
			require.Equal(t, "upstream-secret", token)
			require.Equal(t, "apikey", tokenType)
		})
	}
}

func TestGenericUpstreamRoutingWeight(t *testing.T) {
	require.Equal(t, 1.0, (&Account{
		Platform: PlatformOpenAI,
		Type:     AccountTypeUpstream,
	}).GetRoutingWeight())
	require.Equal(t, 2.5, (&Account{
		Platform: PlatformOpenAI,
		Type:     AccountTypeUpstream,
		Extra:    map[string]any{"routing_weight": 2.5},
	}).GetRoutingWeight())
	require.Equal(t, 3.25, (&Account{
		Platform:    PlatformOpenAI,
		Type:        AccountTypeUpstream,
		Credentials: map[string]any{"routing_weight": "3.25"},
	}).GetRoutingWeight())
	require.Equal(t, 1.0, (&Account{
		Platform:    PlatformOpenAI,
		Type:        AccountTypeUpstream,
		Credentials: map[string]any{"routing_weight": -1},
	}).GetRoutingWeight())
	require.Equal(t, 1.0, (&Account{
		Platform: PlatformAntigravity,
		Type:     AccountTypeUpstream,
	}).GetRoutingWeight())
}

func TestAntigravityUpstreamKeepsDedicatedSemantics(t *testing.T) {
	account := &Account{
		Platform: PlatformAntigravity,
		Type:     AccountTypeUpstream,
		Credentials: map[string]any{
			"api_key": "secret",
		},
	}
	require.False(t, account.IsGenericUpstream())
	require.False(t, account.IsAPIKeyLike())
	_, _, err := (&GatewayService{}).GetAccessToken(context.Background(), account)
	require.Error(t, err)
}

func TestRoutingPricePrefersLowerRateBeforePriority(t *testing.T) {
	expensiveRate := 1.2
	cheapRate := 0.2
	expensive := &Account{ID: 1, Priority: 1, RateMultiplier: &expensiveRate}
	cheap := &Account{ID: 2, Priority: 99, RateMultiplier: &cheapRate}

	require.Equal(t, 0.2, cheap.GetRoutingPrice())
	require.Equal(t, -1, compareAccountRoutingPrice(cheap, expensive))
	require.Equal(t, 1, compareAccountRoutingPrice(expensive, cheap))
	require.Equal(t, 0, compareAccountRoutingPrice(
		&Account{RateMultiplier: &cheapRate},
		&Account{RateMultiplier: &cheapRate},
	))
}

func TestRoutingPriceDefaultsToOneAndAllowsZero(t *testing.T) {
	require.Equal(t, 1.0, (&Account{}).GetRoutingPrice())
	zero := 0.0
	require.Equal(t, 0.0, (&Account{RateMultiplier: &zero}).GetRoutingPrice())
}

func TestOpenAIPriceRoutingOrdersCheapestCandidateFirst(t *testing.T) {
	expensiveRate := 1.0
	cheapRate := 0.1
	order := buildOpenAIWeightedSelectionOrder([]openAIAccountCandidateScore{
		{
			account:  &Account{ID: 1, RateMultiplier: &expensiveRate},
			loadInfo: &AccountLoadInfo{},
			score:    100,
		},
		{
			account:  &Account{ID: 2, RateMultiplier: &cheapRate},
			loadInfo: &AccountLoadInfo{},
			score:    1,
		},
	}, OpenAIAccountScheduleRequest{})

	require.Len(t, order, 2)
	require.Equal(t, int64(2), order[0].account.ID)
	require.Equal(t, int64(1), order[1].account.ID)
}
