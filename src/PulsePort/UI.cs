using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using System.Windows.Input;
using System.Windows.Shell;
using System.Reflection;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.IO.Ports;
using System.IO;
using System.Text;
using System.Globalization;
using Microsoft.Win32;
using static PulsePort.UI;
[assembly: AssemblyTitle("PulsePort 串口调试助手")]
[assembly: AssemblyProduct("PulsePort")]
[assembly: AssemblyVersion("1.5.0.0")]
namespace PulsePort
{
    static partial class UI
    {
        public const string Accent = "#3DDDBD", Ink = "#DDE7F3", Muted = "#94A6BC", Line = "#253246", PanelBg = "#111C2A", Bg = "#0B111B", Dim = "#72869F", Blue = "#AB9EFF";
        static Dictionary<string, SolidColorBrush> brushes = new Dictionary<string, SolidColorBrush>();
        public static SolidColorBrush B(string c)
        {
            if (tones.TryGetValue(c, out var tone)) return tone;
            if (!brushes.TryGetValue(c, out var b))
            {
                b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze();
                if (brushes.Count > 2048) brushes.Clear(); brushes[c] = b;
            }
            return b;
        }
        public static T Space<T>(this T e, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
        public static T Tip<T>(this T e, string s) where T : FrameworkElement { e.ToolTip = s; return e; }
        public static T W<T>(this T e, double w) where T : FrameworkElement { e.Width = w; return e; }
        public static T H<T>(this T e, double h) where T : FrameworkElement { e.Height = h; return e; }
        public static TextBlock Label(string s, double size = 13, string color = Ink, bool bold = false, bool mono = false)
        {
            var t = new TextBlock { Text = s, Foreground = B(color), FontSize = size, VerticalAlignment = VerticalAlignment.Center, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
            if (mono) t.FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"); return t;
        }
        public static TextBlock Icon(string glyph, double size = 15, string color = Muted)
        {
            var t = Label(glyph, size, color); t.FontFamily = new FontFamily("Segoe MDL2 Assets"); return t;
        }
        public static StackPanel Row(params UIElement[] a) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var e in a) if (e != null) p.Children.Add(e); return p; }
        public static StackPanel Col(params UIElement[] a) { var p = new StackPanel(); foreach (var e in a) if (e != null) p.Children.Add(e); return p; }
        public static Grid GridOf(string sizes, bool rows, params UIElement[] a)
        {
            var g = new Grid(); int i = 0;
            foreach (string x in sizes.Split(' '))
            {
                GridLength len = x == "a" ? GridLength.Auto : x == "*" ? new GridLength(1, GridUnitType.Star) : new GridLength(double.Parse(x, CultureInfo.InvariantCulture));
                if (rows) g.RowDefinitions.Add(new RowDefinition { Height = len }); else g.ColumnDefinitions.Add(new ColumnDefinition { Width = len });
                if (i < a.Length && a[i] != null) { if (rows) Grid.SetRow(a[i], i); else Grid.SetColumn(a[i], i); g.Children.Add(a[i]); }
                i++;
            }
            return g;
        }
        public static Grid X(string s, params UIElement[] a) => GridOf(s, false, a);
        public static Grid Y(string s, params UIElement[] a) => GridOf(s, true, a);
        public static Border Box(UIElement e, string bg = PanelBg, double radius = 0, double pad = 0, bool stroke = false) => new Border
        {
            Child = e,
            Background = B(bg),
            CornerRadius = new CornerRadius(radius),
            BorderThickness = new Thickness(stroke ? 1 : 0),
            BorderBrush = B(Line),
            Padding = new Thickness(pad)
        };
        public static Border Divider() => Box(null, Line).W(1).H(18).Space(9, 0, 9);
        public static Button Btn(string text, Action click, string kind = "", string glyph = "")
        {
            var b = new Button { FontSize = 13, HorizontalContentAlignment = HorizontalAlignment.Center, Content = text };
            if (kind == "main") { b.Background = B(Accent); b.Foreground = B("#082622"); b.FontWeight = FontWeights.Bold; }
            if (kind == "line") { b.BorderBrush = B("#304158"); b.Background = B("#182536"); }
            if (kind == "soft") { b.Background = B("#163A3D"); b.Foreground = B(Accent); }
            if (glyph != "")
            {
                var ic = Icon(glyph); ic.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
                b.Content = Row(ic.Space(0, 0, text == "" ? 0 : 7), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            }
            if (click != null) b.Click += (s, e) => click(); return b;
        }
        public static Button Tool(string glyph, string tip, Action f)
        {
            var b = Btn("", f, "", glyph).W(32).Tip(tip); b.Padding = new Thickness(0); return b;
        }
        public static ComboBox Combo(string[] vals, int selected = 0, double width = double.NaN)
        {
            var c = new ComboBox { ItemsSource = vals, SelectedIndex = Math.Max(0, Math.Min(vals.Length - 1, selected)), Width = width };
            c.PreviewMouseWheel += (s, e) => { if (!c.IsDropDownOpen) e.Handled = true; }; return c;
        }
        public static CheckBox Check(string name, bool on = false, Action click = null)
        {
            var c = new CheckBox { Content = name, IsChecked = on }; if (click != null) c.Click += (s, e) => click(); return c;
        }
        public static TextBox Edit(string s = "", bool multi = false)
        {
            var t = new TextBox { Text = s, FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"), FontSize = 14, AcceptsReturn = multi, Height = multi ? double.NaN : 34, TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalScrollBarVisibility = multi ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden };
            if (multi) t.VerticalContentAlignment = VerticalAlignment.Top; return t;
        }
        public static StackPanel Field(string title, FrameworkElement input) => Col(Label(title, 12, Muted).Space(0, 0, 0, 6), input);
        public static TextBlock Title(string text) => Label(text, 15, Ink, true);
        public static Border Dot(string color) => Box(null, color, 4).W(8).H(8).Space(0, 0, 7);
        public static void Active(Button b, bool on) { b.Background = B(on ? "#1B3C42" : "Transparent"); b.Foreground = B(on ? Accent : Muted); }
    }
    class Switcher : Border
    {
        Button a, b;
        public bool On { get; private set; }
        public Action Changed;
        public Switcher(string left, string right, bool initial = false)
        {
            Background = B("#09121E"); Padding = new Thickness(3); CornerRadius = new CornerRadius(7); Height = 34;
            Child = Row(a = Btn(left, () => Set(false)).H(28), b = Btn(right, () => Set(true)).H(28)); Set(initial);
        }
        public void Set(bool val) { bool diff = On != val; On = val; Active(a, !val); Active(b, val); if (diff) Changed?.Invoke(); }
    }
    partial class Shell : Window
    {
        Preferences pref = new Preferences();
        Grid root, pages;
        Button[] nav = new Button[2]; int page;
        Border statusDot, toast;
        TextBlock status, statusConfig, rxTotal, txTotal, rate, elapsed, notice, limit, pinC, pinD, pinR;
        Button connect, refresh, rec, hold, send, repeatBtn, clearOutput;
        ComboBox ports, baud, bits, stop, parity, codec, filter, endMode, checksum;
        CheckBox dtr, rts, timeCheck, colors, follow, matchCase, regex;
        Switcher viewMode, sendMode;
        TextBox search, editor, period;
        TextBlock hits, byteCount, emptyLabel;
        StackPanel chips;
        Grid empty;
        Terminal term = new Terminal();
        History history = new History();
        SerialLink link;
        bool paused, changing, sending, cycling, exiting, ready;
        DateTime start, lastRate, toastUntil, searchAt;
        long rx, tx, lastRx;
        Button loadFile, themeButton;
        FrameworkElement configuration;

        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        readonly bool testing;
        public Shell(bool test = false)
        {
            testing = test;
            PresentFailure = ShowFailure;
            PresentNotice = ShowNotice;
            bool bad = false;
            if (!testing && File.Exists(Preferences.PathName)) try { pref = Preferences.Load(); } catch { bad = true; }
            UseTheme(pref.Light);
            Title = "PulsePort  ·  串口调试助手"; FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"); FontSize = 13;
            Background = B(Bg); Foreground = B(Ink); UseLayoutRounding = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var area = SystemParameters.WorkArea;
            Width = Math.Min(1376, area.Width * .95); Height = Math.Min(864, area.Height * .935);
            MinWidth = Math.Min(930, area.Width * .92); MinHeight = Math.Min(575, area.Height * .90);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 55, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0), ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = false });
            var header = Header(); configuration = Side(); var terminal = MainView();
            pages = new Grid(); foreach (var p in new[] { terminal, LibraryView() }) pages.Children.Add(p);
            var footer = Footer();
            var layout = Y("56 1 * 1 32", header, Box(null, Line), pages, Box(null, Line), footer);
            toast = Box(notice = Label("", 13, "#FAFAFC"), "#21465A", 8, 13, true).Space(18, 67, 18, 0); toast.HorizontalAlignment = HorizontalAlignment.Center; toast.VerticalAlignment = VerticalAlignment.Top;
            toast.IsHitTestVisible = false; toast.Visibility = Visibility.Collapsed; notice.TextWrapping = TextWrapping.Wrap; notice.MaxWidth = 730;
            root = new Grid { Background = B(Bg) }; root.Children.Add(layout); root.Children.Add(toast);
            Content = root;
            SizeChanged += (s, e) => Resize(ActualWidth, ActualHeight);
            StateChanged += (s, e) => root.Margin = WindowState == WindowState.Maximized ? new Thickness(SystemParameters.WindowResizeBorderThickness.Left + 4) : new Thickness(0);
            PreviewKeyDown += Shortcuts;
            timer.Tick += (s, e) => Tick();
            Closing += OnClosing;
            ready = true; RefreshPorts(false); Rebuild(); RefreshChips(); ShowPage(0); UpdateState(); PreviewSend();
            if (!test) timer.Start();
            if (bad) Info("配置读取失败，已使用默认参数");
        }
        void Resize(double w, double h)
        {
            double scale = Math.Min(1, Math.Min(w / 1210, h / 755));
            if (scale > 0) root.LayoutTransform = new ScaleTransform(scale, scale);
        }
        void Info(string s) { notice.Text = s; toast.Visibility = Visibility.Visible; toastUntil = DateTime.Now.AddSeconds(4); }
        FrameworkElement Header()
        {
            var logo = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 0,12 L 5,12 8,2 14,21 18,11 23,11"), Stroke = B("#0B2424"), StrokeThickness = 2.4, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var brand = Row(Box(logo, Accent, 9).W(34).H(34).Space(18, 0, 10), Label("PulsePort", 21, Ink, true), Label("串口助手", 12, Muted).Space(10));
            string[] titles = { "串口终端", "指令库" }, icons = { "\uE756", "\uE8F1" };
            var tabs = Row();
            for (int i = 0; i < nav.Length; i++) { int id = i; nav[i] = Btn(titles[i], () => ShowPage(id), "", icons[i]).H(34).Space(0, 0, 7); nav[i].Padding = new Thickness(14, 0, 14, 0); tabs.Children.Add(nav[i]); }
            WindowChrome.SetIsHitTestVisibleInChrome(tabs, true);
            var closer = Tool("\uE8BB", "关闭", Close).W(43);
            closer.MouseEnter += (s, e) => closer.Background = B("#B33F50"); closer.MouseLeave += (s, e) => closer.Background = Brushes.Transparent;
            themeButton = Btn("", ChangeTheme, "line").H(30).W(96);
            SetThemeCaption();
            var right = Row(statusDot = Dot(Dim), status = Label("未连接", 13, Muted), Divider().Space(18, 0, 10), themeButton.Space(0, 0, 8), Tool("\uE897", "帮助与快捷键  F1", Help).Space(0, 0, 10),
              Tool("\uE921", "最小化", () => WindowState = WindowState.Minimized).W(42), Tool("\uE922", "最大化 / 还原", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized).W(42), closer).Space(0, 0, 7);
            WindowChrome.SetIsHitTestVisibleInChrome(right, true);
            return Box(X("261 * a", brand, tabs, right), "#101927");
        }
        void ShowPage(int id)
        {
            page = id;
            for (int i = 0; i < nav.Length; i++) { Active(nav[i], id == i); pages.Children[i].Visibility = i == id ? Visibility.Visible : Visibility.Collapsed; }
            if (id == 0) term.InvalidateVisual(); else colorPopup.IsOpen = false;
        }
        FrameworkElement Side()
        {
            ports = Combo(new string[0]); ports.IsEditable = true; ports.Text = pref.Port;
            ports.DropDownOpened += (s, e) => RefreshPorts(false);
            refresh = Btn("刷新", () => RefreshPorts(true), "line", "\uE72C").H(34).Tip("重新扫描串口");
            baud = Combo(new[] { "1200", "2400", "4800", "9600", "19200", "38400", "57600", "115200", "230400", "460800", "921600", "1000000", "1500000", "2000000", "3000000" });
            baud.IsEditable = true; baud.Text = pref.Baud;
            bits = Combo(new[] { "5", "6", "7", "8" }, pref.Bits - 5);
            stop = Combo(new[] { "1", "1.5", "2" }, pref.Stop);
            parity = Combo(new[] { "无  None", "奇校验  Odd", "偶校验  Even", "标记  Mark", "空格  Space" }, pref.Parity);
            dtr = Check("DTR", false, LinesChanged).Tip("手动设置 DTR 电平"); rts = Check("RTS", false, LinesChanged).Tip("手动设置 RTS 电平");
            connect = Btn("打开串口", ToggleConnect, "main", "\uE7E8").H(42).Tip("打开或关闭串口  F5");
            var signals = Row(pinC = Label("● CTS", 12, Dim, true), (pinD = Label("● DSR", 12, Dim, true)).Space(13),
                (pinR = Label("● DCD", 12, Dim, true)).Space(13), Divider().Space(14, 0, 14), dtr, rts.Space(14));
            var heading = X("* a", Row(Icon("\uE713", 16, Accent).Space(0, 0, 9), Title("串口配置")), signals);
            var basic = X("* 12 166", Field("串口", X("* 8 82", ports, null, refresh)), null, Field("波特率", baud));
            var advanced = X("* 12 * 12 166", Field("数据位", bits), null, Field("停止位", stop), null, Field("校验位", parity));
            loadFile = Btn("打开日志", OpenLog, "line", "\uE8E5").H(36).Tip("离线查看 .bin / .log / .txt，Ctrl+O");
            clearOutput = Btn("清空终端", Clear, "line", "\uE74D").H(36).Tip("清空终端缓存，保留发送内容及收发计数  Ctrl+L");
            var buttons = X("* 10 113 10 113", connect.H(36), null, loadFile, null, clearOutput);
            return Box(Y("26 8 58 8 58 14 36", heading, null, basic, null, advanced, null, buttons).Space(18, 12, 18, 14), PanelBg);
        }
        FrameworkElement Footer()
        {
            return Box(X("248 * a", Row(Icon("\uE839", 13).Space(17, 0, 8), statusConfig = Label("串口未打开", 12, Muted)),
                Row(rxTotal = Label("↓ RX  0 B", 13, Accent, true, true), Divider(), txTotal = Label("↑ TX  0 B", 13, Blue, true, true), Divider(), rate = Label("0 B/s", 13, Muted, false, true), Btn("归零", () => { rx = tx = lastRx = 0; lastRate = DateTime.Now; rate.Text = "0 B/s"; Stats(); }).H(26).Space(6)),
                Row(limit = Label("", 12, Muted), Divider(), Icon("\uE916", 13).Space(0, 0, 7), elapsed = Label("00:00:00", 13, Muted, false, true)).Space(0, 0, 17)), "#101927");
        }
        FrameworkElement MainView()
        {
            viewMode = new Switcher("文本", "HEX");
            string[] cs = { "UTF-8", "GBK", "GB18030", "ASCII", "Latin-1" };
            codec = Combo(cs, Array.IndexOf(cs, pref.Encoding), 106);
            timeCheck = Check("时间戳", pref.Time, () => { term.Stamp = timeCheck.IsChecked == true; term.LayoutRows(true); });
            colors = Check("彩色", pref.Color, Rebuild).Tip("解析 ANSI SGR 颜色，识别常用日志级别");
            follow = Check("自动滚动", true, () => { term.Follow = follow.IsChecked == true; if (term.Follow) term.Bottom(); });
            hold = Btn("暂停", Pause, "", "\uE769").Tip("仅暂停显示，后台继续接收  Ctrl+Space");
            rec = Btn("录制", Record, "", "\uE7C8").Tip("持续写入原始 RX 字节到 .bin 文件");
            var toolbar = X("a * a", Row(viewMode, codec.Space(9), Divider(), timeCheck, colors.Space(14), follow.Space(14)), null,
                Row(hold, rec, Btn("导出", Export, "", "\uE74E").Tip("导出当前显示文本或缓存中的 RX 原始字节"))).Space(16, 0, 14);
            filter = Combo(new[] { "全部方向", "仅 RX", "仅 TX" }, 0, 110);
            search = Edit(); search.MaxLength = 1024; search.BorderThickness = new Thickness(0); search.Background = Brushes.Transparent; search.Padding = new Thickness(4, 0, 4, 0);
            var searchBox = new Grid(); var placeholder = Label("搜索输出    Ctrl + F", 13, Dim).Space(5);
            searchBox.Children.Add(placeholder); searchBox.Children.Add(search);
            hits = Label("", 12, Muted);
            matchCase = Check("Aa", false, Lookup).Tip("区分大小写"); regex = Check(".*", false, Lookup).Tip("正则表达式");
            search.TextChanged += (s, e) => { placeholder.Visibility = search.Text == "" ? Visibility.Visible : Visibility.Hidden; searchAt = DateTime.Now.AddMilliseconds(170); };
            search.KeyDown += (s, e) => { if (e.Key == Key.Enter) { if (searchAt != default(DateTime)) Lookup(); else term.Next(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1); e.Handled = true; } };
            var find = Box(X("a * a", Icon("\uE721", 14, Muted).Space(11, 0, 5), searchBox, Row(hits.Space(0, 0, 12), matchCase, regex.Space(12), Divider(), Tool("\uE70E", "上一个  Shift+F3", () => term.Next(-1)), Tool("\uE70D", "下一个  F3", () => term.Next(1)), Tool("\uE711", "清空搜索", () => search.Clear()))), "#0D1724", 6, 0, true).H(36);
            var bottom = X("a a * a", filter.Space(0, 0, 10), BuildColorPicker().Space(0, 0, 10), find, Row(Tool("\uE71F", "缩小字号", () => Zoom(-1)), Tool("\uE8A3", "放大字号", () => Zoom(1))).Space(9)).Space(16, 0, 14, 10);
            term.Stamp = pref.Time; term.Size = pref.Font; term.Notify = Info; term.Scrolled = v => follow.IsChecked = v; term.State = s => hits.Text = s;
            viewMode.Changed = Rebuild; codec.SelectionChanged += (s, e) => { Rebuild(); PreviewSend(); }; filter.SelectionChanged += (s, e) => Rebuild();
            var area = new Grid(); area.Children.Add(X("* a", term, term.Bar)); empty = new Grid(); area.Children.Add(empty);
            var trace = new System.Windows.Shapes.Path { Stroke = B(Accent), StrokeThickness = 2, Data = Geometry.Parse("M0,28 H50 L58,22 66,33 76,27 H91 L101,4 114,50 125,18 134,28 H150 L155,24 161,28 H212"), HorizontalAlignment = HorizontalAlignment.Center, StrokeLineJoin = PenLineJoin.Round, Height = 58 };
            var hint = Label("选择左下方的串口并打开，或打开本地日志", 13, Muted); hint.HorizontalAlignment = HorizontalAlignment.Center;
            emptyLabel = Label("等待串口数据", 18, Ink, true); emptyLabel.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Resources["hint"] = hint;
            var center = Col(trace, emptyLabel.Space(0, 12, 0, 7), hint);
            center.VerticalAlignment = VerticalAlignment.Center; empty.Children.Add(center);
            return Y("a 1 * 1 a", Box(Y("56 a", toolbar, bottom), PanelBg), Box(null, Line), area, Box(null, Line), X("480 1 *", configuration, Box(null, Line), Sender()));
        }
        FrameworkElement Sender()
        {
            sendMode = new Switcher("文本", "HEX"); endMode = Combo(Wire.EndNames, pref.End, 98);
            checksum = Combo(Wire.Checks, 0, 144).Tip("先附加校验字节，再追加换行符");
            period = Edit("1000").W(70);
            repeatBtn = Btn("循环发送", Repeat, "line", "\uE8EE").Tip("按当前内容循环发送，点击停止");
            var options = X("a * a", Row(Title("发送区").Space(0, 0, 14), sendMode, endMode.Space(10), checksum.Space(10)), null, Row(period, Label("ms", 13, Muted).Space(7, 0, 11), repeatBtn));
            var entry = BuildEditor();
            editor.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { SendOnce(); e.Handled = true; } };
            sendMode.Changed = () => { StyleEditor(); endMode.SelectedIndex = sendMode.On ? 0 : 1; PreviewSend(); }; endMode.SelectionChanged += (s, e) => PreviewSend(); checksum.SelectionChanged += (s, e) => PreviewSend();
            byteCount = Label("0 B", 12, Muted, false, true); byteCount.HorizontalAlignment = HorizontalAlignment.Center;
            send = Btn("发送", SendOnce, "main", "\uE724").H(80).Tip("发送当前数据  Ctrl+Enter");
            var actions = Y("* 32", send, byteCount).H(112);
            var line = X("* 126", entry, actions.Space(12));
            chips = Row(); var quick = X("a * a", Label("快捷指令", 12, Muted).Space(0, 0, 10), new Border { Child = chips, ClipToBounds = true }, Btn("管理", () => ShowPage(1), "", "\uE70F"));
            return Box(Y("36 134 32", options, line, quick).Space(17, 15, 16, 13), PanelBg);
        }
    }
}
