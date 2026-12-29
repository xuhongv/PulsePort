using System;
using System.Linq;
using System.IO.Ports;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text;
using Microsoft.Win32;
using static PulsePort.UI;

namespace PulsePort
{
    partial class Shell
    {
        bool Online => link != null;
        bool allowClose;
        bool reviewing;
        string[] displayedPorts;
        Func<string[]> scanPorts = SerialPort.GetPortNames;
        Action<SerialLink> openPort = port => port.Open();
        Action<SerialLink, byte[]> writePort = (port, data) => port.Send(data);
        void RefreshPorts(bool manual)
        {
            if (Online || changing) return;
            string[] names;
            try
            {
                names = scanPorts().Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(p => p.Trim().ToUpperInvariant()).Distinct()
                    .OrderBy(p => p.Length).ThenBy(p => p, StringComparer.Ordinal).ToArray();
            }
            catch (Exception e)
            {
                // A failed scan is not evidence that no ports exist.
                if (manual) Info("刷新串口失败，已保留上次列表 · " + e.Message);
                return;
            }

            bool changed = displayedPorts == null || !displayedPorts.SequenceEqual(names);
            if (!manual && !changed) return;

            string old = ports.Text.Trim().ToUpperInvariant();
            bool editing = !manual && ports.IsKeyboardFocusWithin && !ports.IsDropDownOpen
                && displayedPorts != null && !displayedPorts.Contains(old);
            string draft = ports.Text;
            if (changed)
            {
                displayedPorts = names;
                ports.ItemsSource = names;
            }
            if (editing) ports.Text = draft;
            else if (names.Length > 0)
            {
                int previous = Array.IndexOf(names, old);
                ports.SelectedIndex = previous < 0 ? 0 : previous;
                ports.Text = names[ports.SelectedIndex];
            }
            else
            {
                ports.SelectedIndex = -1;
                ports.Text = "";
                if (manual) PresentNotice(new PortNotice("未检测到可用串口", "当前可用串口", "0 个",
                    "请检查设备供电、USB 连接和串口驱动。", "连接设备后，点击「刷新」重新扫描。", true));
            }
        }
        void LinesChanged() { try { link?.Lines(dtr.IsChecked == true, rts.IsChecked == true); } catch (Exception e) { link?.DriverFailure(e); if (link?.Fault == null) Info(e.Message); } }
        void Save()
        {
            pref.Baud = baud.Text; pref.Port = ports.Text; pref.Parity = parity.SelectedIndex; pref.Stop = stop.SelectedIndex; pref.Bits = bits.SelectedIndex + 5;
            pref.Encoding = codec.Text; pref.Color = colors.IsChecked == true; if (!reviewing) pref.Time = timeCheck.IsChecked == true; pref.Font = (int)term.Size;
            if (!sendMode.On) pref.End = endMode.SelectedIndex;
            if (!testing) try { pref.Save(); } catch (Exception e) { Info("保存配置失败 · " + e.Message); }
        }
        void UpdateState()
        {
            foreach (var f in new Control[] { ports, baud, bits, stop, parity, refresh }) f.IsEnabled = !Online && !changing;
            dtr.IsEnabled = !changing; rts.IsEnabled = !changing;
            loadFile.IsEnabled = !changing && !Online;
            connect.IsEnabled = !changing;
            connect.Content = changing ? "处理中…" : link == null ? "打开串口   F5" : "关闭串口   F5";
            connect.Background = B(link == null ? Accent : "#FF8391");
            status.Text = changing ? "处理中" : Online ? ports.Text + "  已连接" : reviewing ? "离线查看" : "未连接";
            statusDot.Background = status.Foreground = B(Online ? Accent : Muted);
            statusConfig.Text = Online ? $"{ports.Text}   ·   {baud.Text}   ·   {bits.Text}{"NOEMS"[parity.SelectedIndex]}{stop.Text}" : reviewing ? "FILE   ·   本地记录" : "串口未打开";
            UpdateSendButtons();
            repeatBtn.Content = cycling ? "停止循环" : "循环发送";
            repeatBtn.Foreground = B(cycling ? "#FF8C99" : Ink); period.IsEnabled = !cycling;
            rec.IsEnabled = link != null && !changing; rec.Content = Row(Icon("\uE7C8", 14, link?.Recording == true ? "#FF8391" : Muted).Space(0, 0, 6), Label(link?.Recording == true ? "停止录制" : "录制", 13, link?.Recording == true ? "#FF8391" : Muted));
            rec.Foreground = B(link?.Recording == true ? "#FF8391" : Ink);
            hold.Content = Row(Icon(paused ? "\uE768" : "\uE769", 13, paused ? Accent : Muted).Space(0, 0, 6), Label(paused ? "继续" : "暂停", 13, paused ? Accent : Muted)); Active(hold, paused);

            Stats();
        }
        void Stats()
        {
            rxTotal.Text = "↓ RX  " + rx.ToString("N0") + " B"; txTotal.Text = "↑ TX  " + tx.ToString("N0") + " B";
            int pins = link?.Pins ?? 0;
            pinC.Foreground = B(pins > 0 && (pins & 1) > 0 ? Accent : Dim); pinD.Foreground = B(pins > 0 && (pins & 2) > 0 ? Accent : Dim); pinR.Foreground = B(pins > 0 && (pins & 4) > 0 ? Accent : Dim);
            if (Online) { var dt = DateTime.Now - start; elapsed.Text = ((long)dt.TotalHours).ToString("00") + dt.ToString(@"\:mm\:ss"); }
            if (!Online) rate.Text = "0 B/s";
            UpdateEmptyState();
            bool cut = history.Evicted > 0 || term.Model.Omitted > 0;
            limit.Text = (paused ? "已暂停  ·  " : "") + (cut ? "仅保留最新数据  ·  " : "") + term.Model.Lines.Count.ToString("N0") + " 行   /   " + (history.Bytes / 1024.0).ToString("0.#") + " KiB";
            limit.Foreground = B(cut || paused ? "#F4C871" : Muted);
            limit.ToolTip = "缓存最多 2 MiB 或 16,384 个数据块，显示最近 16,000–20,000 行。连续采集请使用录制。";
        }
        void Started()
        {
            if (reviewing) { term.Stamp = pref.Time; timeCheck.IsChecked = pref.Time; timeCheck.IsEnabled = true; }
            reviewing = false; start = lastRate = DateTime.Now; rx = tx = lastRx = 0; rate.Text = "0 B/s"; paused = false;
            selectedColors.Clear(); Clear(); UpdateState(); ShowPage(0);
        }
        async void ToggleConnect()
        {
            if (changing) return;
            if (link != null) { if (!HandleFailure()) await Disconnect(); return; }
            try
            {
                if (string.IsNullOrWhiteSpace(ports.Text)) throw new ArgumentException("请先选择串口");
                if (!int.TryParse(baud.Text, out var speed)) throw new ArgumentException("请输入正整数波特率");
                if (stop.SelectedIndex == 1 && bits.SelectedIndex != 0 || stop.SelectedIndex == 2 && bits.SelectedIndex == 0) throw new ArgumentException("1.5 停止位仅搭配 5 数据位，5 数据位不能搭配 2 停止位");
                var conn = new SerialLink(ports.Text.Trim(), speed, bits.SelectedIndex + 5, (Parity)parity.SelectedIndex, new[] { StopBits.One, StopBits.OnePointFive, StopBits.Two }[stop.SelectedIndex], dtr.IsChecked == true, rts.IsChecked == true);
                changing = true; UpdateState();
                await Task.Run(() => openPort(conn));
                link = conn; Save(); Started();
            }
            catch (Exception e)
            {
                if (!exiting)
                {
                    string name = string.IsNullOrWhiteSpace(ports.Text) ? "未选择串口" : ports.Text.Trim();
                    string hint = e is ArgumentException ? "请检查串口和通信参数后重试。" :
                        "请检查设备是否已连接，或关闭正在占用该串口的程序。";
                    PresentNotice(new PortNotice("打开串口失败", "串口与波特率", name + "  ·  " + baud.Text + " bps", e.Message, hint));
                }
            }
            finally { changing = false; UpdateState(); if (exiting) _ = Dispatcher.BeginInvoke(new Action(Close)); }
        }
        async Task Disconnect()
        {
            if (changing) return;
            changing = true; StopCycle();
            var old = link; UpdateState();
            if (old != null)
            {
                try { await Task.Run(() => old.Close()); } catch (Exception e) { Info("关闭串口 · " + e.Message); }
                Append(old.Drain(int.MaxValue)); link = null;
            }
            changing = false; if (paused) { paused = false; Rebuild(); }
            UpdateState();
            if (exiting) _ = Dispatcher.BeginInvoke(new Action(Close));
        }
        async void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (allowClose || testing) return;
            if (changing) { exiting = true; e.Cancel = true; return; }
            timer.Stop(); Save();
            if (!Online) return;
            e.Cancel = true; exiting = true; await Disconnect(); allowClose = true;
        }
        void Append(IEnumerable<Block> blocks)
        {
            bool any = false, rebuild = false;
            int from = term.Model.Raw.Count;
            foreach (Block b in blocks)
            {
                any = true; rebuild |= history.Add(b);
                if (b.Tx) tx += b.Data.Length; else rx += b.Data.Length;
                if (!paused && !rebuild) { from = Math.Min(from, term.Model.DirtyFrom(b.Tx)); term.Model.Feed(b); }
            }
            if (!any) return;
            if (!paused) paletteDirty = true;
            if (!paused) { if (rebuild) Rebuild(); else term.LayoutRows(false, term.Model.UpdateVisible(from)); }
            Stats();
        }
        List<Block> frozen;
        void Pause()
        {
            paused = !paused; frozen = paused ? history.Items.ToList() : null;
            if (!paused) Rebuild(); UpdateState();
        }
        void Clear()
        {
            history.Clear(); frozen = paused ? new List<Block>() : null; term.Follow = true; follow.IsChecked = true;
            Rebuild();
        }
        void Rebuild()
        {
            if (!ready) return;
            colors.IsEnabled = !viewMode.On;
            term.Ansi = colors.IsChecked == true;
            var model = new Transcript(viewMode.On, codec.Text, term.Ansi, filter.SelectedIndex);
            foreach (var b in (IEnumerable<Block>)frozen ?? history.Items) model.Feed(b);
            term.Model = model; paletteDirty = true; ApplyColorFilter();
        }
        void Lookup() { searchAt = default(DateTime); term.Find(search.Text, matchCase.IsChecked == true, regex.IsChecked == true, true); }
        void Zoom(int step) { term.Size = Math.Max(11, Math.Min(22, term.Size + step)); term.LayoutRows(true); }
        byte[] Payload() => Wire.Packet(editor.Text, sendMode.On, codec.Text, endMode.SelectedIndex, checksum.SelectedIndex);
        void SendOnce()
        {
            if (!Online || cycling || sending || changing || hexInvalid) return;
            try { _ = Write(Payload()); } catch (Exception e) { Info(e.Message); }
        }
        int interval;
        void Repeat()
        {
            if (cycling) { StopCycle(); UpdateState(); return; }
            if (!Online || changing || sending || hexInvalid) return;
            if (!int.TryParse(period.Text, out interval) || interval < 50 || interval > 86400000) { Info("循环间隔范围为 50–86400000 ms"); return; }
            try
            {
                var bytes = Payload();
                cycleToken = new System.Threading.CancellationTokenSource(); cycling = true;
                UpdateState(); Info("按启动时的内容循环发送，修改内容后请重新启动");
                _ = Cycle(bytes, interval, cycleToken.Token);
            }
            catch (Exception e) { Info(e.Message); }
        }
        System.Threading.CancellationTokenSource cycleToken;
        void StopCycle()
        {
            cycling = false; cycleToken?.Cancel(); cycleToken?.Dispose(); cycleToken = null;
        }
        async Task Cycle(byte[] bytes, int ms, System.Threading.CancellationToken token)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew(); long target = 0;
            try
            {
                while (cycling && !token.IsCancellationRequested && Online && !changing)
                {
                    await Write(bytes);
                    if (token.IsCancellationRequested || !cycling) break;
                    target += ms;
                    if (target <= watch.ElapsedMilliseconds) target = watch.ElapsedMilliseconds + ms;
                    await Task.Delay((int)Math.Max(1, target - watch.ElapsedMilliseconds), token);
                }
            }
            catch (OperationCanceledException) { }
        }
        async Task Write(byte[] bytes)
        {
            if (sending || changing) return;
            sending = true; send.IsEnabled = false;
            var s = link;
            try
            {
                if (s != null) await Task.Run(() => writePort(s, bytes));
            }
            catch (Exception ex) { if (s == link && !changing) { StopCycle(); if (!HandleFailure()) Info("发送失败 · " + ex.Message); } }
            finally { sending = false; UpdateState(); }
        }
        bool HandleFailure()
        {
            var failure = link?.Fault;
            if (failure == null || changing || exiting) return false;
            // Mark the session closing before entering ShowDialog's nested dispatcher.
            _ = Disconnect();
            toast.Visibility = Visibility.Collapsed;
            PresentFailure(failure);
            return true;
        }
        void Tick()
        {
            var now = DateTime.Now;
            if (now > toastUntil) toast.Visibility = Visibility.Collapsed;
            if (searchAt != default(DateTime) && now >= searchAt) Lookup();
            if (changing) return;
            if (link != null)
            {
                if (HandleFailure()) return;
                Append(link.Drain());
                if (link.Warning != null) { Info(link.Warning); link.Warning = null; UpdateState(); }

            }

            if ((now - lastRate).TotalSeconds >= 1)
            {
                if (Online)
                {
                    rate.Text = ((rx - lastRx) / (now - lastRate).TotalSeconds).ToString("N0") + " B/s"; lastRx = rx; Stats();
                }
                else RefreshPorts(false);
                RefreshOpenPalette();
                lastRate = now;
            }
        }
        void OpenLog()
        {
            if (Online || changing) return;
            var dlg = new OpenFileDialog { Filter = "串口采集文件|*.log;*.txt;*.bin;*.dat;*.csv|所有文件|*.*" };
            if (dlg.ShowDialog(this) != true || Online || changing) return;
            Attempt(() => ReadLog(dlg.FileName));
        }
        void ReadLog(string path)
        {
            const int max = 2097152;
            var blocks = new List<Block>();
            long offset;
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long remaining = Math.Min(max, f.Length);
                offset = f.Length - remaining;
                f.Position = offset;
                while (remaining > 0)
                {
                    var data = new byte[Math.Min(8192, remaining)];
                    int n = f.Read(data, 0, data.Length); if (n == 0) break;
                    if (n < data.Length) Array.Resize(ref data, n);
                    blocks.Add(new Block(false, data)); remaining -= n;
                }
            }
            if (blocks.Count == 0) throw new IOException("文件没有数据");
            if (!reviewing) pref.Time = timeCheck.IsChecked == true;
            selectedColors.Clear(); paused = false; reviewing = true; rx = tx = lastRx = 0; elapsed.Text = "00:00:00"; Clear();
            filter.SelectedIndex = 0;
            timeCheck.IsEnabled = false; timeCheck.IsChecked = term.Stamp = false;
            viewMode.Set(Path.GetExtension(path).Equals(".bin", StringComparison.OrdinalIgnoreCase));
            ShowPage(0); history.Evicted = offset; Append(blocks); UpdateState();
            Info(Path.GetFileName(path) + (offset > 0 ? "  ·  仅载入最后 2 MiB" : "  ·  已作为 RX 数据载入"));
        }
        void Record()
        {
            if (link == null) return;
            try
            {
                if (link.Recording) { link.Record(null); Info("原始接收文件已保存"); }
                else
                {
                    var dlg = new SaveFileDialog { Filter = "原始 RX 数据|*.bin", FileName = "RX_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bin" };
                    if (dlg.ShowDialog(this) == true && link != null) link.Record(dlg.FileName);
                }
            }
            catch (Exception e) { Info(e.Message); }
            UpdateState();
        }
        void Export()
        {
            var dlg = new SaveFileDialog { Filter = "当前终端文本|*.txt|缓存 RX 原始字节|*.bin", FileName = "PulsePort_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                WriteExport(dlg.FileName, dlg.FilterIndex == 2);
                Info("已导出到 " + dlg.FileName);
            }
            catch (Exception ex) { Info("导出失败 · " + ex.Message); }
        }
        void WriteExport(string path, bool raw)
        {
            if (raw)
            {
                using (var f = File.Create(path))
                    foreach (var b in (IEnumerable<Block>)frozen ?? history.Items)
                        if (!b.Tx) f.Write(b.Data, 0, b.Data.Length);
            }
            else using (var f = new StreamWriter(path, false, new UTF8Encoding(true)))
                foreach (var r in term.Model.Lines)
                    f.WriteLine((term.Stamp ? r.When.ToString("HH:mm:ss.fff ") : "") + (r.Tx ? "TX  " : "RX  ") + r);
        }
        void Shortcuts(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && colorPopup.IsOpen) colorPopup.IsOpen = false;
            else if (e.Key == Key.F1) Help();
            else if (e.Key == Key.F5) ToggleConnect();
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O) OpenLog();
            else if (e.Key == Key.F3) { ShowPage(0); term.Next(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1); }
            else if (e.Key == Key.Escape) { if (cycling) Repeat(); else if (search.Text != "") search.Clear(); else ShowPage(0); }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { ShowPage(0); search.Focus(); search.SelectAll(); }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.L && page == 0) Clear();
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Space && page == 0) Pause();
            else return;
            e.Handled = true;
        }
    }
}
