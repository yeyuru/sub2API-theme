# 星轨漫游主题

这是一个基于 [Sub2API](https://github.com/Wei-Shaw/sub2api) 的网页主题定制版。
本仓库主要提供“星轨漫游”的页面样式、图片、图标和 Docker 部署适配；核心网关、认证、数据库和业务功能仍来自 Sub2API。

## 快速部署

### Windows Docker Desktop

在项目根目录打开 PowerShell：

~~~powershell
Set-Location .\deploy
Copy-Item .env.unified.example .env
notepad .env

New-Item -ItemType Directory -Force .\data, .\postgres_data, .\redis_data | Out-Null
docker compose -f .\docker-compose.local.yml -f .\docker-compose.unified.yml config --quiet
docker compose -f .\docker-compose.local.yml -f .\docker-compose.unified.yml up -d --build
docker compose -f .\docker-compose.local.yml -f .\docker-compose.unified.yml ps
~~~

打开浏览器访问：

    http://127.0.0.1:18473

### Linux Docker

~~~bash
cd sub2API-theme/deploy
cp .env.unified.example .env
chmod 600 .env
mkdir -p data postgres_data redis_data
编辑 .env 后执行：
docker compose -f docker-compose.local.yml -f docker-compose.unified.yml config --quiet
docker compose -f docker-compose.local.yml -f docker-compose.unified.yml up -d --build
docker compose -f docker-compose.local.yml -f docker-compose.unified.yml ps
~~~

## 必要配置

复制 .env.unified.example 为 .env 后，至少修改以下内容：

- POSTGRES_PASSWORD：数据库密码。
- ADMIN_EMAIL：首次初始化使用的管理员邮箱。
- ADMIN_PASSWORD：首次初始化使用的管理员密码。
- JWT_SECRET：长度不少于 32 字节的随机值。
- TOTP_ENCRYPTION_KEY：64 位十六进制随机值。
- RUN_MODE：保持为 standard。
- SERVER_PORT：默认 18473。

本机使用建议设置 BIND_HOST=127.0.0.1。需要通过局域网或域名访问时再使用 0.0.0.0，并自行配置防火墙和 HTTPS。

PostgreSQL 和 Redis 只供 Docker 内部服务使用，不要把数据库端口和 Redis 端口暴露到公网。

## 更新主题

拉取新的主题代码后，在 deploy 目录重新构建：

~~~bash
docker compose -f docker-compose.local.yml -f docker-compose.unified.yml up -d --build
~~~

主题入口由统一 Compose 配置提供。不要只启动单独的基础 Compose 文件，否则可能看不到主题页面。

如果页面仍显示旧样式，请先使用浏览器强制刷新，再检查容器日志：

~~~bash
docker compose -f docker-compose.local.yml -f docker-compose.unified.yml logs --tail=200 sub2api-theme sub2api
~~~

## 停止、重启和日志

~~~bash
docker compose -f docker-compose.local.yml -f docker-compose.unified.yml stop
docker compose -f docker-compose.local.yml -f docker-compose.unified.yml restart
docker compose -f docker-compose.local.yml -f docker-compose.unified.yml logs -f
~~~

数据默认保存在 deploy/data、deploy/postgres_data 和 deploy/redis_data。删除这些目录会删除本地数据，请先备份。

## Windows 桌面启动器

tools/sub2api-desktop/publish/Sub2API.Desktop.exe 是 Docker Compose 启动器。
它可以帮助启动、停止、重启和诊断服务，但仍需要先安装并运行 Docker Desktop。

## 上游与许可

本项目不是独立的 AI 网关实现，只是 Sub2API 的主题定制版。
使用、修改或再发布时，请同时遵守上游 Sub2API 的许可证、版权声明以及仓库中的相关许可文件。
主题资源说明见 frontend/public/assets/theme/STAR_ROUTE_ASSETS.md 和 NOTICE.md。

上游项目：https://github.com/Wei-Shaw/sub2api