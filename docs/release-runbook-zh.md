# Universal Squeaker 发布流程

[正式版本历史](https://github.com/Coahuilite/UniversalSqueaker/releases) · [按版本查证据](archive/README.md) · [构建参数](build-and-debug.md) · [隐私检查](push-privacy-gate.md)

## 文案只维护 Markdown

工坊简介分别维护[简体中文](workshop/description.zh-CN.md)和[英文](workshop/description.md)。保留玩家上手、声音包、作者主页、项目和问题反馈入口。游戏里的简介由 `About/About.xml` 单独提供。

发布说明写在工作区外或忽略目录中的一份 Markdown 草稿里。以 [0.8.1](https://github.com/Coahuilite/UniversalSqueaker/releases/tag/v0.8.1) 为例，首行标题含独立版本号，正文分 `## English` 和 `## 中文` 两节。每种语言用常规三级标题区分更新和安装说明。

- 更新日志提取 `What's new`、`Changes`、`Fixes`、`Improvements`、`New features` 和对应的「更新内容」「新增功能」「问题修复」「改进」「修复」等章节。保留 0.8.1 首发稿的标题兼容。安装、下载和其他章节仅保留在完整说明中，检查终端列出的跳过项。
- 支持一至三级标题、段落、换行、粗体、斜体、HTTPS 链接、平级列表和分隔线。行内代码保留内容。图片、HTML、表格或嵌套列表等不支持的内容会中止转换。生成后检查实际措辞和断行。
- 各自先生成单语 BBCode，最后按中文、分隔线、英文拼接。相同的工坊一级标题只显示一次。Steam 分语言编辑时用单语文件，需要一次粘贴时用合版。工坊简介未变时只取更新日志。正式版本历史只维护在 GitHub Releases。

## 正式信任与离线签名

**当前源码未配置正式公钥，正式打包与发布会停止。** 开发构建见[本地签名与版本选择](build-and-debug.md#development-signing-and-version-selection)。开发密钥只供同一用户下的联调，不能用于正式包。

1. 由负责人分别保管离线主、备私钥，明确恢复与轮换责任。将经过审阅的两份独立 P-256 公钥以 SPKI DER 的标准 Base64 写入 [repo.config.json](../scripts/repo.config.json) 的 `release.frameworkKeys.primary` 和 `release.frameworkKeys.backup`。Bootstrap 将公钥和 `release` 渠道编入程序集。更换信任根需要更新所有可能先加载的 Bootstrap。玩家目录不提供信任配置。
2. 用待发布的干净提交、同一 SDK、游戏引用和依赖构建待签 Framework。产品版本、Framework 版本和引导协议分别由 [Directory.Build.props](../Directory.Build.props) 中的 `UsVersion`、`UsFrameworkVersion`、`UsBootstrapProtocol` 决定。正式构建使用源码声明的版本，禁止传开发参数 `--framework-version`。
3. 核对最终 `UniversalSqueaker.Framework.dll` 的 SHA-256。签名负责人对候选记录签署一次，保留原始签名和构建时刻。嵌入宿主复制候选时不得重新生成时间或签名。
4. 将仅含 `Candidate` 的已签 `UsFramework` XML 交给打包负责人，放在仓库以外。正式打包会重建镜像、核对摘要并验签。若构建字节变化，先查明原因，重新审阅并签署。私钥不得进入源码、参数、日志、上传端或交付包。

待签构建可在完成公钥审阅后用以下命令生成。每条构建命令都要成功才能继续。`$rw17` 指向[游戏引用目录](build-and-debug.md#build-the-official-mod-and-the-embedded-payload)。

```powershell
$keys = (Get-Content -Raw scripts/repo.config.json | ConvertFrom-Json).release.frameworkKeys
if (!$keys.primary -or !$keys.backup) { throw 'Release public keys are missing.' }
$common = @('-c', 'Release', '--disable-build-servers', '-p:UsRimWorldTarget=RimWorld17', "-p:RimWorld17Dir=$rw17")
dotnet build Source/UniversalSqueaker.Hosting @common "-p:UsPrimarySpki=$($keys.primary)" "-p:UsBackupSpki=$($keys.backup)" -p:UsTrustChannel=release
if ($LASTEXITCODE) { throw 'Bootstrap build failed.' }
dotnet build Source/UniversalSqueaker.Kernel @common -p:BuildProjectReferences=false -p:UsReleasePackage=true
if ($LASTEXITCODE) { throw 'Framework build failed.' }
(Get-FileHash -Algorithm SHA256 dist/build/kernel/Release/RimWorld17/UniversalSqueaker.Framework.dll).Hash.ToLowerInvariant()
```

[签名编码](../scripts/engine/framework-signing.mjs)使用无 BOM 的 UTF-8，每行以 LF 结束，最后一行也保留 LF。按下列顺序写入实际值，大括号不入签名。

```text
UniversalSqueaker.Framework/1
RimWorld17
1
{version}
{buildTimeUtc}
{keyId}
{sha256}
```

`version` 为三段 Framework 版本，`buildTimeUtc` 为整秒 UTC 时间 `yyyy-MM-ddTHH:mm:ssZ`，`keyId` 为 `primary` 或 `backup`，摘要为小写十六进制。使用 ECDSA P-256 和 SHA-256，签名按 IEEE P1363 固定宽度编码后转标准 Base64。签署的字段与 [Manifest.xml](development/specification/p0-2.md#目录和清单) 中的字段逐项相同。

```xml
<UsFramework>
  <Candidate target="RimWorld17" protocol="1" version="{version}" buildTimeUtc="{buildTimeUtc}" keyId="{keyId}" sha256="{sha256}" signature="{signature}"/>
</UsFramework>
```

## 本地准备

在干净的版本分支上用 PowerShell 7、Node 24、.NET 10 和本机游戏引用执行。首次或锁文件变化时安装文案转换依赖。普通离线验证和单独打包不需要安装它。

```powershell
$env:US_RELEASE_FRAMEWORK_MANIFEST = (Resolve-Path -LiteralPath $signedManifest -ErrorAction Stop).Path
npm.cmd ci --prefix scripts --ignore-scripts
node scripts/release.mjs prepare --version $version --notes $notes --rimworld17-dir $rw17
```

`$signedManifest` 指向仓库外的已签 XML。`$version` 填稳定版号，不带 v。`$notes` 指向双语草稿，`$rw17` 见[游戏引用要求](build-and-debug.md#build-the-official-mod-and-the-embedded-payload)。每次使用新的 `dist/release-*/` 目录。仅使用成功结束并有 `Delivery.json` 的交付目录。

| Delivery 下的文件 | 用途 |
| --- | --- |
| `GitHub/` | 玩家 ZIP 和嵌入框架 ZIP |
| `Steam/UniversalSqueaker/` | 纯净正式目录，另行复制到本地上传位置 |
| `Workshop/` | Description、Changelog 的中英文单语版及各自合版 |
| `Release.md` | 完整 GitHub 说明 |
| `Delivery.json` | 版本、源码、构建提交、文件摘要、告警和演练标记，仅本地使用 |

现有检查和正式打包共用同一批产物。Gate 37 引用嵌入包的 Bootstrap 并将同包 SDK 源码编入外部示例。编译后再次核对嵌入包，并从实际的 `Example.Worker.dll` 读回依赖，确认跨 US 边界只引用 `UniversalSqueaker.Bootstrap` 的 `1.0.0.0`。兼容性验收仍需保留先前编译的宿主。签名只覆盖候选记录及其绑定的 Framework 摘要。发布前还要核对完整目录和两个 ZIP。

| 位置 | 核对内容 |
| --- | --- |
| 玩家包与嵌入包 | `1.7/Assemblies/UniversalSqueaker.Bootstrap.dll`、`1.7/UsFramework/UniversalSqueaker.Framework.dll` 字节分别一致。两份 `1.7/UsFramework/Manifest.xml` 的 `Candidate` 完全相同。 |
| 玩家包 | 清单另有官方 `Requirement`。正式入口 `1.7/Assemblies/UniversalSqueaker.dll` 的 `AssemblyInformationalVersion` 必须匹配产品版本和源提交的完整哈希。检查 About、Common、`LICENSE` 和 `version.txt`，Steam 标记为 `build=steam`，玩家 ZIP 标记为 `build=github`。 |
| 嵌入包 | 清单仅含 `Candidate`。根目录有 `LICENSE`、`framework-sdk-zh.md` 和 `SDK/`。按[打包清单](../scripts/pack-dev.mjs)核对源码，包含 `UsConfigFormat.cs` 与 `UsAtomicConfigFile.cs`。宿主按实际包 ID 和版本范围补入自己的需求。 |

确认无旧 Hosting、Authoring、Kernel、VF1、额外 DLL 或工坊身份文件。若显示 `[REVIEW]`，先检查告警，自动发布会拒绝带告警的批次。不得通过修改收据放行。

按实际改动选择实机路径。身份、加载或宿主变动要看真实订阅和本地副本共存，配置变动要看旧设置和重启读回，文案与美术变动看实际显示。保留[原生候选检查范围](archive/0.8/evidence.md#原生-p1-候选收尾)，核对[外部作者接入](voice-packs-zh.md#组装-worker)、许可、依赖、候选拒绝及恢复路径。自动检查不能证明听感。

## GitHub 发布与 Steam 人工上传

仅在获得对应版本的推送、PR、合并、标签及正式发布授权后使用以下入口。`$delivery` 是本次准备输出的完整 `Delivery` 目录。先检查目标版本和发布说明。不要用历史材料执行发布。

```powershell
node scripts/release.mjs publish --version $version --from $delivery
```

使用已登录的 GitHub CLI 和对应仓库的 origin。入口核对分支、提交、文件摘要和隐私检查，推送版本分支，创建或复用同一提交的 PR，等待必需检查，压缩合入 main。核对文件树相同后，标签指向受审的版本分支提交。核实草稿附件摘要和正文后发布正式版，回下载并核对。已有标签只核验，已存在的附件不覆盖。检查还未登记、分支需要同步、网络中断或草稿不完整时，先看远端状态再继续。源提交变化后重新准备。

Steam 由维护者使用 RimWorld 手动上传。更新既有条目时仅在单独的本地上传副本保留原工坊身份。不要混入旧 DLL、工坊文案、收据或框架 ZIP。提交前核对条目、版本与可见性，上传后查看工坊正文、改动说明和实际订阅结果。上传成功与公开可见分别确认。

## 已发布版本的只读演练

**历史版本须在对应源码版本的检出目录里，用当时的脚本和依赖重放。** 例如 0.8.1 的交付仍使用 Hosting、Authoring、Kernel 与旧清单。新脚本只核验匹配当前源码和正式信任根的交付。以下命令供保留对应发布工具的历史检出使用。

```powershell
node scripts/release.mjs replay --version 0.8.1 --delivery-dir $originalBuild
```

`$originalBuild` 是原打包输出根目录，包含两个 ZIP 和 `steam/UniversalSqueaker/`。本地须有对应标签和构建提交。演练读取 GitHub Release 正文，使用该检出目录中的工坊 Markdown，核对原包并下载公开附件到新的 `dist/replay-*/`。不会推送、修改 Release 或操作 Steam。演练目录不可交给 publish。生成的更新日志是从公开说明重新提炼的草稿，工坊历史上的手工分条和措辞以实际页面为准。
