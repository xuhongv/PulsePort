using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using static PulsePort.UI;

namespace PulsePort
{
    partial class Shell
    {
        Border editFrame, hexBar;
        FrameworkElement hexHeading;
        TextBlock placeholder, hexLabel, preview;
        Button formatBytes;
        bool hexInvalid;
        const string Invalid = "#FF8290";

        FrameworkElement BuildEditor()
        {
            editor = Edit("", true);
            editor.MaxLength = 262144;
            placeholder = Label("", 13, Dim);
            placeholder.VerticalAlignment = VerticalAlignment.Top;
            placeholder.IsHitTestVisible = false;
            var field = new Grid();
            field.Children.Add(editor);
            field.Children.Add(placeholder);
            formatBytes = Btn("按字节分组", FormatBytes, "soft", "\uE8A4").H(24)
                .Tip("将输入统一为大写，每个字节之间加空格。不会添加校验或换行。");
            formatBytes.FontSize = 12;
            hexHeading = X("a * a",
                Label("HEX", 14, Accent, true, true).Space(11, 0, 11),
                Label("每两位为 1 字节，可连续输入或用空格分隔", 12, Muted),
                formatBytes.Space(0, 0, 6)).H(31);
            hexLabel = Label("发送预览", 12, Muted).Space(11, 0, 11);
            preview = Label("", 14, Ink, false, true);
            hexBar = Box(X("a *", hexLabel, preview.Space(0, 0, 10)), "#0D1724", 5).H(30);
            editFrame = Box(Y("a * a", hexHeading, field, hexBar), Bg, 6).H(112);
            editor.TextChanged += (s, e) =>
            {
                placeholder.Visibility = editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                PreviewSend();
            };
            StyleEditor();
            return editFrame;
        }

        void StyleEditor()
        {
            bool hex = sendMode.On;
            hexHeading.Visibility = hexBar.Visibility = hex ? Visibility.Visible : Visibility.Collapsed;
            editFrame.BorderThickness = new Thickness(hex ? 1 : 0);
            editFrame.BorderBrush = B(Accent);
            editFrame.Background = hex ? B("#0C1420") : Brushes.Transparent;
            editor.BorderThickness = new Thickness(hex ? 0 : 1);
            editor.FontSize = hex ? 17 : 15;
            editor.Foreground = B(hex ? Accent : Ink);
            editor.Padding = hex ? new Thickness(10, 3, 10, 3) : new Thickness(11, 9, 10, 7);
            placeholder.Text = hex ? "例如  01 03 00 00 00 0A" : "输入指令或数据，Ctrl + Enter 发送";
            placeholder.Space(12, hex ? 5 : 10);
            placeholder.FontSize = hex ? 15 : 13;
            placeholder.FontFamily = hex ? new FontFamily("Consolas, Microsoft YaHei UI") : FontFamily;
        }

        void FormatBytes()
        {
            if (!sendMode.On || hexInvalid) return;
            var formatted = Wire.Show(Wire.Hex(editor.Text));
            editor.SelectAll();
            editor.SelectedText = formatted;
            editor.CaretIndex = editor.Text.Length;
            editor.Focus();
        }

        void UpdateSendButtons()
        {
            send.IsEnabled = Online && !changing && !cycling && !sending && !hexInvalid;
            repeatBtn.IsEnabled = Online && !changing && (cycling || (!sending && !hexInvalid));
        }

        void PreviewSend()
        {
            if (!ready) return;
            bool hex = sendMode.On;
            hexInvalid = false;
            preview.Inlines.Clear();
            preview.ToolTip = null;
            hexLabel.Foreground = B(Muted);
            editFrame.BorderBrush = B(Accent);
            try
            {
                var data = Payload();
                string sample = Wire.Show(data.Take(128).ToArray()) + (data.Length > 128 ? " …" : "");
                byteCount.Text = data.Length.ToString("N0") + " B";
                byteCount.Foreground = B(Muted);
                byteCount.ToolTip = sample;
                if (hex)
                {
                    int end = Wire.Endings[endMode.SelectedIndex].Length;
                    int check = checksum.SelectedIndex == 0 ? 0 : Wire.Sum(Array.Empty<byte>(), checksum.SelectedIndex).Length;
                    int body = data.Length - end - check;
                    hexLabel.Text = "发送预览";
                    preview.ToolTip = sample;
                    void Segment(string text, string color)
                    {
                        preview.Inlines.Add(new Run(text) { Foreground = B(color) });
                    }
                    int count = Math.Min(body, check + end > 0 ? 10 : 18);
                    Segment(Wire.Show(data.Take(count).ToArray()) + (count < body ? " …" : ""), Ink);
                    if (check > 0) Segment("   校验 " + Wire.Show(data.Skip(body).Take(check).ToArray()), Blue);
                    if (end > 0) Segment("   换行 " + Wire.Show(data.Skip(body + check).ToArray()), Accent);
                }
            }
            catch (Exception e)
            {
                bool empty = string.IsNullOrWhiteSpace(editor.Text);
                hexInvalid = hex;
                byteCount.Text = empty ? "0 B" : "格式错误";
                byteCount.ToolTip = e.Message;
                byteCount.Foreground = B(empty ? Muted : Invalid);
                if (hex)
                {
                    editFrame.BorderBrush = B(empty ? Accent : Invalid);
                    hexLabel.Text = empty ? "发送预览" : "输入有误";
                    hexLabel.Foreground = B(empty ? Muted : Invalid);
                    preview.Foreground = B(empty ? Muted : Invalid);
                    preview.FontFamily = FontFamily;
                    string message = empty ? "输入 0–9、A–F 或带 0x 前缀的字节" : e.Message;
                    preview.Inlines.Add(new Run(message));
                    preview.ToolTip = message;
                }
            }
            if (hex && !hexInvalid) preview.FontFamily = new FontFamily("Consolas, Microsoft YaHei UI");
            formatBytes.IsEnabled = hex && !hexInvalid;
            UpdateSendButtons();
        }
    }
}
