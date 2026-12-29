// Takes the pictures of the real app for the website. Like WindowsCheck, it changes this PC while it runs.
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CoreTune;
using CoreTune.Core;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (Environment.GetEnvironmentVariable("CORETUNE_THROWAWAY_PC") != "yes" || args.Length != 1) return 2;
        var folder = Directory.CreateDirectory(args[0]).FullName;

        // Build machines have no graphics card, so this one pretends to have a Radeon. The website says so.
        var registry = new WindowsHost().Registry;
        const string card = Devices.Displays + @"\0099";
        registry.Set(card, "MatchingDeviceId", RegValue.Text(@"PCI\VEN_1002&DEV_747E"));
        registry.Set(card, "DriverDesc", RegValue.Text("AMD Radeon RX 7800 XT"));
        registry.Set(card, "EnableUlps", RegValue.Dword(1));
        registry.Set(card + @"\UMD", "TFQ", RegValue.Binary([0x31, 0]));

        var app = new App();
        app.InitializeComponent();
        app.StartupUri = null;
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Exception? failure = null;
        app.Startup += async (_, _) =>
        {
            try { await TakeAll(folder); }
            catch (Exception e) { failure = e; }
            app.Shutdown();
        };
        app.Run();
        Console.WriteLine(failure?.ToString() ?? "Done");
        return failure is null ? 0 : 1;
    }

    static async Task TakeAll(string folder)
    {
        var window = new MainWindow { Width = 1000, Height = 700, WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0 };
        window.Show();
        var vm = (MainViewModel)window.DataContext;

        async Task Ready()
        {
            do await Task.Delay(300); while (!vm.Idle);
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        }
        async Task Shoot(string name)
        {
            await Ready();
            var content = (FrameworkElement)window.Content;
            const double scale = 2;
            var bitmap = new RenderTargetBitmap((int)(content.ActualWidth * scale), (int)(content.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            var picture = new DrawingVisual();
            using (var d = picture.RenderOpen())
            {
                var area = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
                d.DrawRectangle(window.Background, null, area);
                d.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None }, null, area);
            }
            bitmap.Render(picture);
            var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
            await using var file = File.Create(Path.Combine(folder, name + ".png"));
            png.Save(file);
        }
        async Task Open(string title) { vm.Page = vm.Pages.Single(p => p.Title == title); await Ready(); }

        await Shoot("quick-tune");
        await Open("Graphics card");
        await Shoot("gpu-pack");
        await Open("Before and after");
        await vm.Act();
        await Open("Quick tune");
        await vm.Act();
        await Ready();
        await Open("Before and after");
        await vm.Act();
        await Shoot("before-and-after");
        await Open("Quick tune");
        await vm.UndoAll();
        await Shoot("undo");
    }
}
