# 净界工具箱上传到 GitHub 的操作说明

## 先注意：哪些文件不能上传

当前工作区里有三类内容不应进入源码仓库：

1. `火绒6.0独立工具带火绒剑BY ittel.cn\`  
   这是第三方工具参考目录，包含第三方 exe、驱动和数据库，不适合再分发。
2. `research\`  
   里面是第三方开源项目参考代码，有自己的许可证；除非单独遵守对应许可证，否则不要一起提交。
3. `dist\`、`绿色版\`、`bin\`、`obj\`、`data\`  
   编译产物、运行数据和安装包不应混在源码仓库中。安装包应上传到 GitHub Releases。
4. `codex-会话记录\`、`*.jsonl`  
   本地会话记录（单个文件 50MB 以上），不要提交。

工作区根目录已经准备好 `.gitignore`，会忽略这些目录。

## 方式一：网页上传（最简单）

1. 登录 GitHub，点击右上角 `+`，选择 `New repository`。
2. 仓库名例如 `JingJieToolbox`，选择 Public 或 Private。
3. **不要勾选** “Add a README file”“Add .gitignore”“Choose a license”，因为本地已经有 README 和 .gitignore。
4. 创建后，在仓库页面选择 `Add file -> Upload files`。
5. 只拖入这些内容：
   - `src`
   - `tests`
   - `installer`
   - `build` 里的 `.ps1` 脚本
   - `docs`
   - `JingJie.sln`
   - `Directory.Build.props`
   - `README.md`
   - `使用说明.txt`
   - `.gitignore`
   - `.gitattributes`
6. 不要拖入火绒参考目录、research、dist、bin、obj、data。
7. 提交后，进入 `Releases -> Draft a new release`，标签填 `v1.0.0`，上传：
   - `dist\JingJieToolbox-Portable-1.0.0.zip`
   - `dist\JingJieToolbox-Setup-1.0.0.exe`
   - `dist\SHA256SUMS.txt`
8. 点击 `Publish release`。

## 方式二：Git 命令行（推荐）

在 GitHub 上先创建一个空仓库，例如：

```text
https://github.com/你的用户名/JingJieToolbox.git
```

然后在本机打开 PowerShell：

```powershell
cd 'E:\AI工作区\Pi\应用开发'

git init -b main
git config user.name "你的 GitHub 用户名"
git config user.email "你的 GitHub 邮箱"

git add .
git status
```

推之前先检查 `git status` 的输出，确认里面没有出现：

- `火绒6.0独立工具带火绒剑BY ittel.cn`
- `research`
- `dist`
- `bin`
- `obj`
- `data`

确认无误后：

```powershell
git commit -m "feat: 净界工具箱 1.0.0"
git remote add origin https://github.com/你的用户名/JingJieToolbox.git
git branch -M main
git push -u origin main
```

如果 GitHub 仓库创建时已经带了 README，第一次 push 可能被拒绝。先执行：

```powershell
git pull --rebase origin main
git push -u origin main
```

## 登录认证

GitHub 现在不接受直接使用账号密码推送代码。推荐任选一种：

1. 安装 GitHub Desktop，登录自己的账号，然后用桌面客户端完成推送。
2. 安装 Git Credential Manager；第一次 `git push` 时浏览器会弹出 GitHub 登录页。
3. 使用 Personal Access Token（PAT）作为 HTTPS 密码。不要把 Token 明文写进远程地址、README 或脚本。

本机当前可用的 Git 是 Codex 内置版本：

```text
C:\Users\Administrator\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe
```

它不是 `E:\software\tool\git` 下的独立工具。以后如果要长期使用 GitHub，建议按你的工具目录规范安装 Git for Windows 到：

```text
E:\software\tool\git\
```

## 安装包放哪里

不要把 exe/zip 放进 Git 源码提交历史里，尤其是每次版本更新都会让仓库膨胀。

正确方式：

- 源码、构建脚本、README 提交到仓库；
- 在 GitHub 的 `Releases` 页面创建版本标签，例如 `v1.0.0`；
- 把绿色版 zip、安装版 exe、SHA256SUMS.txt 作为 Release 附件上传。

## 许可证

如果想公开源码，建议补一个 `LICENSE`。MIT 比较宽松；如果不打算授权他人修改/再分发，就先不添加许可证，或使用更严格的许可证。项目图标、第三方参考材料和第三方源码不要直接混入。

## 当前项目建议

推荐仓库结构：

```text
JingJieToolbox/
├─ src/
├─ tests/
├─ installer/
├─ build/
│  ├─ build.ps1
│  └─ make-icon.ps1
├─ docs/
├─ README.md
├─ 使用说明.txt
├─ JingJie.sln
├─ Directory.Build.props
├─ .gitignore
└─ .gitattributes
```

首次上传完成后，后续版本：

```powershell
git add .
git commit -m "fix: 优化深色模式和文字排版"
git push
```

安装包更新时，重新发布一个 Release 即可，不需要修改源码提交。
