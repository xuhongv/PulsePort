using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static PulsePort.UI;

namespace PulsePort
{
    partial class Shell
    {
        readonly HashSet<string> selectedColors = new HashSet<string>();
        readonly Dictionary<string, string> colorNames = new Dictionary<string, string>
        {
            [LogLine.PlainRx] = "默认接收",
            [LogLine.PlainTx] = "默认发送",
            [LogLine.ErrorInk] = "错误红",
            [LogLine.WarningInk] = "警告黄",
            [LogLine.OkInk] = "成功绿",
            ["#526274"] = "黑色",
            ["#FF707E"] = "红色",
            ["#54DE99"] = "绿色",
            ["#F6CB6B"] = "黄色",
            ["#679FFF"] = "蓝色",
            ["#C699FF"] = "紫色",
            ["#43D3DD"] = "青色",
            ["#D2DCEA"] = "浅灰色",
            ["#8C9CB2"] = "灰色",
            ["#FF969C"] = "亮红色",
            ["#81F8AE"] = "亮绿色",
            ["#FFE992"] = "亮黄色",
            ["#90BBFF"] = "亮蓝色",
            ["#E6AAFF"] = "亮紫色",
            ["#7FF7FA"] = "亮青色",
            ["#FFFFFF"] = "白色"
        };
        Popup colorPopup;
        Button colorButton, colorClear;
        CheckBox onlyMatching;
        StackPanel colorList;
        Border colorMenu;
        TextBlock menuFoot;
        TextBox colorQuery;
        ScrollViewer colorScroll;
        Button previousColors, nextColors;
        Dictionary<string, int> counts = new Dictionary<string, int>();
        readonly Dictionary<string, TextBlock> countLabels = new Dictionary<string, TextBlock>();
        bool paletteDirty;
        int colorPage;
        const int PageSize = 30;
        bool CanFilter => !viewMode.On && colors.IsChecked == true;
        bool Filtering => CanFilter && selectedColors.Count > 0;
        string ColorName(string key) => colorNames.TryGetValue(key, out var text) ? text : key;

