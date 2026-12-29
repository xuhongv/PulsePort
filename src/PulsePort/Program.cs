using System;
using System.Windows;
using System.Reflection;
using System.Windows.Markup;
using System.IO;
namespace PulsePort
{
    static class Program
    {
        [STAThread]
        public static int Main()
        {
            try
            {
                var app = new Application();
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
                    app.Resources = (ResourceDictionary)XamlReader.Load(stream);
#if TEST
            Shell.Test();return 0;
#else
                return app.Run(new Shell());
#endif
            }
            catch (Exception ex)
            {
#if TEST
            Console.WriteLine(ex);
#else
                MessageBox.Show(ex.Message, "PulsePort 启动错误", MessageBoxButton.OK, MessageBoxImage.Error);
#endif
                return 1;
            }
        }
    }
}
