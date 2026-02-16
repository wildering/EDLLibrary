using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using Loader.code.module;

namespace Loader.code.Utility;

public class Comm
{
    public int writeCount;

    public bool isReadDump = true;

    public bool isWriteDump;

    public bool ignoreResponse = true;

    public SerialPort serialPort;

    private readonly bool _keepReading;

    public byte[] recData;
    public int MAX_SECTOR_STR_LEN = 20;

    public int SECTOR_SIZE_UFS = 4096;

    public int SECTOR_SIZE_EMMC = 512;

    public int m_dwBufferSectors;

    public int intSectorSize;

    public string edlAuthErr = "error: only nop and sig tag can be recevied before authentication";

    public bool needEdlAuth;

    public bool isSupportPartialReset;

    public bool isDdr4;

    public bool isDdr5;

    public string storageInfo = "";

    public bool isGetChipNum;

    public string chipNum = "";
    public ResponseErrorType LastErrorType;

    public bool IsOpen
    {
        get
        {
            int num = 5;
            while (num-- > 0 && !serialPort.IsOpen)
            {
                Log.W(serialPort.PortName, "wait for port open.");
                Thread.Sleep(50);
            }
            return serialPort.IsOpen;
        }
    }

    public Comm()
    {
        _keepReading = false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte[] ReadPortData()
    {
        if (!serialPort.IsOpen)
            return null;

        int bytesToRead = serialPort.BytesToRead;
        if (bytesToRead <= 0)
            return null;

        byte[] result = ArrayPool<byte>.Shared.Rent(bytesToRead);
        try
        {
            int actualRead = serialPort.Read(result, 0, bytesToRead);
            byte[] exactResult = new byte[actualRead];
            Array.Copy(result, 0, exactResult, 0, actualRead);
            return exactResult;
        }
        catch (TimeoutException ex)
        {
            Log.W(serialPort.PortName, ex, stopFlash: false);
            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(result);
        }
    }

    public byte[] ReadPortData(int offset, int count)
    {
        byte[] array = new byte[count];
        try
        {
            serialPort.Read(array, offset, count);
            return array;
        }
        catch (TimeoutException ex)
        {
            Log.W(serialPort.PortName, ex, stopFlash: false);
            return array;
        }
    }

    public void Open()
    {
        Close();
        serialPort.Open();
        if (!serialPort.IsOpen)
        {
            string text = "open serial port failed!";
            Log.W(serialPort.PortName, text);
        }
    }

    public void Close()
    {
        serialPort.Close();
    }

    public void CleanBuffer()
    {
        serialPort.DiscardOutBuffer();
        serialPort.DiscardInBuffer();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WritePort(byte[] send, int offSet, int count)
    {
        if (!IsOpen)
            return;

        const int MAX_RETRIES = 3; // 减少重试次数从7到3
        const int WRITE_TIMEOUT = 1000; // 减少超时从2000到1000ms
        
        Exception lastException = null;
        
        for (int attempt = 0; attempt < MAX_RETRIES; attempt++)
        {
            try
            {
                serialPort.WriteTimeout = WRITE_TIMEOUT;
                serialPort.Write(send, offSet, count);
                
                if (isWriteDump)
                {
                    Log.W(serialPort.PortName, "write to port:");
                    Dump(send);
                }
                
                writeCount++;
                return; // 成功写入,直接返回
            }
            catch (TimeoutException ex)
            {
                lastException = ex;
                if (attempt < MAX_RETRIES - 1)
                {
                    Thread.Sleep(100); // 减少等待时间从500到100ms
                }
            }
            catch (Exception ex)
            {
                Log.W(serialPort.PortName, "write failed:" + ex.Message);
                throw;
            }
        }
        
        // 所有重试都失败
        Log.W(serialPort.PortName, lastException, stopFlash: true);
        throw new Exception("write time out,maybe device was disconnected.");
    }

    public bool SendCommand(string command)
    {
        return SendCommand(command, checkAck: false);
    }

    public bool SendCommand(string command, bool checkAck)
    {
        byte[] bytes = Encoding.Default.GetBytes(command);
        Log.W(serialPort.PortName, "send command:" + command);
        WritePort(bytes, 0, bytes.Length);
        if (checkAck)
        {
            return GetResponse(checkAck);
        }
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int SubstringCount(string str, string substring)
    {
        if (string.IsNullOrEmpty(str) || string.IsNullOrEmpty(substring))
            return 0;
            
        int count = 0;
        int index = 0;
        
        while ((index = str.IndexOf(substring, index, StringComparison.Ordinal)) != -1)
        {
            count++;
            index += substring.Length;
        }
        
        return count;
    }

    public bool ChkRspAck(out string msg)
    {
        msg = null;
        byte[] binary = ReadDataFromPort();
        string[] array = Dump(binary, waitACK: true);
        string value = "<response value=\"ACK\"";
        int num = 10;
        while ((array.Length != 2 || array[1].IndexOf(value) < 0) && num-- >= 0)
        {
            Thread.Sleep(10);
            binary = ReadDataFromPort();
            array = Dump(binary, waitACK: true);
        }
        if (array.Length == 2 && array[1].IndexOf(value) >= 0)
        {
            CleanBuffer();
            return true;
        }
        msg = "did not detect ACK from target.";
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ChkRspAck(out string msg, int chunkCount)
    {
        msg = null;
        const string ACK_TEXT = "<response value=\"ACK\"";
        const int MAX_RETRIES = 5; // 减少重试次数
        
        byte[] binary = ReadDataFromPort();
        string[] array = Dump(binary, waitACK: true);
        
        int retries = MAX_RETRIES;
        while ((array.Length != 2 || array[1].IndexOf(ACK_TEXT, StringComparison.Ordinal) < 0) && retries-- > 0)
        {
            Thread.Sleep(5); // 减少等待时间从10到5ms
            binary = ReadDataFromPort();
            array = Dump(binary, waitACK: true);
        }
        
        if (array.Length == 2 && array[1].IndexOf(ACK_TEXT, StringComparison.Ordinal) >= 0)
        {
            int ackCount = SubstringCount(array[1], ACK_TEXT);
            retries = MAX_RETRIES;
            
            while (ackCount < chunkCount * 2 && retries-- > 0)
            {
                Thread.Sleep(5);
                binary = ReadDataFromPort();
                array = Dump(binary, waitACK: true);
                ackCount += SubstringCount(array[1], ACK_TEXT);
            }
            
            if (chunkCount * 2 > ackCount)
            {
                Log.W(serialPort.PortName, "ACK count don't match!");
                throw new Exception("ACK count don't match!");
            }
            
            CleanBuffer();
            writeCount = 0;
            return true;
        }
        
        msg = array.Length > 1 ? array[1] : "No response";
        return false;
    }

    public byte[] GetRecDataIgnoreExcep()
    {
        byte[] array = ReadDataFromPort();
        if (array != null && array.Length != 0 && isReadDump)
        {
            Log.W(serialPort.PortName, "read from port:");
            Dump(array);
        }
        return array;
    }

    public byte[] GetRecData()
    {
        byte[] array =
            ReadDataFromPort()
            ?? throw new Exception("can not read from port " + serialPort.PortName);
        if (array.Length != 0 && isReadDump)
        {
            Log.W(serialPort.PortName, "read from port:");
            Dump(array);
        }
        return array;
    }

    private byte[] ReadDataFromPort()
    {
        int num = 10;
        recData = null;
        recData = ReadPortData();
        while (num-- >= 0 && recData == null)
        {
            Thread.Sleep(50);
            recData = ReadPortData();
        }
        return recData;
    }

    //private bool WaitForAck()
    //{
    //    bool flag = false;
    //    int num = 10;
    //    while (num-- > 0 && !flag)
    //    {
    //        byte[] binary = ReadDataFromPort();
    //        string[] array = Dump(binary);
    //        flag = array.Length == 2 && array[1].IndexOf("<response value=\"ACK\" />") >= 0;
    //        Thread.Sleep(50);
    //    }
    //    return flag;
    //}

    public bool GetResponse(bool waiteACK)
    {
        bool flag = false;
        LastErrorType = ResponseErrorType.None; // 重置错误类型

        Log.W(serialPort.PortName, "get response from target");

        // 如果不需要等待ACK，直接尝试读取端口数据并返回结果
        if (!waiteACK)
        {
            return ReadDataFromPort() != null;
        }

        // 设置尝试次数
        int maxAttempts = waiteACK ? 3 : 2;

        // 在尝试次数范围内循环，直到成功获取响应或达到最大尝试次数
        for (int attempt = 0; attempt < maxAttempts && !flag; attempt++)
        {
            List<XmlDocument> responseXml = GetResponseXml(waiteACK);

            foreach (XmlDocument item in responseXml)
            {
                // 添加空引用检查
                XmlNode dataNode = item.SelectSingleNode("data");
                if (dataNode == null)
                    continue;

                foreach (XmlNode childNode in dataNode.ChildNodes)
                {
                    // 检查节点是否为错误节点
                    if (childNode.Name.ToLower() == "error")
                    {
                        // 检查节点内容是否包含认证错误信息
                        string nodeText = childNode.InnerText;
                        if (
                            !string.IsNullOrEmpty(nodeText)
                            && nodeText.IndexOf(
                                "only nop and sig tag",
                                StringComparison.OrdinalIgnoreCase
                            ) >= 0
                            && nodeText.IndexOf(
                                "authentication",
                                StringComparison.OrdinalIgnoreCase
                            ) >= 0
                        )
                        {
                            LastErrorType = ResponseErrorType.AuthenticationError;
                            Log.W(serialPort.PortName, "认证错误: 需要先进行认证");
                            return false;
                        }
                    }

                    foreach (XmlAttribute attribute in childNode.Attributes)
                    {
                        string attrValue = attribute.Value;
                        if (
                            !string.IsNullOrEmpty(attrValue)
                            && attrValue.IndexOf(
                                "only nop and sig tag",
                                StringComparison.OrdinalIgnoreCase
                            ) >= 0
                            && attrValue.IndexOf(
                                "authentication",
                                StringComparison.OrdinalIgnoreCase
                            ) >= 0
                        )
                        {
                            LastErrorType = ResponseErrorType.AuthenticationError;
                            Log.W(serialPort.PortName, "认证错误: 需要先进行认证");
                            return false;
                        }

                        if (attribute.Name.ToLower() == "maxpayloadsizetotargetinbytes")
                        {
                            m_dwBufferSectors = Convert.ToInt32(attribute.Value) / intSectorSize;
                            flag = true;
                        }

                        if (attribute.Value.ToLower() == "ack")
                        {
                            flag = true;
                        }

                        if (
                            attribute.Value
                            == "WARN: NAK: MaxPayloadSizeToTargetInBytes sent by host 1048576 larger than supported 16384"
                        )
                        {
                            flag = true;
                        }

                        if (attribute.Value.Contains("UFS Inquiry Command Output"))
                        {
                            Log.W(serialPort.PortName, "StorageInfo: " + attribute.Value);
                            storageInfo = attribute.Value;
                        }

                        if (attribute.Value.Contains("INFO: quick_reset") && !isSupportPartialReset)
                        {
                            Log.W(serialPort.PortName, "quick_reset: " + attribute.Value);
                            isSupportPartialReset = true;
                        }
                    }
                }
            }

            if (waiteACK)
            {
                Thread.Sleep(50);
            }
        }
        if (!flag)
        {
            LastErrorType = ResponseErrorType.OtherError;
            Log.W(serialPort.PortName, "未收到有效响应");
        }

        return flag;
    }

    /// <summary>
    /// 发送 XML 字符串
    /// </summary>
    public string SendXml(string xml)
    {
        CleanBuffer();

        byte[] bytes = Encoding.UTF8.GetBytes(xml.Trim());
        serialPort.Write(bytes, 0, bytes.Length);
        return ReadFromDevice();
    }

    /// <summary>
    /// 从设备读取字符串 - 优化版本
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string ReadFromDevice()
    {
        const int MAX_ATTEMPTS = 50; // 减少尝试次数从100到50
        const int DELAY_MS = 50; // 减少延迟从100到50ms
        const int BUFFER_SIZE = 65536; // 64KB缓冲区
        
        byte[] buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
        
        try
        {
            for (int attempt = 0; attempt < MAX_ATTEMPTS; attempt++)
            {
                try
                {
                    int bytesToRead = serialPort.BytesToRead;
                    if (bytesToRead > 0)
                    {
                        int actualRead = Math.Min(bytesToRead, BUFFER_SIZE);
                        serialPort.Read(buffer, 0, actualRead);
                        CleanBuffer();
                        return Encoding.Default.GetString(buffer, 0, actualRead);
                    }
                }
                catch (Exception ex)
                {
                    Log.W($"读取设备时发生异常：{ex.Message}");
                }

                Thread.Sleep(DELAY_MS);
            }

            CleanBuffer();
            return string.Empty;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public List<XmlDocument> GetResponseXml(bool waiteACK)
    {
        List<XmlDocument> list = [];
        byte[] binary = ReadDataFromPort();
        string[] array = Dump(binary, waiteACK);
        if (array.Length >= 2)
        {
            foreach (string item in Regex.Split(array[1], "\\<\\?xml").ToList())
            {
                if (!string.IsNullOrEmpty(item))
                {
                    if (item.ToLower().IndexOf(edlAuthErr) >= 0)
                    {
                        needEdlAuth = true;
                    }
                    XmlDocument xmlDocument = new();
                    xmlDocument.LoadXml("<?xml " + item);
                    list.Add(xmlDocument);
                }
            }
            return list;
        }
        return list;
    }

    //private string GetResponseXmlStr()
    //{
    //    byte[] binary = ReadDataFromPort();
    //    return Dump(binary)[1];
    //}

    private string[] Dump(byte[] binary)
    {
        return Dump(binary, waitACK: false);
    }

    private string[] Dump(byte[] binary, bool waitACK)
    {
        if (binary == null)
        {
            Log.W(serialPort.PortName, "no Binary dump");
            return ["", ""];
        }
        StringBuilder stringBuilder = new();
        StringBuilder stringBuilder2 = new();
        new StringBuilder();
        new StringBuilder();
        for (int i = 0; i < binary.Length; i++)
        {
            stringBuilder2.Append(Convert.ToChar(binary[i]).ToString());
        }
        if (waitACK)
        {
            Log.W(
                serialPort.PortName,
                "response:" + stringBuilder2.ToString() + "\r\n\r\n",
                throwEx: false
            );
        }
        return [stringBuilder.ToString(), stringBuilder2.ToString()];
    }
}