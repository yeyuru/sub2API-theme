# 星轨漫游主题版部署指南

这是 Sub2API 的“星轨漫游”主题发行版。它保留 Sub2API 的后端、数据库结构、管理接口和 Docker 部署方式，只把网页端主题、品牌资源、价格路由定制和统一网关启动方式整合到当前源码中。

> 仓库内部仍然使用 `Sub2API` 作为项目名、服务名和 API 路径，以保持官方升级和数据兼容；网页公开品牌显示为“星轨漫游”。

## 1. 运行结构

统一部署由以下容器组成：

| 服务 | 作用 | 是否发布宿主机端口 |
| --- | --- | --- |
| `sub2api` | Go 后端、管理 API 和统一 AI 网关 | 否，仅 Docker 内网 |
| `sub2api-postgres` | PostgreSQL 数据库 | 否 |
| `sub2api-redis` | Redis 缓存 | 否 |
| `sub2api-theme-init` | 构建并持久化网页主题资源 | 否，执行完成后退出 |
| `sub2api-theme` | 主题静态文件和反向代理 | 是，默认 `18473` |

浏览器只访问主题代理：

```text
http://127.0.0.1:18473
```

主题代理会将以下请求转发到后端：

- `/api/` 管理和用户 API。
- `/v1/`、`/v1beta/`、`/messages`、`/responses` 等 AI 协议入口。
- `/models`、`/embeddings`、图片和视频网关入口。
- `/health` 和 `/ready` 健康检查。

PostgreSQL 和 Redis 没有公网端口映射，客户端不应直接连接它们。

## 2. 环境要求

- Windows Docker Desktop 或 Linux Docker Engine。
- Docker Compose V2，命令为 `docker compose`。
- 至少 4 GB 可用内存，首次构建主题需要联网下载 Node 和 Go 依赖。
- 宿主机的 `18473` 端口未被其他程序占用。
- 生产环境建议配置域名、HTTPS 和上游域名白名单。

本发行版不要求本机安装 Go、Node.js、pnpm 或 PostgreSQL；这些工具由 Docker 构建阶段和容器提供。

## 3. Windows Docker Desktop 首次启动

在源码根目录执行：

```powershell
Set-Location D:\SoftWare\sub2API\deploy

Copy-Item .env.unified.example .env
notepad .env

New-Item -ItemType Directory -Force .\data, .\postgres_data, .\redis_data | Out-Null

$compose = @("-f", ".\docker-compose.local.yml", "-f", ".\docker-compose.unified.yml")
docker compose @compose config --quiet
docker compose @compose up -d --build
docker compose @compose ps
```

编辑 `deploy/.env` 时至少修改：

```dotenv
BIND_HOST=127.0.0.1
SERVER_PORT=18473
RUN_MODE=standard
POSTGRES_PASSWORD=请替换为随机长密码
ADMIN_EMAIL=你的管理员邮箱
ADMIN_PASSWORD=请替换为强密码
JWT_SECRET=请填入至少32字节随机值
TOTP_ENCRYPTION_KEY=请填入64位十六进制随机值
```

如果需要让局域网或反向代理访问，将 `BIND_HOST` 改为 `0.0.0.0` 前请先配置防火墙、HTTPS 和访问控制。只在本机使用时不要暴露到所有网卡。

启动成功后打开：

```text
http://127.0.0.1:18473
```

首次启动的管理员邮箱和密码来自 `.env`。不要把真实 `.env` 提交到公开仓库。

## 4. Linux 启动

将项目复制到服务器后执行：

```bash
cd sub2API/deploy
cp .env.unified.example .env
chmod 600 .env
editor .env

mkdir -p data postgres_data redis_data
compose='docker compose -f docker-compose.local.yml -f docker-compose.unified.yml'
$compose config --quiet
$compose up -d --build
$compose ps
```

Linux 生产环境建议：

- `BIND_HOST=127.0.0.1`，由 Caddy、Nginx 或 Traefik 终止 HTTPS。
- 如果主题代理直接接收公网流量，配置防火墙只放行必要端口。
- 将 `.env` 权限保持为 `600`。
- 使用可信的随机密码、JWT 密钥和 TOTP 加密密钥。
- 启用 `SECURITY_URL_ALLOWLIST_ENABLED`，只允许实际使用的上游域名。

## 5. 主题资源为什么不会随后端更新消失

不要只执行 `docker-compose.local.yml`。主题版必须同时叠加：

```text
deploy/docker-compose.local.yml
deploy/docker-compose.unified.yml
```

`sub2api-theme-init` 会把前端构建产物写入：

```text
deploy/data/theme-dist
```

它会比较主题镜像中的 `.theme-build-id` 与持久化目录中的指纹：

- 第一次启动：复制完整主题资源。
- 主题代码或素材发生变化：只更新主题资源。
- 只有后端更新：保留现有主题资源。
- 容器重建或 Docker Desktop 重启：从 `deploy/data/theme-dist` 恢复。

强制刷新主题资源：

```powershell
$env:THEME_REFRESH = "true"
docker compose @compose up -d --build
Remove-Item Env:\THEME_REFRESH -ErrorAction SilentlyContinue
```

