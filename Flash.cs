using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using Loader.code.module;
using Loader.code.Utility;

namespace Loader;

public class Flash
{
    public Comm comm = new();
    private static Flash _instance;
    private static readonly object _lockObj = new();
    private readonly int BUFFER_SECTORS = 512; // 增加缓冲区大小从256到512
    public string storageType;
    private int SectorSize;
    public bool verbose;
    private string deviceName;
    public static bool isOpen;
    private Stream portBaseStream;

    
    
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteFile(string filepath,string offset, string start_sector, string num_sector, string physical_partition_number, string label, CancellationToken token)
    {
        // 使用小缓冲区读取魔数
        byte[] buffer = new byte[4];
        
        using (FileStream fs = new FileStream(filepath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan))
        {
            // 读取文件的前4个字节
            fs.Read(buffer, 0, 4);
        }

        uint bufferuint = BitConverter.ToUInt32(buffer, 0);

        // 检查读取的4字节是否等于魔数 3978755898u（十六进制：0xEE2A1B4A）
        if (bufferuint == 3978755898u)
        {
            // 如果是稀疏文件，调用 WriteSparseFileToDevice 方法写入稀疏文件
            WriteSparseFileToDevice(
                filepath,
                offset,
                start_sector,
                num_sector,
                physical_partition_number,
                label,
                token
            );
        }
        else
        {
            // 如果不是稀疏文件，调用 WriteRawFileToDevice 方法写入普通文件
            WriteRawFileToDevice(
                     filepath,
                     offset,
                     start_sector,
                     num_sector,
                     physical_partition_number,
                     label
                 );
        }
    }

    private Flash()
    {
    }

    public static Flash Instance
    {
        get
        {
            if (_instance == null)
            {
                lock (_lockObj)
                {
                    _instance ??= new Flash();
                }
            }
            return _instance;
        }
    }

    /// <summary>
    /// 使用指定参数初始化Flash实例
    /// </summary>
    /// <param name="portName">串口名称</param>
    /// <param name="storageType">存储类型（如"ufs", "emmc"）</param>
    /// <summary>
    public void Initialize(string portName, string storagetype)
    {
        lock (_lockObj)
        {
            deviceName = portName;
            storageType = storagetype;
            SectorSize = storagetype == "ufs" ? 4096 : 512;
            comm.intSectorSize =
                storagetype == "ufs" ? comm.SECTOR_SIZE_UFS : comm.SECTOR_SIZE_EMMC;
        }
    }

    public class SparseFileChecker
    {
        private const uint SPARSE_HEADER_MAGIC = 0xED26FF3A; // 使用正确的无符号整数

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSparseFile(string filePath)
        {
            byte[] headerBytes = new byte[4]; // 只需要读取4字节魔数
            
            using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan))
            {
                if (fs.Read(headerBytes, 0, 4) != 4)
                {
                    return false;
                }
            }

            // 从字节数组中读取魔数
            uint magic = BitConverter.ToUInt32(headerBytes, 0);