        Border Sample(string key)
        {
            var swatch = Box(null, key, 4).W(13).H(13).Space(0, 0, 7);
            swatch.Background = ReadableInk(key, null);
            swatch.BorderBrush = B("#72869F"); swatch.BorderThickness = new Thickness(.5);
            return swatch;
        }
        FrameworkElement BuildColorPicker()
        {
            colorButton = Btn("", OpenPalette, "line").H(34).W(143);
            colorButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            colorClear = Tool("\uE711", "取消颜色筛选", ResetFilter).W(28);
            onlyMatching = Check("仅匹配字符", false, ApplyColorFilter).Space(4, 0, 6)
                .Tip("勾选后只保留所选颜色的文字，取消后显示包含这些颜色的整行日志");
            colorList = Col();
            colorScroll = new ScrollViewer
            {
                Content = colorList,
                MaxHeight = 270,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            colorQuery = Edit().H(30).Space(0, 7, 0, 5);
            colorQuery.ToolTip = "查找颜色名称或 HEX 色值";
            colorQuery.MaxLength = 32;
            colorQuery.TextChanged += (s, e) => { colorPage = 0; DrawPalette(); };
            previousColors = Tool("\uE76B", "上一页", () => { colorPage--; DrawPalette(); }).W(26);
            nextColors = Tool("\uE76C", "下一页", () => { colorPage++; DrawPalette(); }).W(26);
            menuFoot = Label("", 12, Muted);
            var header = X("* a", Title("按文字颜色筛选"), Btn("全部颜色", ResetFilter, "soft").H(28));
            var footer = X("* a", menuFoot, Row(previousColors, nextColors, Btn("完成", () => colorPopup.IsOpen = false, "main").H(28).Space(6)));
            colorMenu = Box(Col(header, Label("可多选，匹配任一颜色即可显示", 12, Muted).Space(0, 5, 0, 6),
                colorQuery, colorScroll, Box(null, Line).H(1).Space(0, 7, 0, 7), footer), PanelBg, 8, 14, true).W(326);
            System.Windows.Documents.TextElement.SetFontFamily(colorMenu, FontFamily);
            System.Windows.Documents.TextElement.SetFontSize(colorMenu, 13);
            colorPopup = new Popup
            {
                PlacementTarget = colorButton,
                Placement = PlacementMode.Bottom,
                VerticalOffset = 5,
                AllowsTransparency = true,
                StaysOpen = false,
                Child = colorMenu
            };
            colorPopup.Opened += (s, e) => colorButton.IsHitTestVisible = false;
            colorPopup.Closed += (s, e) => colorButton.IsHitTestVisible = true;
            colorMenu.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { colorPopup.IsOpen = false; e.Handled = true; } };
            colorMenu.MouseWheel += (s, e) => { if (e.Delta < 0) colorScroll.LineDown(); else colorScroll.LineUp(); };
            return Row(colorButton, colorClear, onlyMatching, colorPopup);
        }
        void OpenPalette()
        {
            if (!CanFilter) return;
            PreparePalette();
            colorPopup.IsOpen = true;
        }
        void PreparePalette()
        {
            paletteDirty = false;
            counts = term.Model.ColorCounts();
            foreach (string key in selectedColors) if (!counts.ContainsKey(key)) counts.Add(key, 0);
            colorPage = 0;
            colorQuery.Clear();
            colorQuery.Visibility = counts.Count > 12 ? Visibility.Visible : Visibility.Collapsed;
            DrawPalette();
        }
        void RefreshOpenPalette()
        {
            if (!paletteDirty || !colorPopup.IsOpen || !CanFilter) return;
            paletteDirty = false;
            var current = term.Model.ColorCounts();
            foreach (string key in selectedColors) if (!current.ContainsKey(key)) current[key] = 0;
            bool changed = current.Count != counts.Count || current.Keys.Any(k => !counts.ContainsKey(k));
            counts = current;
            if (changed)
            {
                colorQuery.Visibility = counts.Count > 12 || colorQuery.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                DrawPalette();
            }
            else foreach (var pair in countLabels) pair.Value.Text = counts[pair.Key].ToString("N0") + " 行";
        }
        void DrawPalette()
        {
            colorList.Children.Clear();
            countLabels.Clear();
            string query = colorQuery.Text.Trim();
            var choices = counts.Keys.Where(key => query.Length == 0 || ColorName(key).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderByDescending(key => selectedColors.Contains(key)).ThenByDescending(key => counts[key]).ThenBy(key => key).ToList();
            int pages = Math.Max(1, (choices.Count + PageSize - 1) / PageSize);
            colorPage = Math.Max(0, Math.Min(colorPage, pages - 1));
            if (choices.Count == 0) colorList.Children.Add(Label(counts.Count == 0 ? "等待终端输出…" : "未找到该颜色", 13, Muted).Space(2, 12, 0, 14));
            foreach (string key in choices.Skip(colorPage * PageSize).Take(PageSize))
            {
                var option = Check("", selectedColors.Contains(key));
                string name = ColorName(key);
                option.Tag = key;
                option.Content = X("a 90 82 *", Sample(key), Label(name == key ? "自定义色" : name, 13),
                    Label(key, 13, Muted, false, true), countLabels[key] = Label(counts[key].ToString("N0") + " 行", 12, Muted)).W(255).H(34);
                option.ToolTip = "前景色 " + key;
                option.Click += (s, e) =>
                {
                    if (option.IsChecked == true) selectedColors.Add(key); else selectedColors.Remove(key);
                    ApplyColorFilter();
                };
                colorList.Children.Add(option);
            }
            previousColors.Visibility = nextColors.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
            previousColors.IsEnabled = colorPage > 0; nextColors.IsEnabled = colorPage + 1 < pages;
            menuFoot.Text = pages > 1 ? $"第 {colorPage + 1} / {pages} 页" : $"共 {choices.Count} 种颜色";
            colorScroll.ScrollToTop();
        }
        void RefreshPickerCaption()
        {
            bool active = Filtering;
            colorButton.IsEnabled = CanFilter;
            colorButton.ToolTip = CanFilter ? "按输出字符的前景色筛选，可多选" : "请切换到文本显示并开启彩色";
            colorClear.Visibility = onlyMatching.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            colorButton.Background = B(active ? "#1B3C42" : "#0E1724");
            colorButton.BorderBrush = B(active ? Accent : "#2D3D50");
            string name = "全部颜色";
            var samples = Row();
            if (active)
            {
                foreach (string key in selectedColors.Take(2)) samples.Children.Add(Sample(key));
                name = selectedColors.Count == 1 ? ColorName(selectedColors.First()) : selectedColors.Count + " 种颜色";
            }
            else samples.Children.Add(Icon("\uE71C", 14, Muted).Space(0, 0, 7));
            colorButton.Content = X("a * a", samples, Label(name, 13, active ? Accent : Ink), Icon("\uE70D", 11, Muted));
        }
        void ApplyColorFilter()
        {
            if (!ready || term.Model == null) return;
            if (!CanFilter) colorPopup.IsOpen = false;
            if (selectedColors.Count == 0) onlyMatching.IsChecked = false;
            RefreshPickerCaption();
            term.Model.SelectColors(Filtering ? selectedColors : null, onlyMatching.IsChecked == true);
            term.LayoutRows(true);
            Stats();
        }
        void ResetFilter()
        {
            colorPopup.IsOpen = false;
            selectedColors.Clear();
            onlyMatching.IsChecked = false;
            ApplyColorFilter();
        }
        void UpdateEmptyState()
        {
            empty.Visibility = term.Model.Lines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (empty.Visibility != Visibility.Visible) return;
            ((TextBlock)empty.Resources["hint"]).Text = Filtering ? "请更换颜色，或点击筛选框旁的 × 恢复全部颜色" :
                Online ? "检查波特率、设备输出和方向筛选" : "选择左下方的串口并打开，或打开本地日志";
            emptyLabel.Text = paused ? "显示已暂停" : Filtering ? "暂无匹配颜色的输出" : Online ? "等待设备输出" : "等待串口数据";
        }
    }
}