如果浏览器仍显示旧页面，先按 `Ctrl+F5` 强制刷新；资源文件使用长期缓存，`index.html` 使用不缓存策略。

## 6. 日常运维命令

```powershell
$compose = @("-f", ".\docker-compose.local.yml", "-f", ".\docker-compose.unified.yml")

# 查看状态
docker compose @compose ps

# 查看主题代理和后端日志
docker compose @compose logs --tail 100 sub2api-theme sub2api

# 持续查看日志
docker compose @compose logs -f sub2api-theme sub2api

# 重启服务
docker compose @compose restart sub2api-theme sub2api

# 停止服务，不删除数据
docker compose @compose stop

# 启动已创建的服务
docker compose @compose start

# 重新构建并更新当前版本
docker compose @compose up -d --build
```

健康检查：

```powershell
Invoke-WebRequest http://127.0.0.1:18473/health
Invoke-WebRequest http://127.0.0.1:18473/ready
```

## 7. 备份、恢复和迁移

停止写入后备份相对目录：

```powershell
$compose = @("-f", ".\docker-compose.local.yml", "-f", ".\docker-compose.unified.yml")
docker compose @compose stop

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
Compress-Archive `
  -Path .\data, .\postgres_data, .\redis_data `
  -DestinationPath ".\backup-star-route-$stamp.zip"

docker compose @compose start
```

备份包含数据库、Redis 数据、主题持久化资源和应用运行数据。恢复前必须停止容器，并先保留当前目录的另一份备份；恢复会覆盖当前数据。

迁移到另一台机器时，复制以下内容：

```text
deploy/.env                 # 通过安全渠道传输，不提交公开仓库
deploy/data/
deploy/postgres_data/
deploy/redis_data/
```

公开源码压缩包不包含这些本地数据和密钥，需要部署者自行创建 `.env` 并导入可信备份。

## 8. 配置上游和价格路由

启动后进入管理控制台：

1. 创建 OpenAI 兼容、Anthropic 或 Gemini 上游账号。
2. 填写 Base URL、上游模型名和密钥；密钥只在后端保存，页面不回显明文。
3. 将多个上游映射到同一个公共模型和分组。
4. 设置账号倍率、优先级、权重、并发和健康检查参数。
5. 使用价格路由预览确认候选顺序。
6. 为下游用户或应用创建统一 API Key。

价格路由的选择顺序为：

```text
公共模型
→ 排除禁用上游
→ Luna 请求排除不支持或未知上游
→ 排除不健康和熔断上游
→ 标准化价格从低到高
→ 同价按优先级和权重
→ 可重试错误切换到下一个候选
```

SSE 已开始输出有效内容后不会透明重试，避免下游收到重复内容。价格或上游健康数据更新后，后端会刷新路由缓存，不需要重启容器。

## 9. 常见问题

### 页面打不开

确认 `sub2api-theme` 已运行且端口正确：

```powershell
docker compose @compose ps
Test-NetConnection 127.0.0.1 -Port 18473
```

如果端口被占用，修改 `.env` 中的 `SERVER_PORT`，再执行 `docker compose @compose up -d`。

### 页面是旧主题

确认使用了两个 Compose 文件，并检查主题初始化日志：

```powershell
docker compose @compose logs sub2api-theme-init
Get-ChildItem .\data\theme-dist
```

需要强制同步时设置 `THEME_REFRESH=true` 后重新 `up -d --build`，再执行浏览器硬刷新。

### 出现 502 或网关不健康

```powershell
docker compose @compose ps
docker compose @compose logs --tail 200 sub2api sub2api-theme
Invoke-WebRequest http://127.0.0.1:18473/health
```

确认后端 `sub2api` 已通过健康检查。主题代理使用 Docker 内置 DNS，不应把后端容器 IP 写死在配置中。

### 登录会话重启后失效

确认 `.env` 中的 `JWT_SECRET` 和 `TOTP_ENCRYPTION_KEY` 已固定，不能每次启动随机生成。

## 10. 公开发布安全说明

本项目可以公开源码，但以下内容绝不能上传：

- `deploy/.env`。
- `deploy/data/`、`deploy/postgres_data/`、`deploy/redis_data/`。
- 上游 API Key、JWT Secret、TOTP Secret、SMTP 密码和 OAuth Secret。
- 数据库 dump、私钥、证书私钥和用户导出文件。
- 包含真实请求正文或 Authorization 的日志。

发布前请确认 `git status` 和压缩包清单中没有这些文件。公开部署时请自行审查第三方上游服务的使用条款和数据合规要求。

## 11. 版本与目录说明

主题源代码位于：

```text
frontend/src/theme/
frontend/src/components/layout/MascotAssistant.vue
frontend/src/utils/themeIcons.ts
frontend/public/assets/theme/
```

统一 Docker 启动文件位于：

```text
deploy/docker-compose.local.yml
deploy/docker-compose.unified.yml
deploy/theme-assets.Dockerfile
deploy/theme/nginx.conf
deploy/.env.unified.example
```

内部项目名和官方上游仓库路径保持不变，便于后续合并官方更新；网页品牌和主题资源由本仓库定制层维护。
