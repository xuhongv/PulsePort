using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Diagnostics;

namespace PulsePort
{
    sealed class AnsiRun
    {
        public int Start;
        public string Fg, Bg;
        public bool Bold;
    }
    sealed partial class LogLine
    {
        public DateTime When;
        public bool Tx;
        public long Offset;
        public StringBuilder Ascii;
        public StringBuilder Buffer = new StringBuilder();
        public List<AnsiRun> Styles = new List<AnsiRun>();
        public override string ToString() => Buffer.ToString();
    }
    sealed class DecoderStream
    {
        readonly Decoder decoder;
        readonly Action<LogLine> add;
        readonly bool tx;
        readonly bool color;
        LogLine line;
        public LogLine Active => line;
        public void BreakLine() { line = null; cr = false; }
        bool cr, bold;
        int escape;
        string seq = "", fg, bg;
        static readonly string[] palette ={"#526274","#FF707E","#54DE99","#F6CB6B","#679FFF","#C699FF","#43D3DD","#D2DCEA",
        "#8C9CB2","#FF969C","#81F8AE","#FFE992","#90BBFF","#E6AAFF","#7FF7FA","#FFFFFF"};
        public DecoderStream(string enc, bool tx, bool color, Action<LogLine> add)
        {
            decoder = Wire.Codec(enc).GetDecoder(); this.tx = tx; this.color = color; this.add = add;
        }
        static string Color256(int v)
        {
            if (v < 0 || v > 255) return null;
            if (v < 16) return palette[v];
            if (v >= 232) return "#" + ((8 + 10 * (v - 232)) * 0x10101).ToString("X6");
            int[] c = { 0, 95, 135, 175, 215, 255 }; v -= 16;
            return $"#{c[v / 36]:X2}{c[(v / 6) % 6]:X2}{c[v % 6]:X2}";
        }
        void Sgr()
        {
            if (!color) return;
            int[] a = seq.Split(';').Select(s => int.TryParse(s, out int n) ? n : 0).ToArray();
            for (int i = 0; i < a.Length; i++)
            {
                int v = a[i];
                if (v == 0) { fg = bg = null; bold = false; }
                else if (v == 1) bold = true;
                else if (v == 22) bold = false;
                else if (v == 39) fg = null;
                else if (v == 49) bg = null;
                else if (v >= 30 && v <= 37) fg = palette[v - 30];
                else if (v >= 90 && v <= 97) fg = palette[v - 82];
                else if (v >= 40 && v <= 47) bg = palette[v - 40];
                else if (v >= 100 && v <= 107) bg = palette[v - 92];
                else if ((v == 38 || v == 48) && i + 2 < a.Length)
                {
                    string rgb = null;
                    if (a[i + 1] == 5) { rgb = Color256(a[i + 2]); i += 2; }
                    else if (a[i + 1] == 2 && i + 4 < a.Length)
                    {
                        rgb = $"#{a[i + 2] & 255:X2}{a[i + 3] & 255:X2}{a[i + 4] & 255:X2}"; i += 4;
                    }
                    if (v == 38) fg = rgb; else bg = rgb;
                }
            }
        }
        public void Feed(Block b)
        {
            var chars = new char[b.Data.Length * 2 + 4];
            int n = decoder.GetChars(b.Data, 0, b.Data.Length, chars, 0, false);
            for (int j = 0; j < n; j++)
            {
                char c = chars[j];
                if (escape == 1) { escape = c == '[' ? 2 : c == ']' ? 3 : 0; seq = ""; continue; }
                if (escape == 2)
                {
                    if (c >= '@' && c <= '~') { if (c == 'm') Sgr(); escape = 0; }
                    else if (seq.Length < 96) seq += c; else escape = 0;
                    continue;
                }
                if (escape >= 3)
                {
                    if (c == 7 || (escape == 4 && c == '\\')) escape = 0;
                    else if (c == 10 || seq.Length > 512) escape = 0;
                    else { escape = c == 27 ? 4 : 3; seq += "."; }
                    continue;
                }
                if (c == 27) { escape = 1; continue; }
                if (c == '\n' && cr) { cr = false; continue; }
                cr = c == '\r';
                if (line == null)
                {
                    line = new LogLine { Tx = tx, When = b.When }; add(line);
                }
                if (c == '\r' || c == '\n') { line = null; continue; }
                int len = line.Buffer.Length;
                if (c == '\b')
                {
                    if (len > 0) { line.Buffer.Length--; line.Styles.RemoveAll(i => i.Start >= len - 1); }
                    continue;
                }
                if (color)
                {
                    AnsiRun last = line.Styles.Count == 0 ? null : line.Styles[line.Styles.Count - 1];
                    if (last == null ? (fg != null || bg != null || bold) : (fg != last.Fg || bg != last.Bg || bold != last.Bold))
                        line.Styles.Add(new AnsiRun { Start = len, Fg = fg, Bg = bg, Bold = bold });
                }
                if (c == '\t') line.Buffer.Append(' ', 4 - len % 4);
                else if (c < 32) line.Buffer.Append((char)(0x2400 + c));
                else line.Buffer.Append(c);
                if (line.Buffer.Length >= 1024 && !char.IsHighSurrogate(c)) line = null;
            }
        }
    }
    sealed partial class Transcript
    {
        public readonly List<LogLine> Raw = new List<LogLine>();
        public List<LogLine> Lines { get; private set; }
        public long Omitted;
        readonly DecoderStream rx, tx;
        readonly bool hex;
        public bool Hex => hex;
        long rxOffset, txOffset;
        readonly int filter;
        LogLine tail;
        int hexCount;
        public Transcript(bool hex, string enc, bool ansi, int filter)
        {
            Lines = Raw; this.hex = hex; this.filter = filter;
            rx = new DecoderStream(enc, false, ansi, Raw.Add); tx = new DecoderStream(enc, true, ansi, Raw.Add);
        }
        public int DirtyFrom(bool sending)
        {
            LogLine line = hex ? tail : (sending ? tx : rx).Active;
            if (line == null) return Raw.Count;
            int i = Raw.LastIndexOf(line); return i < 0 ? Raw.Count : i;
        }
        public void Feed(Block b)
        {
            if ((filter == 1 && b.Tx) || (filter == 2 && !b.Tx)) return;
            if (!hex)
            {
                if (b.Tx) { rx.BreakLine(); tx.BreakLine(); } else tx.BreakLine();
                (b.Tx ? tx : rx).Feed(b);
            }
            else
            {
                foreach (byte v in b.Data)
                {
                    if (tail == null || tail.Tx != b.Tx || hexCount == 16)
                    {
                        tail = new LogLine { Tx = b.Tx, When = b.When, Offset = b.Tx ? txOffset : rxOffset, Ascii = new StringBuilder(16) }; Raw.Add(tail); hexCount = 0;
                    }
                    if (hexCount++ > 0) tail.Buffer.Append(' ');
                    tail.Buffer.Append(HexTable[v]); tail.Ascii.Append(v >= 32 && v <= 126 ? (char)v : '·');
                    if (b.Tx) txOffset++; else rxOffset++;
                }
            }
            if (Raw.Count > 20000) { int count = Raw.Count - 16000; Omitted += count; Raw.RemoveRange(0, count); }
        }
        static readonly string[] HexTable = Enumerable.Range(0, 256).Select(x => x.ToString("X2")).ToArray();
    }

