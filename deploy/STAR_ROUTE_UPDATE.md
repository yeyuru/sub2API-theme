# 星轨漫游定制版更新说明

星轨漫游是基于 Sub2API 的主题和本地定制版本。官方仓库更新不会自动覆盖本地主题和扩展功能，但更新方式必须区分“官方二进制更新”和“本地源码重建”。

## 为什么不能直接点击官方在线更新

官方在线更新接口会把运行中的 `sub2api` 二进制替换成官方发行版。定制构建现在会带有 `SUB2API_CUSTOM_BUILD=true`，后端会把自身标记为 `source` 构建，在线替换和回滚接口会拒绝执行，避免新增额度权限、价格路由和主题定制被静默删除。

主题静态资源仍由 `sub2api-theme-init` 按构建指纹持久化到 `deploy/data/theme-dist`。只有主题源码或资源真的变化时才会刷新；单独更新后端不会清空主题。

## 推荐更新流程

在项目目录执行：

```powershell
.\deploy\scripts\Update-StarRouteTheme.ps1
```

如果同时修改了主题图片或 CSS，需要强制刷新主题资源：

```powershell
.\deploy\scripts\Update-StarRouteTheme.ps1 -ForceThemeRefresh
```

脚本会重新构建当前源码、执行应用启动时的数据库迁移、重建后端和主题代理，并等待健康检查。数据目录、PostgreSQL、Redis 和主题持久化目录不会被删除。

## 合并官方 Sub2API 更新

官方源代码合并前先备份数据库和配置，并确保工作区没有未提交定制修改：

```powershell
git fetch origin
git status --short
git diff -- backend frontend deploy
```

合并过程中如果出现冲突，必须先解决并重新执行测试；不要用官方文件直接覆盖 `frontend/src/theme`、`frontend/public/assets/theme`、额度权限接口、主题 Compose 覆盖文件或本说明中列出的定制文件。合并完成后再执行：

```powershell
.\deploy\scripts\Update-StarRouteTheme.ps1
```

如果迁移或健康检查失败，保留当前容器和数据库备份，先查看：

```powershell
docker compose -f deploy/docker-compose.local.yml -f deploy/docker-compose.unified.yml logs --tail 200 sub2api
```

不要执行 `docker compose down -v`，因为这会删除数据库卷。
