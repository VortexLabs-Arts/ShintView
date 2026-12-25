using System.Runtime.InteropServices;

namespace ShintView.TestProgram;

internal static class Program
{
    [STAThread]
    private static void Main(string[] arguments)
    {
        switch (arguments[0])
        {
            case "processor":
                for (var index = 0; index < int.Parse(arguments[1], null); index++)
                {
                    new Thread(() => { while (true) { } }) { IsBackground = true }.Start();
                }

                Thread.Sleep(TimeSpan.FromMinutes(2));
                break;
            case "memory":
                var size = nuint.Parse(arguments[1], null) * 1024 * 1024;
                unsafe
                {
                    NativeMemory.Fill(NativeMemory.Alloc(size), size, 0x5A);
                }

                Thread.Sleep(TimeSpan.FromMinutes(2));
                break;
            case "window":
                Application.Run(new Form { Text = "ShintView test", ShowInTaskbar = true });
                break;
            case "fullscreen":
                Application.Run(FullScreen(isTopmost: arguments.Contains("topmost")));
                break;
            case "stubborn":
                var stubborn = new Form { Text = "ShintView stubborn test" };
                stubborn.FormClosing += (_, closing) => closing.Cancel = true;
                Application.Run(stubborn);
                break;
        }
    }

    private static Form FullScreen(bool isTopmost)
    {
        var clicks = 0;
        var form = new Form
        {
            Text = "Clicks: 0",
            BackColor = Color.FromArgb(40, 90, 60),
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Bounds = Screen.PrimaryScreen!.Bounds,
            TopMost = isTopmost,
        };
        form.MouseDown += (_, _) => form.Text = $"Clicks: {++clicks}";
        return form;
    }
}
