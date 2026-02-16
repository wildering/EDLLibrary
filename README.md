# EDLLib

一个基于 .NET 的 Qualcomm EDL（Sahara/Firehose）刷写库，面向串口下的设备识别、程序员下载、分区读写、稀疏镜像写入与 patch 应用。

当前项目文件名为 `Loader.csproj`，构建产物为 `Loader.dll`（`netstandard2.0`）。

## 功能概览

- Sahara 握手与 programmer 下载（支持 `string` 路径或 `Stream`）。
- Firehose 配置（`ufs` / `emmc`）与 ACK 响应解析。
- 分区读写：`WriteFile(...)` 自动识别 raw/sparse，`Read(...)` 读取分区，`Erase(...)` 擦除范围。
- Patch 应用：`ApplyPatches(...)` / `ApplyPatchesToDevice(...)`（匹配 `patch*.xml`）。
- 认证相关：`GetBlob()`、`SendSignature(...)`、`BypassSendSig()`。
- 进度事件：`ProgressManager.ProgressUpdated`。

## 目录结构

- `Flash.cs`：主入口 API（单例 `Flash.Instance`）。
- `code/Utility/Comm.cs`：串口读写、命令发送、ACK/错误解析。
- `code/Utility/FileTransfer.cs`：大文件传输、sparse 解析、读写流程。
- `code/Utility/ProgressManager.cs`：进度状态和事件。
- `code/module/ptanalyzer.cs`：GPT 分区表解析工具。

## 环境要求

- Windows（依赖串口 `System.IO.Ports`）。
- .NET SDK（已验证 `9.0.310` 可构建）。
- 设备已进入 Qualcomm EDL 模式并可通过 `COMx` 访问。

## 构建

```powershell
dotnet build Loader.csproj -c Release
```

输出：

- `bin/Release/netstandard2.0/Loader.dll`

## 快速开始

```csharp
using System;
using System.Threading;
using Loader;
using Loader.code.Utility;

// 可选：设置日志用户名（日志文件在系统临时目录）
Loader.code.Utility.AppContext.Username = Environment.UserName;

var flash = Flash.Instance;
flash.Initialize(portName: "COM5", storagetype: "ufs"); // 或 "emmc"
flash.verbose = false;
flash.RegisterPort();

ProgressManager.ProgressUpdated += (_, e) =>
{
    Console.WriteLine($"Progress={e.Progress:P2}, {e.Processed}/{e.TotalSize}, status={e.Status}");
};

try
{
    // 1) 检测当前模式（可能返回 "Sahara ..." 或 "Firehose"）
    Console.WriteLine(flash.GetModem());

    // 2) 下载 programmer（Sahara）
    bool ok = await flash.Sahara(@"C:\fw\prog_firehose_ddr.elf");
    if (!ok) throw new Exception("Sahara 下载失败");

    // 3) Firehose 配置
    string cfg = flash.ConfigureDDR();
    if (cfg == "needsig")
    {
        // 方案 A：自行签名
        // string blob = flash.GetBlob();
        // string sigHex = SignBlob(blob); // 由业务侧实现
        // flash.SendSignature(sigHex);

        // 方案 B：尝试内置签名
        flash.BypassSendSig();
        cfg = flash.ConfigureDDR();
    }
    if (cfg != "success") throw new Exception($"Configure 失败: {cfg}");

    // 4) 写入分区（自动判断 raw/sparse）
    using var cts = new CancellationTokenSource();
    flash.WriteFile(
        filepath: @"C:\fw\boot.img",
        offset: "0",
        start_sector: "65536",
        num_sector: "0",
        physical_partition_number: "0",
        label: "boot",
        token: cts.Token
    );

    // 5) 应用 patch*.xml（可选）
    flash.ApplyPatches(@"C:\fw");

    // 6) 重启设备（可选：Reset() 复位到 EDL）
    flash.Reboot();
}
finally
{
    flash.Close();
}
```

## 常用 API

- `Initialize(string portName, string storagetype)`：初始化端口和存储类型（`ufs`/`emmc`）。
- `RegisterPort()`：打开并配置串口（9600 波特率）。
- `Sahara<T>(T programmerFile)`：下载 programmer 并切换到 Firehose。
- `ConfigureDDR()`：发送 Firehose configure，返回 `success` / `needsig` / `failed`。
- `WriteFile(...)`：写镜像（自动 raw/sparse）。
- `Read(string start_sector, int num_partition_sectors, int physical_partition_number, string outputfilepath)`：读取分区到文件。
- `Erase(string start_sector, int num_partition_sectors, int physical_partition_number)`：擦除范围。
- `ApplyPatches(string swPath)`：按 `patch[0-9]+.xml` 扫描并应用补丁。
- `Reset()`：重置到 EDL。
- `Reboot()`：正常重启。

## GPT 读取与解析（可选）

```csharp
using Loader.code.module;

flash.Read("0", 34, 0, @"D:\dump\gpt_main0.bin");
string result = PtAnalyzer.Start(@"D:\dump\gpt_main0.bin", "emmc"); // 或 "ufs"
Console.WriteLine(result);
```

也可以直接调用 `Readpartitiontable()` 自动导出 GPT 文件到：

- `tool/edl/gpt/`

## 日志与进度

- 日志：默认写入系统临时目录，文件名格式：`{Username}@{AppStartTime}.log`。
- 进度：通过 `ProgressManager.ProgressUpdated` 事件订阅。

## 注意事项

- 刷写操作有高风险，参数（起始扇区、分区号、镜像文件）错误可能导致设备无法启动。
- `WriteFile` / `Read` / `Erase` 前请确保 `Sahara + ConfigureDDR` 已成功。
- 认证机型需先完成签名流程，否则 `ConfigureDDR()` 可能返回 `needsig`。
