# 邮迹 MailTrace

支持多所学校的 Windows 校园邮箱客户端。使用现有邮箱收发邮件，在本机查看发件记录，并可选择在邮件中的远程图片首次加载时收到桌面通知。

[**直接下载 MailTrace.exe**](https://github.com/xmhhhh82/MailTrace/releases/latest/download/MailTrace.exe)　·　[完整运行包](https://github.com/xmhhhh82/MailTrace/releases/latest/download/MailTrace-Windows-x64.zip)　·　[全部版本与校验值](https://github.com/xmhhhh82/MailTrace/releases)

**Windows x64** · **.NET Framework 4.8** · **C# / WPF** · **非学校官方产品**

[快速开始](#快速开始) · [打开提醒](#打开提醒) · [从源码构建](#从源码构建) · [数据与隐私](#数据与隐私) · [常见问题](#常见问题)

![邮迹的邮箱登录界面，左侧为写信、收件箱、发件记录与设置入口](docs/Account.png)

## 快速开始

1. 下载 **MailTrace.exe**，保存到 D 盘可写目录，例如 `D:\Apps\MailTrace\`。无需安装。也可下载 Windows ZIP 并解压，里面另附使用说明和许可文件。
2. 双击启动。输入完整邮箱地址后，程序会按邮箱后缀填写已知学校的配置。没有匹配时，请按学校信息中心的说明输入收发信服务器、端口和加密方式。
3. 点击「测试连接」检查 TLS。该操作不提交账号和密码。核对服务器后填写客户端密码或授权码，点击「登录邮箱」。登录名留空时使用完整邮箱，学校要求学号或独立用户名时单独填写。
4. 初次试用建议先普通发信。选择「写邮件」，填写一位收件人、主题和正文，**取消勾选「首次加载邮件图片时提醒我」**，核对附件后发送。
5. 打开「发件记录」查看服务器是否接受了邮件。需要提醒时，再按下一节配置。

程序目前未做代码签名。请使用可信来源的发行包，并核对发布者提供的 SHA-256。完整操作说明见 [使用说明](使用说明.txt)。

| 功能 | 当前行为 |
| --- | --- |
| 邮箱登录 | 按地址自动匹配四校六个邮箱后缀，支持手动配置，单次登录一个账号 |
| 收件箱 | 只读预览最近 25 封邮件的文字，不加载外部图片 |
| 写邮件 | 每封一个收件地址，可添加多个附件，合计上限 20 MB |
| 发件记录 | 记录本机提交的邮件。服务器接受不保证最终送达，程序不主动写入服务器的「已发送」文件夹 |
| 桌面提醒 | 同一封邮件仅首次检测到图片请求时通知，可用「测试桌面通知」检查 Windows 设置 |

<details>
<summary>查看写信界面</summary>

![写信界面，包含收件人、主题、附件和提醒开关](docs/Write.png)

</details>

## 学校与服务器

点击校名可查看学校官方说明。预设均使用 SSL/TLS，学校修改配置后可以在登录页手动更正。

| 学校 | 自动匹配的邮箱域名 | SMTP 发信 | IMAP 收信 |
| --- | --- | --- | --- |
| [华中农业大学](https://center.hzau.edu.cn/info/1072/2897.htm) | `webmail.hzau.edu.cn`、`mail.hzau.edu.cn` | 与邮箱域名相同，465 | 与邮箱域名相同，993 |
| [北京大学](https://its.pku.edu.cn/service_1_mail.jsp) | `pku.edu.cn` | `smtp.pku.edu.cn`，465 | `imap.pku.edu.cn`，993 |
| [中国科学技术大学](https://mail.ustc.edu.cn/coremail/help/index.jsp) | `ustc.edu.cn`、`mail.ustc.edu.cn` | `mail.ustc.edu.cn`，465 | `mail.ustc.edu.cn`，993 |
| [浙江大学](https://itc.zju.edu.cn/90691/list.htm) | `zju.edu.cn` | `smtp.zju.edu.cn`，994 | `imap.zju.edu.cn`，993 |

其他学校没有邮箱后缀限制。服务器栏只填域名，收发信可分别选择 SSL/TLS 或强制 STARTTLS。手动配置首次登录前会显示凭据的接收服务器，请按学校提供的信息核实。收发信均认证成功后，程序按邮箱地址加密保存服务器设置和登录名，下一次输入该邮箱时自动恢复。「恢复预设」可重填默认参数。

仅适用于允许第三方客户端使用密码或授权码登录的邮箱，SMTP 和 IMAP 共用一组凭据。暂不支持仅开放 OAuth、统一身份认证网页跳转或明文连接的系统。连接测试成功仅说明 TLS 可用，实际登录取决于学校政策和账号权限。

## 打开提醒

**「可能已打开」仅说明服务器收到了一次图片请求。** 安全扫描、自动预加载、转发或发件人自己预览都可能触发它。反过来，屏蔽图片或只看纯文本时，即使读过邮件也可能没有信号。请勿把它当作签收凭证。

程序不会发送标准已读回执请求。收件方客户端仍可能提示、代理或阻止外部图片。只在有权记录这类事件、已作适当告知并取得必要许可的场景下启用。普通发信无需任何 Cloudflare 服务。

| 模式 | 如何使用 | 退出程序后 |
| --- | --- | --- |
| 普通发送 | 在写信页取消提醒勾选 | 无打开信号 |
| 临时连接 | 在「打开提醒」选择「开启临时连接」，等待公网验证通过后写信 | 原临时地址失效，后续重新连接不会恢复旧地址 |
| 固定连接 | 配置自己的 Worker、D1 和服务密钥，验证后发信 | 服务可继续记录，程序重启后补查，离线时不会收到实时弹窗 |

单文件发行版内置经过 SHA-256 核验的 cloudflared，首次使用临时连接时会将该工具释放到程序旁的 `tools` 目录。临时模式使用 [Cloudflare Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/) 转发图片和健康检查请求，适合短时测试。请保持电脑联网、程序最小化运行。要验证提醒，可给自己控制的另一个邮箱发信，并在另一个邮件客户端允许加载外部图片。

<details>
<summary>固定服务配置与提醒界面</summary>

![提醒设置中的临时连接和固定连接](docs/Relay.png)

1. 使用自己的 Cloudflare 账号创建 Worker，部署 [src/worker.mjs](src/worker.mjs) 中的模块代码。
2. 创建一个空的 [D1 数据库](https://developers.cloudflare.com/d1/)，将其作为 `DB` 绑定到 Worker。
3. 新增名为 `KEY` 的 **Secret**，使用密码管理器生成至少 40 位随机字母数字串。客户端支持 32–128 位字母、数字、下划线和连字符。不要复用邮箱密码。
4. 配置每日定时触发器，例如 `0 2 * * *`，清理超过 30 天的记录。确认服务日志、访问控制和用量设置。
5. 在客户端填写 Worker 的 HTTPS 根地址和相同的服务密钥，点击「验证并保存」。第一次验证会创建数据库表。

客户端每分钟查询一次最近 30 天发出的待确认邮件。固定服务只记录随机邮件标识和首次请求时间。更换域名或密钥可能影响已发出的链接。请勿向不受信任的服务提交密钥。

</details>

## 从源码构建

在 Windows x64 的 **D 盘**检出源码。需要 .NET Framework 4.8、PowerShell、Python 3.10 或更高版本和 `curl.exe`。下方命令从仓库根目录运行，示例使用 `python`，也可替换为本机的 Python 解释器路径。

```powershell
python -B .\src\deps.py --with-tunnel
.\src\build.ps1
```

- 依赖脚本按 [版本和校验清单](src/deps.lock.json) 还原 NuGet 包，并验证 SHA-256。在干净的源码目录中，使用 `--with-tunnel` 可将临时连接组件一并打包。只用普通发信或固定服务时可以省略此参数。
- 构建脚本调用系统的 .NET Framework C# 编译器，输出根目录下的 `MailTrace.exe`，并使用模拟邮件执行本机自检。再次编译前请先关闭同目录中运行的程序。
- 自检结果位于 `build\result.txt`，测试使用独立的 `build\test` 目录。默认不登录邮箱、不发送邮件，也不会开启公网隧道。
- 可选的 Worker 测试需要带有 `node:sqlite` 的 Node.js 环境。已在 Node.js 22.18.0 上验证。先完成上面的自检，再运行以下命令。

```powershell
node .\src\test-worker.mjs
```

### 项目结构

| 文件 | 用途 |
| --- | --- |
| [src/main.xaml](src/main.xaml) · [src/app.cs](src/app.cs) | 客户端界面、邮件收发、加密存储和桌面通知 |
| [src/servers.cs](src/servers.cs) | 校园邮箱预设、服务器参数检查、TLS 选择 |
| [src/relay.cs](src/relay.cs) | 图片请求处理、临时连接和固定服务查询 |
| [src/worker.mjs](src/worker.mjs) · [src/test-worker.mjs](src/test-worker.mjs) | 可选的固定服务与本地模拟测试 |
| [src/deps.py](src/deps.py) · [src/build.ps1](src/build.ps1) | 还原依赖、编译与离线自检 |
| [src/check-public.cs](src/check-public.cs) | 单独的公网连通性测试源码，编译运行后会临时公开测试图片接口，不属于默认自检 |

## 数据与隐私

- 邮箱密码只在当前会话使用。程序目录的 `data\` 保存发件人、收件人、主题、时间、随机标识及登录名、邮箱服务器设置和固定服务配置，使用 Windows 当前用户的 DPAPI 保护。同一 Windows 用户可以查看本地历史，退出邮箱不会删除记录。
- 应用不主动保存收件方 IP、位置或设备信息。转发服务和托管平台仍可能处理网络元数据。Windows 也可能保留桌面通知历史。
- 不要提交 `data\`、`build\`、真实邮件、服务密钥、日志或带个人信息的截图。仓库中的界面图使用空白测试数据。

## 常见问题

**登录失败怎么办？** 使用完整邮箱地址，确认第三方客户端登录权限及独立密码。请按学校官方说明核对服务器、端口、登录名和加密方式。若仅收信失败，可退出当前账号后纠正 IMAP 参数。

**出现 429 怎么办？** 临时服务正在限流，请稍后重试。也可改用自己的固定服务，或取消提醒勾选，直接发出普通邮件。

**为什么没有弹窗？** 点击「测试桌面通知」，检查 Windows 通知与勿扰设置。再核对发信时是否已启用提醒、临时连接是否仍在线。发件记录中没有信号时，无法据此判断收件人是否读过邮件。

## 第三方组件

邮件处理使用 MailKit 和 MimeKit.Core，临时连接使用 cloudflared。版本和来源见 [组件来源](组件来源.txt)，各组件的许可及声明见 [licenses](licenses/)。这些许可仅适用于对应的第三方组件。