    sealed class Terminal : FrameworkElement
    {
        public readonly System.Windows.Controls.Primitives.ScrollBar Bar = new System.Windows.Controls.Primitives.ScrollBar();
        public Transcript Model;
        public double Size = 14;
        public bool Stamp = true, Ansi = true, Follow = true;
        public Action<bool> Scrolled;
        public Action<string> State;
        public Action<string> Notify;
        readonly Typeface face = new Typeface("Consolas, Microsoft YaHei UI");
        int pitch => (int)Size + 9;
        double unit => Size * .55;
        double margin => Stamp ? unit * 18 + 42 : unit * 4 + 30;
        bool offset => Model?.Hex == true && ActualWidth - margin > unit * 59;
        double left => margin + (offset ? unit * 10 : 0);
        int columns = 80, visible = 15;
        struct Part { public int Index, Start, Len; }
        struct Hit { public int Index, Start, Len, Last, Until; }
        readonly List<Part> parts = new List<Part>();
        readonly List<Hit> hits = new List<Hit>();
        int current = -1;
        string query = "";
        bool sensitive, regex, setting;
        int anchor = -1, end = -1, aChar, eChar;
        long lastOmitted;
        int top = 0;
        public Terminal()
        {
            Focusable = true; ClipToBounds = true; Cursor = Cursors.IBeam;
            Bar.SmallChange = 1;
            Bar.ValueChanged += (s, e) => { if (!setting) Go((int)Math.Round(Bar.Value), true); };
            SizeChanged += (s, e) => LayoutRows(true);
            MouseWheel += (s, e) => Go(top - Math.Sign(e.Delta) * 4, true);
            MouseLeftButtonDown += (s, e) =>
            {
                Focus(); CaptureMouse(); Pick(e.GetPosition(this)); anchor = end; aChar = eChar;
                if (e.ClickCount == 2 && anchor >= 0) { aChar = 0; eChar = Model.Lines[end].Buffer.Length; }
                InvalidateVisual();
            };
            MouseMove += (s, e) =>
            {
                if (IsMouseCaptured)
                {
                    Point p = e.GetPosition(this);
                    if (p.Y < 0) Go(top - 1, true); else if (p.Y > ActualHeight) Go(top + 1, true);
                    Pick(p); InvalidateVisual();
                }
            };
            MouseLeftButtonUp += (s, e) => ReleaseMouseCapture();
            KeyDown += (s, e) =>
            {
                if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C) { Copy(); e.Handled = true; }
                if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.A) { SelectAll(); e.Handled = true; }
                if (e.Key == Key.End) Go(parts.Count, true);
                if (e.Key == Key.Home) Go(0, true);
                if (e.Key == Key.PageUp) Go(top - visible, true);
                if (e.Key == Key.PageDown) Go(top + visible, true);
            };
        }
        void Pick(Point p)
        {
            if (parts.Count == 0) { end = -1; return; }
            var r = parts[Math.Max(0, Math.Min(parts.Count - 1, top + (int)(p.Y / pitch)))];
            end = r.Index; eChar = r.Start; double x = p.X - left;
            var buf = Model.Lines[end].Buffer;
            while (eChar < r.Start + r.Len) { double w = WidthOf(buf[eChar]) * unit; if (x < w / 2) break; x -= w; eChar++; }
        }
        public void SelectAll() { if (Model.Lines.Count == 0) return; anchor = 0; end = Model.Lines.Count - 1; aChar = 0; eChar = Model.Lines[end].Buffer.Length; InvalidateVisual(); }
        bool Selection(int index, out int l, out int h)
        {
            l = h = 0;
            if (anchor < 0 || end < 0 || index < Math.Min(anchor, end) || index > Math.Max(anchor, end)) return false;
            bool forward = anchor < end || (anchor == end && aChar < eChar);
            int n = Model.Lines[index].Buffer.Length;
            l = index == Math.Min(anchor, end) ? Math.Min(n, forward ? aChar : eChar) : 0;
            h = index == Math.Max(anchor, end) ? Math.Min(n, forward ? eChar : aChar) : n;
            return h > l;
        }
        public string SelectedText()
        {
            if (anchor < 0 || end < 0) return "";
            var b = new StringBuilder();
            for (int i = Math.Min(anchor, end); i <= Math.Max(anchor, end); i++)
            {
                if (i > Math.Min(anchor, end)) b.AppendLine();
                if (Selection(i, out int l, out int h)) b.Append(Model.Lines[i].Buffer.ToString(l, h - l));
            }
            return b.ToString();
        }
        public void Copy()
        {
            string value = SelectedText();
            if (value.Length > 0) try { Clipboard.SetText(value); Notify?.Invoke("已复制选中内容"); } catch (Exception e) { Notify?.Invoke(e.Message); }
        }
        static int WidthOf(char c) => char.IsLowSurrogate(c) ? 0 : c >= 0x2E80 ? 2 : 1;
        void Go(int pos, bool manual = false)
        {
            top = Math.Max(0, Math.Min(pos, parts.Count - visible));
            setting = true; Bar.Value = top; setting = false;
            if (manual) { Follow = top == Math.Max(0, parts.Count - visible); Scrolled?.Invoke(Follow); }
            InvalidateVisual();
        }
        public void Bottom() { Follow = true; Go(parts.Count); }
        public void LayoutRows(bool reset, int from = 0)
        {
            if (Model == null) return;
            if (anchor >= Model.Lines.Count || end >= Model.Lines.Count) anchor = end = -1;
            int cols = Math.Max(20, (int)((ActualWidth - left - 14) / unit));
            visible = Math.Max(1, (int)(ActualHeight / pitch));
            if (cols != columns || Model.Omitted != lastOmitted) { reset = true; columns = cols; lastOmitted = Model.Omitted; }
            if (reset) { parts.Clear(); anchor = end = -1; from = 0; }
            else while (parts.Count > 0 && parts[parts.Count - 1].Index >= from) parts.RemoveAt(parts.Count - 1);
            for (int i = from; i < Model.Lines.Count; i++)
            {
                var buf = Model.Lines[i].Buffer; int start = 0, w = 0;
                for (int j = 0; j < buf.Length; j++)
                {
                    int next = WidthOf(buf[j]);
                    if (w + next > columns) { parts.Add(new Part { Index = i, Start = start, Len = j - start }); start = j; w = 0; }
                    w += next;
                }
                parts.Add(new Part { Index = i, Start = start, Len = buf.Length - start });
            }
            setting = true; Bar.ViewportSize = visible; Bar.LargeChange = visible; Bar.Maximum = Math.Max(0, parts.Count - visible); setting = false;
            Go(Follow ? parts.Count : top);
            if (query != "") Find(query, sensitive, regex, false, from);
        }
        public void Find(string s, bool matchCase, bool re, bool jump, int from = 0)
        {
            query = s; sensitive = matchCase; regex = re;
            string needle = null;
            if (Model.Hex && !re && s.Length > 0 && s.Length <= 4096)
            {
                try { needle = Wire.Show(Wire.Hex(s)); } catch (FormatException) { }
                if (string.IsNullOrEmpty(needle)) needle = null;
                if (needle != null) from = Math.Max(0, from - 1 - needle.Length / 48);
            }
            if (jump) current = -1;
            if (from == 0) hits.Clear(); else while (hits.Count > 0 && hits[hits.Count - 1].Index >= from) hits.RemoveAt(hits.Count - 1);
            if (s != "")
            {
                try
                {
                    var watch = Stopwatch.StartNew();
                    Regex pattern = re ? new Regex(s, matchCase ? RegexOptions.None : RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(25)) : null;
                    for (int i = from; i < Model.Lines.Count && hits.Count < 20000; i++)
                    {
                        if (watch.ElapsedMilliseconds > 120) throw new RegexMatchTimeoutException();
                        string t = Model.Lines[i].ToString();
                        if (needle != null)
                        {
                            // Only the last few bytes can straddle the next 16-byte row.
                            int first = i;
                            var bytes = new StringBuilder(t);
                            while (i + 1 < Model.Lines.Count && Model.Lines[i + 1].Tx == Model.Lines[first].Tx)
                                bytes.Append(' ').Append(Model.Lines[++i].Buffer);
                            t = bytes.ToString();
                            int at = 0;
                            while ((at = t.IndexOf(needle, at, StringComparison.Ordinal)) >= 0 && hits.Count < 20000)
                            {
                                int stop = at + needle.Length;
                                hits.Add(new Hit { Index = first + at / 48, Start = at % 48, Len = needle.Length, Last = first + (stop - 1) / 48, Until = (stop - 1) % 48 + 1 });
                                at = stop;
                            }
                            continue;
                        }
                        if (re)
                        {
                            for (var m = pattern.Match(t); m.Success && hits.Count < 20000; m = m.NextMatch())
                            {
                                if (m.Length > 0) hits.Add(new Hit { Index = i, Start = m.Index, Len = m.Length });
                            }
                        }
                        else
                        {
                            int at = 0;
                            while ((at = t.IndexOf(s, at, matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)) >= 0 && hits.Count < 20000)
                            {
                                hits.Add(new Hit { Index = i, Start = at, Len = s.Length }); at += s.Length;
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is ArgumentException || ex is RegexMatchTimeoutException)
                {
                    hits.Clear(); State?.Invoke(ex is ArgumentException ? "表达式错误" : "搜索超时"); InvalidateVisual(); return;
                }
            }
            if (hits.Count == 0) current = -1;
            else if (current < 0 || current >= hits.Count) current = 0;
            if (jump && hits.Count > 0) Next(0); else UpdateCount();
            InvalidateVisual();
        }
        void UpdateCount() => State?.Invoke(query == "" ? "" : $"{current + 1} / {hits.Count}" + (hits.Count == 20000 ? "+" : ""));
        public void Next(int delta)
        {
            if (hits.Count == 0) return;
            current = (current + delta + hits.Count) % hits.Count;
            var h = hits[current]; int row = parts.FindIndex(p => p.Index == h.Index && h.Start >= p.Start && h.Start < p.Start + p.Len);
            Follow = false; Scrolled?.Invoke(false); Go(row - visible / 3); UpdateCount();
        }
        FormattedText Format(string s, Brush brush, double sz) => new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, sz, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(UI.B("#0B111B"), null, new Rect(RenderSize));
            if (Model == null) return;
            double y = 3;
            for (int k = top; k < Math.Min(parts.Count, top + visible); k++, y += pitch)
            {
                var p = parts[k]; var row = Model.Lines[p.Index];
                if (p.Start == 0)
                {
                    if (Stamp) dc.DrawText(Format(row.When.ToString("HH:mm:ss.fff"), UI.B("#7588A2"), Size - 1), new Point(14, y + 1));
                    dc.DrawText(Format(row.Tx ? "TX ›" : "RX ‹", UI.B(row.Tx ? "#A89BFF" : "#3CDBBC"), Size - 1), new Point(margin - unit * 5 - 3, y + 1));
                    if (offset) dc.DrawText(Format(row.Offset.ToString("X8"), UI.B("#6E86A2"), Size - 1), new Point(margin, y + 1));
                    if (Model.Hex && columns >= 68)
                    {
                        dc.DrawLine(new Pen(UI.B("#263447"), 1), new Point(left + unit * 49, y), new Point(left + unit * 49, y + pitch));
                        dc.DrawText(Format(row.Ascii.ToString(), UI.B("#92C2CC"), Size), new Point(left + unit * 51, y));
                    }
                }
                if (p.Len == 0) continue;
                string s = row.Buffer.ToString(p.Start, p.Len);
                string color = row.DefaultInk(Ansi && !Model.Hex);
                var f = Format(s, UI.B(color), Size); Point origin = new Point(left, y);
                void Mark(int start, int stop, string back, string front, bool bold = false)
                {
                    int l = Math.Max(start - p.Start, 0), n = Math.Min(p.Len, stop - p.Start) - l;
                    if (n <= 0) return;
                    if (bold) f.SetFontWeight(FontWeights.Bold, l, n);
                    if (front != null || back != null) f.SetForegroundBrush(UI.ReadableInk(front ?? color, back), l, n);
                    if (back != null) dc.DrawGeometry(UI.B(back), null, f.BuildHighlightGeometry(origin, l, n));
                }
                for (int j = 0; j < row.Styles.Count; j++)
                {
                    AnsiRun st = row.Styles[j]; Mark(st.Start, j + 1 < row.Styles.Count ? row.Styles[j + 1].Start : row.Buffer.Length, st.Bg, st.Fg, st.Bold);
                }
                int lo = 0, hi = hits.Count;
                while (lo < hi) { int mid = (lo + hi) / 2; if (Math.Max(hits[mid].Index, hits[mid].Last) < p.Index) lo = mid + 1; else hi = mid; }
                for (int j = lo; j < hits.Count && hits[j].Index <= p.Index; j++)
                {
                    var h = hits[j];
                    int start = p.Index > h.Index ? 0 : h.Start;
                    int stop = h.Last > h.Index ? (p.Index == h.Last ? h.Until : row.Buffer.Length) : h.Start + h.Len;
                    Mark(start, stop, j == current ? "#FACC68" : "#796333", j == current ? "#101923" : "#FFFFFF");
                }
                if (Selection(p.Index, out int l, out int r)) Mark(l, r, "#245778", "#FFFFFF");
                dc.DrawText(f, origin);
            }
        }
    }
}
