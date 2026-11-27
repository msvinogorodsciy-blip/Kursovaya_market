using Avalonia;
using Avalonia.ReactiveUI;
using System;

namespace Kursovaya;

sealed class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
          // ШІ: Google Gemini – підказка щодо підключення .UseReactiveUI() для ініціалізації команд
            .UseReactiveUI();
}