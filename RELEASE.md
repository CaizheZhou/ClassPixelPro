# 发布流程

本文档记录 ClassPixelPro 的完整发版流程。以后每次发版都照此执行，避免踩坑。

> **2026-11-28 起为单仓库发布**：代码、CHANGELOG、构建 workflow、GitHub Release 全部在本仓库
> （`CaizheZhou/ClassPixelPro`）闭环。原公开构建仓库 `CaizheZhou/ClassPixelPro-Releases` 已归档，
> 其 88 个 Release 与资产已完整迁移至本仓库，网站后台分发记录的下载链接也已切换到本仓。

## 一、仓库结构（单仓库 + 官网）

| 仓库/目录 | 作用 | 远端 |
|---|---|---|
| `ClassPixelPro/`（本仓库，公开） | 客户端源码 + CHANGELOG + 发布 workflow | `CaizheZhou/ClassPixelPro` |
| `website/`（本地目录） | 官网前端 + 云函数 | 本地 edgeone CLI 部署 |

**关键认知**：
- 打 tag（`2.*`）会自动触发本仓库的 `.github/workflows/build-and-release.yml`：构建 → 发 GitHub Release → 调官网 API 登记分发记录。
- 更新日志（release notes）的权威来源是**本仓库根目录的 `CHANGELOG.md`**。
- 也可以在 Actions 页手动 `workflow_dispatch`（填 `tag_name`）重发任意版本。

## 二、版本号规范

格式 `主版本.X.Y.Z`（见 `VERSION_CONVENTION.md`）：

- 主版本恒为 **2**
- X：重大更新
- Y：功能新增
- Z：Bug 修复 / 已有功能改动

## 三、发版步骤

### 1. 写更新日志

在本仓库根目录 `CHANGELOG.md` **顶部**添加段落，格式：

```markdown
## [2.2.5.0]

### ✨ 新功能

- **功能名**：描述

### 🐛 Bug 修复

- **修复 xxx**：描述

### 🔧 内部改进

- 描述
```

注意：
- 版本段落是 `## [版本号]`，**不带日期**。
- 分类带 emoji：`✨ 新功能`、`🐛 Bug 修复`、`🔧 内部改进`（还可视情况用 `⚡ 优化` 等）。
- release notes 会按 `## [版本号]` 正则提取该段落；缺失则退化成 `Release <版本>`。

### 2. 提交改动

```powershell
cd ClassPixelPro
git add <改动的文件>
git commit -F <msg-file>          # 建议用消息文件，避免 PowerShell 中文编码问题
```

提交信息遵循 Conventional Commits，scope 见 `doc/Contributing/Scopes.md`（如 `feat(update):`、`ci(release):`）。

### 3. 推送并打 tag

```powershell
cd ClassPixelPro
git tag -a 2.2.5.0 -m "2.2.5.0"
git push https://github.com/CaizheZhou/ClassPixelPro.git master
git push https://github.com/CaizheZhou/ClassPixelPro.git 2.2.5.0
```

注意：
- **必须用直连 URL 推送**（`https://github.com/CaizheZhou/ClassPixelPro.git`）。仓库里配置的 `ghproxy`/`origin` remote 走代理，认证会失败（`Repository not found`）。
- tag push 自动触发本仓库 `build-and-release.yml` → 打包、发 GitHub Release、调官网 API 登记分发记录。

### 4. 监控构建

```powershell
Invoke-RestMethod -Uri "https://api.github.com/repos/CaizheZhou/ClassPixelPro/actions/runs?per_page=3" -Headers @{ "User-Agent"="cursor" }
```

等 `status=completed` 且 `conclusion=success`。

### 5. 部署官网（仅当 website 有改动）

```powershell
cd website
npm run build
edgeone makers deploy
```

注意：
- **`edgeone makers deploy` 不带参数**（在 `website` 目录内执行）。它会把 `dist`（静态）+ `cloud-functions/`（云函数）一起构建并部署。
- **不要传 `dist` 参数**（`edgeone makers deploy dist` 只部署静态资源，会删掉云函数，导致 `/api/*` 全部 404）。
- 需要先 `edgeone login`（或设置 `EDGEONE_PAGES_API_TOKEN`）；`edgeone` 是项目本地依赖，在 `website` 目录内用 `npx edgeone ...`。

### 6. 验证

```powershell
# GitHub Release
curl.exe -s https://api.github.com/repos/CaizheZhou/ClassPixelPro/releases/tags/2.2.5.0

# 官网下载（应 302 到 gh-proxy 加速链接）
curl.exe -s -o NUL -w "%{http_code} %{redirect_url}" https://class.imzcz.cn/api/public/download

# 官网后端健康
curl.exe -s https://class.imzcz.cn/api/health
```

## 四、其他约定

- **Banner 图**：源文件在本仓库 `ClassPixelPro/ClassPixelPro/Assets/BannerMain_App2.png`，release notes 如需插图请引用该文件的本仓 raw 地址（走 `gh-proxy.com` 加速，国内可达）。不要引用已归档的 Releases 仓路径（其图已删，链接已死）。
- **下载链接加速**：分发记录的 `archiveUrl` 自动拼成 `https://gh-proxy.com/https://github.com/CaizheZhou/ClassPixelPro/releases/download/<版本>/<zip>`，在 `build-and-release.yml` 里处理，无需手动。
- **Actions secrets**（本仓库 Settings → Secrets）：`WEBSITE_API_URL` / `WEBSITE_ADMIN_USER` / `WEBSITE_ADMIN_PASS`（官网分发登记用）。跨仓触发的 `PUBLIC_REPO_PAT` 已废弃。

## 五、踩过的坑（务必记住）

1. 更新日志写错位置 → 写**本仓库**根目录 `CHANGELOG.md`（双仓库时代的"公开仓库"已合并进本仓）。
2. 推送用代理 remote 失败 → 用直连 URL push。
3. `edgeone makers deploy dist` 会删云函数 → 用不带参数的 `edgeone makers deploy`。
4. PowerShell 直接 `git commit -m "中文"` 可能乱码 → 用 `git commit -F <utf8 消息文件>`。
