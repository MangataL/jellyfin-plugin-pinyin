# Jellyfin Plugin Pinyin

让电影和剧集按中文读音排列，保留中文显示标题、文件名和单集顺序。适用于 Jellyfin Server 12.4，基于 .NET 10。插件在服务器内离线运行，无需额外容器、API 密钥或外部拼音服务。

| 片名 | 全拼 | 首字母 |
| --- | --- | --- |
| 流浪地球 | liulangdiqiu | lldq |
| 重庆森林 | chongqingsenlin | cqsl |

## 安装

1. 在 Jellyfin 控制台打开「插件 → 存储库」，添加名为 Pinyin 的仓库，地址见下方。
2. 在插件目录安装 Pinyin，重启 Jellyfin。
3. 打开「我的插件 → Pinyin」，勾选要处理的媒体库并保存。默认没有选中任何库。
4. 在「计划任务 → Pinyin」运行「补全拼音排序」，或等待新条目入库。首次使用建议先选一个小库。

```text
https://github.com/MangataL/jellyfin-plugin-pinyin/releases/latest/download/manifest.json
```

也可从 [Releases](https://github.com/MangataL/jellyfin-plugin-pinyin/releases/latest) 下载插件 ZIP，核对 SHA256SUMS，解压至 Jellyfin 插件目录下独立的版本文件夹（例如官方 Docker 镜像中的 `/config/plugins/Pinyin_1.0.0.0/`），然后重启。不要同时放入多个版本。

## 使用与保护

- 支持 Movie 和 Series。自动处理会等待约 5 秒合并同一条目的连续更新。计算结果与现有排序值相同时不会重复写入。
- 默认生成小写全拼，最长 50 个 Unicode 码点。可切换首字母，默认跳过不含汉字的标题。检测范围为 U+3400 至 U+9FFF，生僻字和多音字请核对。
- 词典每行一个词，等号右侧每字一个无声调音节，空格分隔，ü 写成 v。长词优先。示例如下。

```text
重庆=chong qing
音乐=yin yue
长安=chang an
```

- 默认保留已有排序值，包括其他工具生成的值。只有插件自己写入且未被改动的值会随片名更新。锁定条目或锁定名称会跳过。没有历史记录时，无法区分手工值和其他工具写入的值。
- 先停止旧排序工具，避免两个程序交替修改同一条目。建议保留保护选项。**关闭保护后，自动处理和重新生成可能覆盖手工排序。** 更改仅通过 Jellyfin 的媒体库接口写入。若启用 NFO 保存，服务器可能同步元数据。
- 仅提供排序，不改原始标题、不建立拼音搜索索引。客户端应选择按名称排序。

## 计划任务

| 任务 | 范围 |
| --- | --- |
| 补全拼音排序 | 只补空值，不覆盖已有排序 |
| 重新生成拼音排序 | 按新模式或词典重算，遵循保护设置 |
| 恢复原排序标题并暂停插件 | 仅恢复选中库内有记录且未被他人修改的值，同时关闭插件总开关 |

任务默认手动运行，可自行设置触发器。恢复后需手动重新启用。恢复范围按当前勾选的媒体库确定，保护锁定项。卸载前如需撤销更改，请先运行恢复并核对结果。卸载插件本身不会还原排序。修改历史按条目 ID 保存在 Jellyfin 数据目录的 `pinyin-history/` 中，随数据库一起备份。条目被删除重建后 ID 可能变化。

## 构建和验证

```sh
dotnet restore src --locked-mode
dotnet build src -c Release --no-restore
dotnet run --project tests -c Release
python3 scripts/package.py
```

安装包、仓库清单和校验值生成在 `dist/`。可选运行 `python3 tests/integration.py`，需要 Python 3.10+ 和 Docker。测试会启动一个网络隔离的临时 Jellyfin 12.4 实例，用合成样例检查自动写入、库范围、改名、手工保护、重建和恢复。不会挂载本机媒体库。

发布新版本时，更新项目版本和必要的 SDK 引用，推送同名 Git 标签（例如 `v1.0.1.0`）。GitHub Actions 构建、测试并发布安装包，最新发布的清单指向该版本。

拼音转换使用 [ToolGood.Words.Pinyin](https://github.com/toolgood/ToolGood.Words.Pinyin)，许可证随包附带。