            // 检查魔数是否匹配
            return magic == SPARSE_HEADER_MAGIC;
        }
    }

    public void RegisterPort()
    {
        if (comm == null)
        {
            throw new InvalidOperationException("comm is not initialized.");
        }

        comm.serialPort ??= new SerialPort();

        if (!comm.serialPort.IsOpen)
        {
            try
            {
                //关闭基础流
                portBaseStream?.Dispose();
            }
            catch { }
            comm.serialPort.Close();
            comm.serialPort.PortName = deviceName;
            comm.serialPort.BaudRate = 9600;
            comm.serialPort.Parity = Parity.None;
            comm.serialPort.ReadTimeout = 200;
            comm.serialPort.WriteTimeout = 200;
            comm.Open();
            //保存串口基础流,用于重新连接到串口时,关闭基础流
            portBaseStream = comm.serialPort.BaseStream;
        }
        else
        {
            return;
        }
    }

    public async Task<bool> Sahara<T>(T programmerFile)
    {
        try
        {
            Stream programmerStream;
            if (programmerFile is string filePath)
            {
                const int bufferSize = 4194304; // 增加到4MB缓冲区以提高性能
                programmerStream = new BufferedStream(
                    new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize, FileOptions.SequentialScan | FileOptions.Asynchronous),
                    bufferSize
                );
            }
            else
            {
                programmerStream = programmerFile is Stream stream
                    ? stream
                    : throw new ArgumentException("Unsupported programmer file type.");
            }

            using (programmerStream)
            {
                await SaharaDownloadProgrammer(programmerStream).ConfigureAwait(false);
            }

            Ping();
            return true;
        }
        catch (Exception ex)
        {
            Log.W(
                "Sahara Flasher Error Status: " + ex.Message,
                new Exception(comm.serialPort.PortName),
                false
            );
            return false;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Ping()
    {
        Log.W(comm.serialPort.PortName, "send nop command");
        string command = string.Format(Firehose.Nop, verbose ? "1" : "0");
        if (!comm.SendCommand(command, checkAck: true))
        {
            throw new Exception("ping target failed");
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private string ExtractSigValue(string response)
    {
        int startIndex = response.IndexOf("<data>", StringComparison.Ordinal);
        if (startIndex == -1) return null;
        
        int endIndex = response.IndexOf("</data>", startIndex, StringComparison.Ordinal);
        if (endIndex == -1) return null;

        endIndex += "</data>".Length;
        string xmlPart = response.Substring(startIndex, endIndex - startIndex);
        XDocument doc = XDocument.Parse(xmlPart);

        return doc.Descendants("sig").FirstOrDefault()?.Attribute("value")?.Value;
    }

    /// <summary>
    /// 下载程序员固件到设备
    /// </summary>
    public async Task SaharaDownloadProgrammer(Stream programmerStream)
    {
        if (!comm.IsOpen)
        {
            throw new Exception($"port {comm.serialPort.PortName} is not open.");
        }

        Log.W(comm.serialPort.PortName, $"[{comm.serialPort.PortName}]:start flash.");

        sahara_hello_packet helloPacket = ReceiveAndValidateHelloPacket();

        SendHelloResponse();

        TransferProgrammer(programmerStream);

        SendDoneAndVerifyResponse();

        await Task.Delay(1000).ConfigureAwait(false);
    }

    /// <summary>
    /// 接收并验证Hello包
    /// </summary>
    private sahara_hello_packet ReceiveAndValidateHelloPacket()
    {
        byte[] sahararest = new byte[] { 0x13, 0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00 };
        
        // 创建并初始化Sahara切换模式包
        sahara_switch_Mode_packet sahara_switch_Mode_packet = default;
        sahara_switch_Mode_packet.Command = 19u;
        sahara_switch_Mode_packet.Length = 8u;
        
        byte[] array = ArrayPool<byte>.Shared.Rent(12);
        try
        {
            comm.GetRecDataIgnoreExcep();

            if (comm.recData == null || comm.recData.Length == 0)
            {
                comm.recData = new byte[48];
            }

            // 解析接收到的Hello包
            sahara_hello_packet sahara_hello_packet = (sahara_hello_packet)
                CommandFormat.BytesToStuct(comm.recData, typeof(sahara_hello_packet));
            sahara_hello_packet.Reserved = new uint[6];
            int retryCount = 5;

            // 尝试接收Hello包，最多尝试5次
            while (retryCount-- > 0 && sahara_hello_packet.Command != 1)
            {
                comm.WritePort(sahararest, 0, sahararest.Length);
                Thread.Sleep(10);
                comm.GetRecDataIgnoreExcep();

                if (comm.recData == null || comm.recData.Length == 0)
                {
                    comm.recData = new byte[48];
                }
                Log.W(comm.serialPort.PortName, "cannot receive hello packet,trying to reset status!");
                sahara_hello_packet = (sahara_hello_packet)
                    CommandFormat.BytesToStuct(comm.recData, typeof(sahara_hello_packet));
                Thread.Sleep(500);

                if (sahara_hello_packet.Command == 1)
                {
                    continue;
                }

                Log.W(comm.serialPort.PortName, "try to reset status.");

                if (comm.IsOpen)
                {
                    Log.W(comm.serialPort.PortName, "清理端口数据，准备发送SAHARA_SWITCH_MODE_PACKET");
                    comm.serialPort.DiscardInBuffer();
                    comm.serialPort.DiscardOutBuffer();
                }

                // 初始化并发送Hello响应以重置状态
                sahara_hello_response hello_resp = default;
                hello_resp.Reserved = new uint[6];
                hello_resp.Command = 2u;
                hello_resp.Length = 48u;
                hello_resp.Version = 2u;
                hello_resp.Version_min = 1u;
                hello_resp.Mode = 3u;
                byte[] respBytes = CommandFormat.StructToBytes(hello_resp);
                comm.WritePort(respBytes, 0, respBytes.Length);
                comm.GetRecDataIgnoreExcep();
                Log.W(comm.serialPort.PortName, "Switch mode back");

                // 发送Sahara切换模式包
                sahara_switch_Mode_packet.Command = 12u;
                sahara_switch_Mode_packet.Length = 12u;
                sahara_switch_Mode_packet.Mode = 0u;
                respBytes = CommandFormat.StructToBytes(sahara_switch_Mode_packet);
                Array.ConstrainedCopy(respBytes, 0, array, 0, 12);
                comm.WritePort(array, 0, 12);
            }

            if (sahara_hello_packet.Command != 1)
            {
                throw new Exception("Failed to receive valid hello packet after multiple attempts");
            }

            Log.W(comm.serialPort.PortName, "received hello packet");
            return sahara_hello_packet;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(array);
        }
    }

    /// <summary>
    /// 尝试接收Hello包,成功返回true，失败返回false
    /// </summary>
    

    /// <summary>
    /// 发送Hello响应包
    /// </summary>
    private void SendHelloResponse()
    {
        sahara_hello_response response = default;
        response.Reserved = new uint[6];
        response.Command = 2u;
        response.Length = 48u;
        response.Version = 2u;
        response.Version_min = 1u;
        byte[] responseBytes = CommandFormat.StructToBytes(response);
        comm.WritePort(responseBytes, 0, responseBytes.Length);
        Log.W(comm.serialPort.PortName, "filePath: MemoryStream");
    }

    /// <summary>
    /// 传输引导文件
    /// </summary>
    private void TransferProgrammer(Stream programmerStream)
    {
        if (programmerStream == null)
        {
            throw new Exception("Cannot find programmer data in MemoryStream.");
        }

        Log.W(comm.serialPort.PortName, "download programmer from MemoryStream");

        // 使用MemoryStream初始化FileTransfer
        FileTransfer fileTransfer = new(comm.serialPort.PortName, programmerStream);

        bool transferComplete;
        sahara_packet packet;

        // 循环处理设备的请求直到传输完成
        do
        {
            transferComplete = false;
            comm.GetRecData();
            packet = (sahara_packet)CommandFormat.BytesToStuct(comm.recData, typeof(sahara_packet));

            switch (packet.Command)
            {
                case 3u: // 标准读取请求
                    ProcessStandardReadRequest(fileTransfer);
                    break;

                case 18u: // 64位读取请求
                    Process64BitReadRequest(fileTransfer);
                    break;

                case 4u: // 传输结束请求
                    ValidateEndTransfer();
                    transferComplete = true;
                    break;

                default:
                    string msg = $"invalid command:{packet.Command}";
                    Log.W(comm.serialPort.PortName, msg);
                    break;
            }
        } while (!transferComplete);

        fileTransfer.CloseTransfer();
    }

    /// <summary>
    /// 处理标准读取请求
    /// </summary>
    private void ProcessStandardReadRequest(FileTransfer fileTransfer)
    {
        sahara_readdata_packet readPacket = (sahara_readdata_packet)
            CommandFormat.BytesToStuct(comm.recData, typeof(sahara_readdata_packet));
        string msg =
            $"sahara read data:imgID {readPacket.Image_id}, offset {readPacket.Offset}, length {readPacket.SLength}";
        fileTransfer.Transfer(comm.serialPort, (int)readPacket.Offset, (int)readPacket.SLength);
        Log.W(comm.serialPort.PortName, msg);
    }

    /// <summary>
    /// 处理64位读取请求
    /// </summary>
    private void Process64BitReadRequest(FileTransfer fileTransfer)
    {
        sahara_64b_readdata_packet readPacket = (sahara_64b_readdata_packet)
            CommandFormat.BytesToStuct(comm.recData, typeof(sahara_64b_readdata_packet));
        string msg =
            $"sahara read 64b data:imgID {readPacket.Image_id}, offset {readPacket.Offset}, length {readPacket.SLength}";
        fileTransfer.Transfer(comm.serialPort, (int)readPacket.Offset, (int)readPacket.SLength);
        Log.W(comm.serialPort.PortName, msg);
    }

    /// <summary>
    /// 验证传输结束请求
    /// </summary>
    private void ValidateEndTransfer()
    {
        sahara_end_transfer_packet endPacket = (sahara_end_transfer_packet)
            CommandFormat.BytesToStuct(comm.recData, typeof(sahara_end_transfer_packet));

        if (endPacket.Status != 0)
        {
            Log.W(
                comm.serialPort.PortName,
                $"sahara read end error with status:{endPacket.Status}"
            );
        }
    }

    /// <summary>
    /// 发送完成包并验证响应
    /// </summary>
    private void SendDoneAndVerifyResponse()
    {
        Log.W(comm.serialPort.PortName, "Send done packet");
        sahara_packet donePacket = new sahara_packet();
        donePacket.Command = 5u;
        donePacket.Length = 8u;
        byte[] packetBytes = CommandFormat.StructToBytes(donePacket, 8);

        // 清零多余的字节
        for (int i = 8; i < packetBytes.Length; i++)
        {
            packetBytes[i] = 0;
        }

        comm.WritePort(packetBytes, 0, packetBytes.Length);
        comm.GetRecData();

        if (comm.recData.Length == 0)
        {
            comm.recData = new byte[48];
        }

        // 解析完成响应
        sahara_done_response doneResponse = (sahara_done_response)
            CommandFormat.BytesToStuct(comm.recData, typeof(sahara_done_response));

        if (doneResponse.Command != 6)
        {
            throw new Exception("programmer transfer error " + doneResponse.Command);
        }

        Log.W(comm.serialPort.PortName, "programmer transferred successfully");
    }

    public string GetBlob()
    {
        //获取响应并提取 <sig> 值
        comm.CleanBuffer();
        string response0 = comm.SendXml(Firehose.REQ_AUTH);
        Log.W("get blob response", comm.serialPort.PortName, response0);
        string sigValue = ExtractSigValue(response0);

        if (!string.IsNullOrEmpty(sigValue))
        {
            comm.CleanBuffer();
            return sigValue;
        }
        return null;
    }

    public bool BypassSendSig()
    {
        string[] sigs =
        [
            "BF35D6013A39D6166BE0387E6B9B00FD0E096283F811EDE81594866CF676B41B1A32EA67FBAB4F6D90E45C944B53302A1DA32D94F30A68E1EB116672B02920089AA938F91464D6926C42A93D0EAE88E549A49C00FCF9B1B89EF68A7CD23DEBEB88C01D850ACD52A832BB80134C4B0E2A7A1422E2530C19B309EBA1FF7E123A34DD3B83DCFACDCE45F303D135FE58899E531E1CF7155D48BFF18AB3E5FC1A2E85FBB015DE2A3CFC8EE51AA453F7DEBC4A095861DA1637C8DF4D9CF64EC4A5F45486AD73FB036965B94E1EE8F4077FFB54E90AF0AB52BF02E499517FB7D1028ABCBA1B98951843B2A8C964B4D94801BAF630C6179FA6F86371830A484F2792D491",
            "600000010800936E3A8E573CAD07C167644B61217835D85AD4FDDB7D840A2B7225432FCDA13A7C192CFA979ED16517E6970B1B07DF6C516FEC81F6968FCF7FFDDBC397A162C2CA3E5D76124AA1769F1B2164B39B76930B4CC67519F7F339877677F4E8AF25828682BCBF4E593A57E7E30532699253E0B1CC5D9D0D554AF2BD46D56F18D6E5290BA4A0CAC2431F9F19C4C1A39D7664FFAB48A9E11A559386819835B84DF5675E70D25FDB5123E7B040FE21108F0AE6D7D9D267F2C9C61AD054C68493DC4D33F74D0CF2D4AADCD430152DB67C22A181AD6D7761637F70CBDA884CDC11337203837790E6845CA5A8767930B9C26FDA71272564CA34763D352F5FE4",
            "936E3A8E573CAD07C167644B61217835D85AD4FDDB7D840A2B7225432FCDA13A7C192CFA979ED16517E6970B1B07DF6C516FEC81F6968FCF7FFDDBC397A162C2CA3E5D76124AA1769F1B2164B39B76930B4CC67519F7F339877677F4E8AF25828682BCBF4E59600000110532699253E0B1CC5D9D0D554AF2BD46D56F18D6E5290BA4A0CAC2431F9F19C4C1A39D7664FFAB48A9E11A559386819835B84DF5675E70D25FDB5123E7B040FE21108F0AE6D7D9D267F2C9C61AD054C68493DC4D33F74D0CF2D4AADCD430152DB67C22A181AD6D7761637F70CBDA884CDC11337203837790E6845CA5A8767930B9C26FDA71272564CA34763D352F5FE42AB738FB38A5",
            "936E3A8E573CAD07C167644B61217835D85AD4FDDB7D840A2B7225432FCDA13A7C192CFA979ED16517E6970B1B07DF6C516FEC81F6968FCF7FFDDBC397A162C2CA3E5D76124AA1769F1B2164B39B76930B4CC67519F7F339877677F4E8AF25828682BCBF4E593A57E7E30532699253E0B1CC5D9D0D554AF2BD46D56F18D6E5290BA4A0CAC2431F9F19C4C1A39D7664FFAB48A9E11A559386819835B84DF5675E70D25FDB5123E7B040FE21108F0AE6D7D9D267F2C9C61AD054C68493DC4D33F74D0CF2D4AADCD430152DB67C22A181AD6D7761637F70CBDA884CDC11337203837790E6845CA5A8767930B9C26FDA71272564CA34763D352F5FE42AB738FB38A5",
        ];

        // Initially assume all signatures will fail
        bool allFailed = true;

        if (comm.IsOpen)
        {
            foreach (var sig in sigs)
            {
                try
                {
                    var result = SendSignature(sig);

                    if (result)
                    {
                        Log.W(comm.serialPort.PortName, "send sig successful: " + sig);

                        allFailed = false;
                        break;
                    }
                }
                catch (Exception ex)
                {
                    Log.W(comm.serialPort.PortName, "send sig failed: " + ex.Message);
                }
            }

            if (allFailed)
            {
                Log.W(comm.serialPort.PortName, "all sign failed: " + null);
            }
        }

        return !allFailed;
    }

    // 发送 XML 消息和十六进制签名
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool SendSignature(string sig)
    {
        string aUTHP = Firehose.AUTHP;
        Log.W(comm.serialPort.PortName, "siged:" + sig);
        
        // 使用 ArrayPool 减少内存分配
        int byteCount = sig.Length / 2;
        byte[] array = ArrayPool<byte>.Shared.Rent(byteCount);
        
        try
        {
            // 优化的十六进制解析
            for (int i = 0, j = 0; i < sig.Length; i += 2, j++)
            {
                array[j] = Convert.ToByte(sig.Substring(i, 2), 16);
            }
            
            string command = string.Format(aUTHP, byteCount);
            bool flag = comm.SendCommand(command, checkAck: true);
            
            if (!flag)
            {
                throw new Exception("authentication failed");
            }
            
            comm.WritePort(array, 0, byteCount);
            
            if (!comm.GetResponse(waiteACK: true))
            {
                throw new Exception("authentication failed");
            }
            
            return flag;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(array);
        }
    }

    public string GetModem()
    {
        const int MAX_RETRIES = 5;
        byte[] sahararest = new byte[] { 0x13, 0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00 };
        
        try
        {
            byte[] Data = null;
            string version = null;
            string msmid = "Unknown";
            string oemid = "Unknown";
            string modelid = "Unknown";
            string serial = "Unknown";
            string pkhash = "Unknown";
            sahara_hello_packet hello = new sahara_hello_packet();
            
            for (int i = 0; i < MAX_RETRIES; i++)
            {
                Data = comm.GetRecDataIgnoreExcep();

                if (Data == null || Data.Length == 0)
                {
                    comm.WritePort(sahararest.ToArray(), 0, sahararest.Length);
                    Thread.Sleep(100);
                }
                else
                {
                    break;
                }
            }

            hello = (sahara_hello_packet)
                CommandFormat.BytesToStuct(Data, typeof(sahara_hello_packet));
                
            if (hello.Command == 1)
            {
                version = hello.Version.ToString();

                if (hello.Version < 3)
                {
                    byte[] array = ArrayPool<byte>.Shared.Rent(12);
                    try
                    {
                        //定义数据包
                        sahara_hello_response hello_Response = default;
                        hello_Response.Reserved = new uint[6];
                        hello_Response.Command = 2u;
                        hello_Response.Length = 48u;
                        hello_Response.Version = hello.Version;
                        hello_Response.Version_min = hello.Version_min;
                        hello_Response.Mode = 3u;
                        byte[] respBytes = CommandFormat.StructToBytes(hello_Response);
                        //写入数据包
                        comm.WritePort(respBytes, 0, respBytes.Length);
                        Thread.Sleep(10);
                        Data = comm.GetRecDataIgnoreExcep();
                        var Struct = new StructHelper(Data, 0);
                        var command = Struct.Dword(false);
                        Struct.Dword(false);
                        if (command != 11U)
                        {
                            return $"Sahara {version} {msmid} {oemid} {modelid} {serial} {pkhash}";
                        }
                        sahara_switch_Mode_packet sahara_switch_Mode = default;
                        sahara_switch_Mode.Command = 13u;
                        sahara_switch_Mode.Length = 12u;
                        sahara_switch_Mode.Mode = 2u;
                        respBytes = CommandFormat.StructToBytes(sahara_switch_Mode);
                        Array.ConstrainedCopy(respBytes, 0, array, 0, 12);
                        comm.WritePort(array, 0, 12);
                        Thread.Sleep(10);
                        Data = comm.GetRecDataIgnoreExcep();
                        Struct = new StructHelper(Data, 0);
                        command = Struct.Dword(false);
                        Struct.Dword(false);
                        if (command != 14U)
                        {
                            return $"Sahara {version} {msmid} {oemid} {modelid} {serial} {pkhash}";
                        }
                        sahara_switch_Mode.Command = 15u;
                        sahara_switch_Mode.Length = 12u;
                        sahara_switch_Mode.Mode = 2u;
                        respBytes = CommandFormat.StructToBytes(sahara_switch_Mode);
                        Array.ConstrainedCopy(respBytes, 0, array, 0, 12);
                        comm.WritePort(array, 0, 12);
                        Thread.Sleep(10);
                        Data = comm.GetRecDataIgnoreExcep();
                        ulong hwid = BitConverter.ToUInt64(Data, 0);
                        string hwidStr = hwid.ToString("x16");

                        uint msm_id = Convert.ToUInt32(hwidStr.Substring(2, 6), 16);
                        uint oem_id = Convert.ToUInt32(hwidStr.Substring(8, 4), 16);
                        uint model_id = Convert.ToUInt32(hwidStr.Substring(12, 4), 16);

                        msmid = Config.GetmsmidName(msm_id.ToString("x8"));
                        oemid = Config.GetoemidName(oem_id.ToString("x4"));
                        modelid = model_id.ToString("x4");
                        sahara_switch_Mode.Command = 13u;
                        sahara_switch_Mode.Length = 12u;
                        sahara_switch_Mode.Mode = 1u;
                        respBytes = CommandFormat.StructToBytes(sahara_switch_Mode);
                        Array.ConstrainedCopy(respBytes, 0, array, 0, 12);
                        comm.WritePort(array, 0, 12);
                        Thread.Sleep(10);
                        Data = comm.GetRecDataIgnoreExcep();
                        Struct = new StructHelper(Data, 0);
                        command = Struct.Dword(false);
                        if (command != 14U)
                        {
                            return $"Sahara {version} {msmid} {oemid} {modelid} {serial} {pkhash}";
                        }
                        sahara_switch_Mode.Command = 15u;
                        sahara_switch_Mode.Length = 12u;
                        sahara_switch_Mode.Mode = 1u;
                        respBytes = CommandFormat.StructToBytes(sahara_switch_Mode);
                        Array.ConstrainedCopy(respBytes, 0, array, 0, 12);
                        comm.WritePort(array, 0, 12);
                        Thread.Sleep(10);
                        Data = comm.GetRecDataIgnoreExcep();
                        Struct = new StructHelper(Data, 0);
                        ulong num8;
                        if (array.Length <= 8)
                        {
                            num8 = Struct.Qword(false);
                        }
                        else
                        {
                            num8 = Struct.Dword(false);
                        }
                        serial = $"{num8:x8}";
                        sahara_switch_Mode.Command = 13u;
                        sahara_switch_Mode.Length = 12u;
                        sahara_switch_Mode.Mode = 3u;
                        respBytes = CommandFormat.StructToBytes(sahara_switch_Mode);
                        Array.ConstrainedCopy(respBytes, 0, array, 0, 12);
                        comm.WritePort(array, 0, 12);
                        Thread.Sleep(10);
                        Data = comm.GetRecDataIgnoreExcep();
                        Struct = new StructHelper(Data, 0);
                        command = Struct.Dword(false);
                        if (command != 14U)
                        {
                            return $"Sahara {version} {msmid} {oemid} {modelid} {serial} {pkhash}";
                        }
                        sahara_switch_Mode.Command = 15u;
                        sahara_switch_Mode.Length = 12u;
                        sahara_switch_Mode.Mode = 3u;
                        respBytes = CommandFormat.StructToBytes(sahara_switch_Mode);
                        Array.ConstrainedCopy(respBytes, 0, array, 0, 12);
                        comm.WritePort(array, 0, 12);
                        Thread.Sleep(10);
                        Data = comm.GetRecDataIgnoreExcep();
                        pkhash = AnyHelper.TrimToFirstRepeat(Data);
                        sahara_switch_Mode.Command = 12u;
                        sahara_switch_Mode.Length = 12u;
                        sahara_switch_Mode.Mode = 3u;
                        respBytes = CommandFormat.StructToBytes(sahara_switch_Mode);
                        Array.ConstrainedCopy(respBytes, 0, array, 0, 12);
                        comm.WritePort(array, 0, 12);
                        return $"Sahara {version} {msmid} {oemid} {modelid} {serial} {pkhash}";
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(array);
                    }
                }
                return $"Sahara {version} {msmid} {oemid} {modelid} {serial} {pkhash}";
            }
            else if (Data != null && Encoding.UTF8.GetString(Data).Contains("<?xml"))
            {
                return "Firehose";
            }
        }
        catch { }
        return "";
    }
    public string ConfigureDDR()
    {
        try
        {
            Log.W(comm.serialPort.PortName, "发送配置命令");

            string command = string.Format(
                Firehose.Configure,
                verbose ? "1" : "0",
                SectorSize * BUFFER_SECTORS,
                storageType,
                0
            );

            bool flag = comm.SendCommand(command, checkAck: true);

            if (!flag)
            {
                if (comm.LastErrorType == ResponseErrorType.AuthenticationError)
                {
                    Log.W(comm.serialPort.PortName, "需要进行签名认证");
                    return "needsig";
                }
                else
                {
                    // 其他错误情况
                    Log.W(comm.serialPort.PortName, "配置失败：通信错误");
                    return "failed";
                }
            }
            Log.W(comm.serialPort.PortName, "最大缓冲区扇区数: " + comm.m_dwBufferSectors);
            return "success";
        }
        catch (Exception ex)
        {
            // 异常处理保持不变
            Log.W(comm.serialPort.PortName, "配置DDR失败: " + ex.Message);
            return "failed";
        }
    }

    public void Close()
    {
        comm.Close();
    }

    public void SetBootPartition()
    {
        string text = "Set Boot Partition ";
        string command = string.Format(Firehose.SetBootPartition, verbose ? "1" : "0");
        if (!comm.SendCommand(command, checkAck: true))
        {
            throw new Exception("set boot partition failed");
        }
        Log.W(comm.serialPort.PortName, text);
    }

    public bool Readpartitiontable()
    {
        string outputfilepath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "tool",
            "edl",
            "gpt"
        );
        if (!Directory.Exists(outputfilepath))
        {
            Directory.CreateDirectory(outputfilepath);
        }

        if (storageType == "ufs")
        {
            for (int i = 0; i <= 5; i++)
            {
                string outputFile = Path.Combine(outputfilepath, $"gpt_main{i}.bin");
                Read("0", 6, i, outputFile);
            }
        }
        else
        {
            string outputFile = Path.Combine(outputfilepath, $"gpt_main0.bin");
            Read("0", 34, 0, outputFile);
        }
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Read(
        string start_sector,
        int num_partition_sectors,
        int physical_partition_number,
        string outputfilepath
    )
    {
        ProgressManager.UpdateProgress(0);
        FileTransfer fileTransfer = new(comm.serialPort.PortName, outputfilepath, true);
        fileTransfer.ReadAndWriteToFile(
            this,
            start_sector,
            num_partition_sectors.ToString(),
            "0",
            "0",
            SectorSize.ToString(),
            physical_partition_number.ToString()
        );
        fileTransfer.CloseTransfer();
        ProgressManager.UpdateProgress(0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteRawFileToDevice(
        string filepath,
        string file_sector_offset,
        string start_sector,
        string num_partition_sectors,
        string physical_partition_number,
        string label
    )
    {
        Log.W(
            comm.serialPort.PortName,
            $"Write file {filepath} to partition[{label}] sector {start_sector}"
        );
        
        FileTransfer fileTransfer = new(comm.serialPort.PortName, filepath);
        fileTransfer.WriteFile(
            this,
            start_sector,
            num_partition_sectors,
            filepath,
            file_sector_offset,
            "0",
            SectorSize.ToString(),
            physical_partition_number,
            "",
            chkAck: true,
            1
        );
        
        fileTransfer.CloseTransfer();
        comm.CleanBuffer();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteSparseFileToDevice(
        string filepath,
        string file_sector_offset,
        string start_sector,
        string num_partition_sectors,
        string physical_partition_number,
        string label,
        CancellationToken token
    )
    {
        Log.W(
            comm.serialPort.PortName,
            $"Write sparse file {filepath} to partition[{label}] sector {start_sector}"
        );

        FileTransfer fileTransfer = new(comm.serialPort.PortName, filepath);
        fileTransfer.WriteSparseFileToDevice(
            this,
            start_sector,
            num_partition_sectors,
            filepath,
            file_sector_offset,
            SectorSize.ToString(),
            physical_partition_number,
            "", 
            token
        );
        fileTransfer.CloseTransfer();
        comm.CleanBuffer();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Erase(string start_sector, int num_partition_sectors, int physical_partition_number)
    {
        string str = string.Format(
            Firehose.FIREHOSE_ERASE,
            SectorSize,
            num_partition_sectors,
            start_sector,
            physical_partition_number
        );
        comm.SendCommand(str, checkAck: true);
    }

    public void Reset()
    {
        comm.SendCommand(string.Format(Firehose.Reset_To_Edl, verbose ? "1" : "0"), false);
    }

    public void Reboot()
    {
        comm.SendCommand(string.Format(Firehose.Reset, verbose ? "1" : "0"), false);
    }

    public void ApplyPatches(string swPath)
    {
        string[] pathFiles = FileSearcher.SearchFiles(swPath, SoftwareImage.PatchPattern);

        foreach (var patchFilePath in pathFiles)
        {
            bool result = ApplyPatchesToDevice(patchFilePath);

            if (!result)
            {
                Log.W(
                    comm.serialPort.PortName,
                    $"Failed to apply patch: {patchFilePath}",
                    throwEx: false
                );
                break;
            }
        }
    }

    public bool ApplyPatchesToDevice(string patchFilePath)
    {
        bool result = true;
        Log.W(comm.serialPort.PortName, "open patch file " + patchFilePath);

        XmlDocument xmlDocument = new();
        XmlReader xmlReader = XmlReader.Create(
            patchFilePath,
            new XmlReaderSettings { IgnoreComments = true }
        );
        xmlDocument.Load(xmlReader);
        XmlNodeList childNodes = xmlDocument.SelectSingleNode("patches").ChildNodes;
        string text = "";
        string pszPatchSize = "0";
        string pszPatchValue = "0";
        string pszDiskOffsetSector = "0";
        string pszSectorOffsetByte = "0";
        string pszPhysicalPartitionNumber = "0";
        string pszSectorSizeInBytes = "512";
        try
        {
            foreach (XmlNode item in childNodes)
            {
                if (item.Name.ToLower() != "patch")
                {
                    continue;
                }
                foreach (XmlAttribute attribute in item.Attributes)
                {
                    switch (attribute.Name.ToLower())
                    {
                        case "byte_offset":
                            pszSectorOffsetByte = attribute.Value;
                            break;

                        case "filename":
                            text = attribute.Value;
                            break;

                        case "size_in_bytes":
                            pszPatchSize = attribute.Value;
                            break;

                        case "start_sector":
                            pszDiskOffsetSector = attribute.Value;
                            break;

                        case "value":
                            pszPatchValue = attribute.Value;
                            break;

                        case "sector_size_in_bytes":
                            pszSectorSizeInBytes = attribute.Value;
                            break;

                        case "physical_partition_number":
                            pszPhysicalPartitionNumber = attribute.Value;
                            break;
                    }
                }
                if (text.ToLower() == "disk")
                {
                    ApplyPatch(
                        pszDiskOffsetSector,
                        pszSectorOffsetByte,
                        pszPatchValue,
                        pszPatchSize,
                        pszSectorSizeInBytes,
                        pszPhysicalPartitionNumber
                    );
                    Thread.Sleep(5);
                }
            }
            return result;
        }
        catch (Exception ex)
        {
            throw new Exception(ex.Message);
        }
        finally
        {
            xmlReader.Close();
        }
    }

    private void ApplyPatch(
        string pszDiskOffsetSector,
        string pszSectorOffsetByte,
        string pszPatchValue,
        string pszPatchSize,
        string pszSectorSizeInBytes,
        string pszPhysicalPartitionNumber
    )
    {
        Log.W(
            comm.serialPort.PortName,
            "ApplyPatch sector "
                + pszDiskOffsetSector
                + ", offset "
                + pszSectorOffsetByte
                + ", value "
                + pszPatchValue
                + ", size "
                + pszPatchSize
        );
        string text = "";
        string command = string.Format(
            Firehose.FIREHOSE_PATCH,
            pszSectorSizeInBytes,
            pszSectorOffsetByte,
            pszPhysicalPartitionNumber,
            pszPatchSize,
            pszDiskOffsetSector,
            pszPatchValue,
            text
        );
        comm.SendCommand(command, checkAck: true);
    }
}