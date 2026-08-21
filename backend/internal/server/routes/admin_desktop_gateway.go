package routes

import (
	"github.com/Wei-Shaw/sub2api/internal/handler"

	"github.com/gin-gonic/gin"
)

// registerDesktopGatewayRoutes 注册桌面端专用的管理辅助接口。
func registerDesktopGatewayRoutes(admin *gin.RouterGroup, h *handler.Handlers) {
	routes := admin.Group("/routes")
	{
		routes.POST("/price-preview", h.Admin.Account.PreviewPriceRoute)
	}

	config := admin.Group("/config")
	{
		config.POST("/exports/safe", h.Admin.Account.ExportSafeConfig)
	}
}
