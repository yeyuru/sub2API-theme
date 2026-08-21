# 星轨漫游主题资源镜像
#
# 主题与 Go 后端分开构建，避免后端在线更新时覆盖定制网页。

ARG NODE_IMAGE=node:24-alpine

FROM ${NODE_IMAGE} AS frontend-builder

WORKDIR /app/frontend
ENV NODE_OPTIONS=--max-old-space-size=4096

RUN corepack enable && corepack prepare pnpm@9.15.9 --activate

COPY frontend/package.json frontend/pnpm-lock.yaml ./
RUN pnpm install --frozen-lockfile

COPY frontend/ ./
COPY docs/legal/ /app/docs/legal/
RUN pnpm run build

FROM alpine:3.20

RUN mkdir -p /opt/theme
COPY --from=frontend-builder /app/backend/internal/web/dist/ /opt/theme/

# 用构建产物内容生成主题指纹，只有主题实际变化时才刷新持久化目录。
RUN find /opt/theme -type f ! -name '.theme-build-id' -exec sha256sum {} + | sort | sha256sum | cut -d ' ' -f1 > /opt/theme/.theme-build-id
