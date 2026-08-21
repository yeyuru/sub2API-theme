package handler

import (
	"reflect"
	"testing"
	"time"
)

func TestUniquePositiveIDs(t *testing.T) {
	got := uniquePositiveIDs([]int64{5, 0, 3, 5, -1, 2, 3})
	want := []int64{2, 3, 5}
	if !reflect.DeepEqual(got, want) {
		t.Fatalf("uniquePositiveIDs() = %v, want %v", got, want)
	}
}

func TestSanitizeRawQuotaWindow(t *testing.T) {
	limit := int64(100)
	remaining := int64(25)
	resetUnix := time.Now().Add(time.Hour).Unix()

	window := sanitizeRawQuotaWindow("requests", "请求额度", &limit, &remaining, &resetUnix, "")
	if window.Utilization == nil || *window.Utilization != 75 {
		t.Fatalf("utilization = %v, want 75", window.Utilization)
	}
	if window.ResetsAt == nil || window.ResetsAt.Unix() != resetUnix {
		t.Fatalf("reset timestamp = %v, want %d", window.ResetsAt, resetUnix)
	}
	if window.Limit == nil || *window.Limit != limit {
		t.Fatalf("limit = %v, want %d", window.Limit, limit)
	}
}

func TestParsePositiveID(t *testing.T) {
	if id, ok := parsePositiveID("42"); !ok || id != 42 {
		t.Fatalf("parsePositiveID(42) = (%d, %v)", id, ok)
	}
	for _, raw := range []string{"0", "-1", "abc", ""} {
		if _, ok := parsePositiveID(raw); ok {
			t.Fatalf("parsePositiveID(%q) should fail", raw)
		}
	}
}
