using System.Threading.Tasks;
using Avalonia.Styling;
using CF.App.Shell;

namespace CF.App.Tests.Support;

/// <summary>
/// Captures the Files panel of the Review screen, closed, focused and open, over a long list of reviewed files, for the pictures of the documentation.
/// </summary>
internal static class ReviewFilesPictures
{
    public static async Task SaveAsync(string folder, string theme)
    {
        using(var shell = new ShellHost())
        {
            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900, RequestedThemeVariant = ThemeVariant.Dark }))
            {
                shell.Model.ShowReview();

                var capture = new ReviewFilesCapture(folder, theme, shell, host);

                await capture.SavePanelAsync();
                await capture.SaveCleanPageAsync();
            }
        }
    }
}