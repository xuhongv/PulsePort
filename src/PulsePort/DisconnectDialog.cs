using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using static PulsePort.UI;

namespace PulsePort
{
    sealed class PortNotice
    {
        public readonly string Heading, Caption, Value, Message, Hint;
        public readonly bool Informational;
        public PortNotice(string heading, string caption, string value, string message, string hint, bool informational = false)
        {
            Heading = heading; Caption = caption; Value = value; Message = message; Hint = hint; Informational = informational;
        }
        public static PortNotice Disconnected(LinkFailure error) => new PortNotice(
            error.Port + " 串口异常断开", "断开时间（本机检测）", error.Timestamp, error.Reason,
            "请检查设备连接。终端记录仍可导出，重新连接会清空缓存。");
    }

    partial class Shell
    {
        Action<LinkFailure> PresentFailure;

        Action<PortNotice> PresentNotice;
        void ShowFailure(LinkFailure fault) => PresentNotice(PortNotice.Disconnected(fault));
        FrameworkElement FailureCard(LinkFailure fault, Action dismiss) => NoticeCard(PortNotice.Disconnected(fault), dismiss);
        FrameworkElement NoticeCard(PortNotice notice, Action dismiss)
        {
            var icon = notice.Informational ? Icon("\uE946", 22, Accent) : Icon("\uE7BA", 22, "#FF8290");
            var heading = Row(icon.Space(0, 0, 12), Label(notice.Heading, 19, Ink, true));
            var value = Label(notice.Value, 18, Ink, true, true);
            value.TextWrapping = TextWrapping.Wrap;
            value.TextTrimming = TextTrimming.None;
            var valueView = new ScrollViewer { Content = value, MaxHeight = 96, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var banner = Box(Col(Label(notice.Caption, 12, Muted).Space(0, 0, 0, 5), valueView), Bg, 7, 14, true);
            var reason = Label(notice.Message, 14, Ink);
            reason.TextWrapping = TextWrapping.Wrap;
            reason.TextTrimming = TextTrimming.None;
            var detail = new ScrollViewer
            {
                Content = reason,
                MaxHeight = 90,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var copy = Btn("复制详情", () => Attempt(() => Clipboard.SetText(
                notice.Heading + "\r\n" + notice.Caption + "  " + notice.Value + "\r\n" + notice.Message)), "line", "\uE8C8").H(36);
            var ok = Btn("知道了", dismiss, "main").H(36).W(104);
            ok.IsDefault = true;
            var content = Col(heading, banner.Space(0, 20, 0, 16), detail,
                Label(notice.Hint, 13, Muted).Space(0, 9),
                X("a * a", copy, null, ok).Space(0, 23, 0, 0));
            return Box(content, PanelBg, 0, 24, true);
        }

        void ShowNotice(PortNotice notice)
        {
            toast.Visibility = Visibility.Collapsed;
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            var dialog = new Window
            {
                Owner = this,
                Title = "PulsePort · " + notice.Heading,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                Width = 492,
                SizeToContent = SizeToContent.Height,
                Background = B(PanelBg),
                FontFamily = FontFamily,
                FontSize = 13,
                UseLayoutRounding = true
            };
            WindowChrome.SetWindowChrome(dialog, new WindowChrome
            {
                CaptionHeight = 55,
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });
            dialog.Content = NoticeCard(notice, dialog.Close);
            dialog.PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; dialog.Close(); } };
#if TEST
            if(testing) PrepareTestDialog(dialog,notice);
#endif
            dialog.ShowDialog();
        }
    }
}
