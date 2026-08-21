package admin

import (
	"reflect"
	"testing"

	"github.com/Wei-Shaw/sub2api/internal/service"
)

func TestDesktopAccountSupportsLunaUnknownIsUnsupported(t *testing.T) {
	account := &service.Account{Credentials: map[string]any{}, Extra: map[string]any{}}
	if desktopAccountSupportsLuna(account, "gpt-luna") {
		t.Fatal("未配置 Luna 能力时不应因公共模型名包含 luna 而判定为支持")
	}
}

func TestDesktopAccountSupportsLunaByExplicitMapping(t *testing.T) {
	account := &service.Account{Credentials: map[string]any{
		"model_mapping": map[string]any{"public-model": "vendor-luna-model"},
	}}
	if !desktopAccountSupportsLuna(account, "public-model") {
		t.Fatal("显式映射到 Luna 上游模型时应判定为支持")
	}
}

func TestDesktopAccountSupportsLunaByCapabilityList(t *testing.T) {
	account := &service.Account{Credentials: map[string]any{}, Extra: map[string]any{
		"luna_models": []any{"model-a", "model-b"},
	}}
	if !desktopAccountSupportsLuna(account, "model-b") {
		t.Fatal("明确列入 luna_models 的模型应判定为支持")
	}
	if desktopAccountSupportsLuna(account, "model-c") {
		t.Fatal("未列入 luna_models 的模型不应判定为支持")
	}
}

func TestDesktopStringSliceAndSafeBaseURL(t *testing.T) {
	got := desktopStringSlice("model-a, model-b\nmodel-c")
	want := []string{"model-a", " model-b", "model-c"}
	if !reflect.DeepEqual(got, want) {
		t.Fatalf("desktopStringSlice() = %#v, want %#v", got, want)
	}

	baseURL := desktopSafeBaseURL("https://user:secret@example.com/v1/?token=secret#fragment")
	if baseURL != "https://example.com/v1" {
		t.Fatalf("desktopSafeBaseURL() = %q", baseURL)
	}
}
