using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.IO.Ports;
using System.Threading;
using System.Web.Script.Serialization;

namespace PulsePort
{
    public class Macro
    {
        public string Name { get; set; }
        public string Body { get; set; }
        public bool Hex { get; set; }
        public int End { get; set; }
        public int Check { get; set; }
        public Macro() { }
        public Macro(string name, string body, bool hex = false, int end = 1, int check = 0)
        {
            Name = name; Body = body; Hex = hex; End = end; Check = check;
        }
    }
    public class Preferences
    {
        public string Port = "", Baud = "115200", Encoding = "UTF-8";
        public int Bits = 8, Stop = 0, Parity = 0, Font = 14, End = 1;
        public bool Color = true, Time = true, Light;
        public List<Macro> Commands = new List<Macro>{
        new Macro("AT","AT"),new Macro("AT+GMR","AT+GMR"),new Macro("AT+CSQ","AT+CSQ"),
        new Macro("AT+CIFSR","AT+CIFSR"),new Macro("AT+CWJAP?","AT+CWJAP?"),
        new Macro("读取寄存器","01 03 00 00 00 02",true,0,1)
    };
        public static string PathName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PulsePort", "config.json");
        public static Preferences Load()
        {
            var p = new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(PathName));
            if (p == null || p.Commands == null || p.Commands.Any(c => c == null || c.Name == null || c.Body == null || c.Check < 0 || c.Check >= Wire.Checks.Length || c.End < 0 || c.End >= Wire.Endings.Length)) throw new InvalidDataException();
            p.Font = Math.Max(11, Math.Min(22, p.Font)); return p;
        }
        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathName));
            string tmp = PathName + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(this));
            if (File.Exists(PathName)) File.Replace(tmp, PathName, null); else File.Move(tmp, PathName);
        }
    }
    static class Wire
    {
        public static readonly string[] Checks = { "无校验", "CRC16 Modbus", "CRC16 CCITT", "CRC32", "SUM8", "XOR8", "LRC" };
        public static readonly string[] Endings = { "", "\r\n", "\n", "\r" };
        public static readonly string[] EndNames = { "无换行", "CRLF", "LF", "CR" };
        public static Encoding Codec(string name, bool strict = false)
        {
            int cp = name == "GBK" ? 936 : name == "GB18030" ? 54936 : name == "ASCII" ? 20127 : name == "Latin-1" ? 28591 : 65001;
            return Encoding.GetEncoding(cp, strict ? EncoderFallback.ExceptionFallback : EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        public static byte[] Hex(string s)
        {
            // Track byte positions in the source instead of deleting delimiters before validation.
            var bytes = new List<byte>(Math.Min(s.Length / 2, 65536));
            int high = -1;
            bool start = true;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (char.IsWhiteSpace(ch) || ",，:;-".IndexOf(ch) >= 0)
                {
                    if (high >= 0) throw new FormatException($"第 {bytes.Count + 1} 个字节缺少 1 位，请补全为两位 HEX");
                    start = true;
                    continue;
                }
                if (start && ch == '0' && i + 1 < s.Length && (s[i + 1] == 'x' || s[i + 1] == 'X'))
                {
                    i++;
                    if (i + 1 == s.Length || !Uri.IsHexDigit(s[i + 1]))
                        throw new FormatException($"第 {bytes.Count + 1} 个字节的 0x 后请填写两位 HEX");
                    start = false;
                    continue;
                }
                if (!Uri.IsHexDigit(ch)) throw new FormatException($"第 {i + 1} 个字符「{ch}」无效，请输入 0–9 或 A–F");
                int value = Uri.FromHex(ch);
                if (high < 0) high = value;
                else { bytes.Add((byte)(high * 16 + value)); high = -1; }
                start = false;
            }
            if (high >= 0) throw new FormatException($"第 {bytes.Count + 1} 个字节缺少 1 位，请补全为两位 HEX");
            return bytes.ToArray();
        }
        public static string Show(byte[] b) => BitConverter.ToString(b).Replace('-', ' ');
        public static byte[] Sum(byte[] b, int mode)
        {
            if (mode == 0) return new byte[0];
            uint x = mode == 3 ? 0xffffffffU : (mode < 3 ? 65535U : 0U);
            foreach (byte v in b)
            {
                if (mode == 1 || mode == 3)
                {
                    x ^= v;
                    for (int j = 0; j < 8; j++) x = (x >> 1) ^ ((x & 1) == 0 ? 0U : (mode == 1 ? 0xA001U : 0xEDB88320U));
                }
                else if (mode == 2)
                {
                    x ^= (uint)v << 8;
                    for (int j = 0; j < 8; j++) x = ((x << 1) ^ ((x & 32768) == 0 ? 0U : 0x1021U)) & 65535;
                }
                else if (mode == 5) x ^= v; else x += v;
            }
            if (mode == 1) return new[] { (byte)x, (byte)(x >> 8) };
            if (mode == 2) return new[] { (byte)(x >> 8), (byte)x };
            if (mode == 3) return BitConverter.GetBytes(~x);
            return new[] { unchecked((byte)(mode == 6 ? 0 - x : x)) };
        }
        public static byte[] Packet(string text, bool hex, string enc, int end, int check)
        {
            var b = hex ? Hex(text) : Codec(enc, true).GetBytes(text);
            if (b.Length == 0 && (hex || end == 0)) throw new FormatException("请先输入发送内容");
            if (b.Length > 65536) throw new FormatException("单次发送内容上限为 64 KiB");
            return b.Concat(Sum(b, check)).Concat(Encoding.ASCII.GetBytes(Endings[end])).ToArray();
        }

    }
    sealed class Block
    {
        public bool Tx;
        public byte[] Data;
        public DateTime When = DateTime.Now;
        public Block(bool tx, byte[] data) { Tx = tx; Data = data; }
    }
    sealed class History
    {
        public readonly Queue<Block> Items = new Queue<Block>();
        public int Bytes;
        public long Evicted;
        public bool Add(Block b)
        {
            Bytes += b.Data.Length; Items.Enqueue(b);
            if (Bytes <= 2097152 && Items.Count <= 16384) return false;
            do { var old = Items.Dequeue(); Bytes -= old.Data.Length; Evicted += old.Data.Length; }
            while (Bytes > 1572864 || Items.Count > 12288);
            return true;
        }
        public void Clear() { Items.Clear(); Bytes = 0; Evicted = 0; }
    }
    sealed class LinkFailure
    {
        public readonly string Port, Reason;
        public readonly DateTimeOffset At;
        public LinkFailure(string port, string reason, DateTimeOffset at)
        {
            Port = port; Reason = reason; At = at;
        }
        public string Timestamp => At.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture);
    }
    // One reader per session. No UI dispatch while the serial driver holds a lock.
    sealed class SerialLink
    {
        readonly SerialPort port;
        readonly object gate = new object();
        readonly Queue<Block> pending = new Queue<Block>();
        int queued;
        volatile bool stopped;
        Thread reader;
        public volatile string Warning;
        LinkFailure fault;
        public LinkFailure Fault => Volatile.Read(ref fault);
        readonly string name;
        bool wasListed;
        DateTimeOffset? missingSince;
        internal void ReportFailure(string reason, DateTimeOffset detected)
        {
            if (stopped) return;
            var found = new LinkFailure(name, reason, detected);
            if (Interlocked.CompareExchange(ref fault, found, null) == null) stopped = true;
        }
        public void DriverFailure(Exception ex)
        {
            if (ex is IOException || ex is InvalidOperationException || ex is UnauthorizedAccessException)
                ReportFailure(ex.Message, DateTimeOffset.Now);
        }
        internal void CheckPresence(bool listed, DateTimeOffset now)
        {
            if (listed) { wasListed = true; missingSince = null; }
            else if (wasListed && !missingSince.HasValue) missingSince = now;
            else if (missingSince.HasValue && (now - missingSince.Value).TotalMilliseconds >= 300)
                ReportFailure("系统已无法找到该串口，请检查设备与 USB 连接。", missingSince.Value);
        }
        void PollPresence()
        {
            try { CheckPresence(SerialPort.GetPortNames().Contains(name, StringComparer.OrdinalIgnoreCase), DateTimeOffset.Now); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException) { missingSince = null; }
        }
        public volatile int Pins;
        public long RX, TX;
        FileStream recording;
        public SerialLink(string name, int baud, int bits, Parity parity, StopBits stop, bool dtr, bool rts)
        {
            if (!Regex.IsMatch(name, @"^COM[0-9]+$", RegexOptions.IgnoreCase)) throw new ArgumentException("请选择有效串口");
            if (baud <= 0) throw new ArgumentException("波特率必须为正整数");
            this.name = name;
            port = new SerialPort(name, baud, parity, bits, stop) { ReadTimeout = 60, WriteTimeout = 2000, ReadBufferSize = 65536, WriteBufferSize = 8192, DtrEnable = dtr };
            port.RtsEnable = rts;
            port.ErrorReceived += (s, e) => Warning = "串口驱动报告 " + e.EventType;
        }
        public void Lines(bool dtr, bool rts) { port.DtrEnable = dtr; port.RtsEnable = rts; }
        public void Open()
        {
            try { port.Open(); PollPresence(); reader = new Thread(ReadLoop) { IsBackground = true, Name = "PulsePort RX" }; reader.Start(); }
            catch { port.Dispose(); throw; }
        }
        void ReadLoop()
        {
            var buf = new byte[8192]; var next = DateTime.MinValue;
            try
            {
                while (!stopped)
                {
                    if (DateTime.UtcNow >= next)
                    {
                        next = DateTime.UtcNow.AddMilliseconds(350);
                        if (!port.IsOpen) throw new IOException("设备已断开");
                        PollPresence(); if (stopped) break;
                        try { Pins = (port.CtsHolding ? 1 : 0) | (port.DsrHolding ? 2 : 0) | (port.CDHolding ? 4 : 0); }
                        catch (NotSupportedException) { Pins = -1; }
                    }
                    int n;
                    try { n = port.Read(buf, 0, buf.Length); } catch (TimeoutException) { continue; }
                    if (n > 0) { byte[] data = new byte[n]; Buffer.BlockCopy(buf, 0, data, 0, n); Push(new Block(false, data)); }
                }
            }
            catch (Exception ex) { ReportFailure(ex.Message, DateTimeOffset.Now); }
        }
        internal void Push(Block block)
        {
            lock (gate)
            {
                if (block.Tx) TX += block.Data.Length;
                else
                {
                    RX += block.Data.Length;
                    if (recording != null) try { recording.Write(block.Data, 0, block.Data.Length); }
                        catch (Exception e) { Warning = "录制中止 · " + e.Message; try { Record(null); } catch { } }
                }
                if (queued > 4194304 || pending.Count > 65536) { ReportFailure("接收队列已满，已停止连接，请降低速率。", DateTimeOffset.Now); return; }
                pending.Enqueue(block); queued += block.Data.Length;
            }
        }
        public bool Recording { get { lock (gate) return recording != null; } }
        public void Record(string path)
        {
            lock (gate)
            {
                var old = recording; recording = null;
                if (old != null) old.Dispose();
                if (path != null) recording = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 32768);
            }
        }
        public List<Block> Drain(int limit = 131072)
        {
            var list = new List<Block>();
            lock (gate)
            {
                while (pending.Count > 0 && limit > 0)
                {
                    Block b = pending.Dequeue(); list.Add(b); queued -= b.Data.Length; limit -= b.Data.Length;
                }
            }
            return list;
        }
        public void Send(byte[] data)
        {
            if (stopped) throw new IOException("连接已关闭");
            try { port.Write(data, 0, data.Length); Push(new Block(true, data)); }
            catch (Exception e) { DriverFailure(e); throw; }
        }
        public void Close()
        {
            stopped = true;
            try { reader?.Join(250); }
            finally
            {
                try { port.Dispose(); }
                finally { reader?.Join(250); Record(null); }
            }
        }
    }
}
