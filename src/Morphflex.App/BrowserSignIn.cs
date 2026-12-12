using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Morphflex.Platform;

namespace Morphflex.App;

public partial class MainWindow
{
    private async Task<bool> ShowCodexBrowserSignIn(Guid seatId, CancellationToken token)
    {
        var dialog = new Window
        {
            Owner = this, Title = L("BrowserSignIn"), Width = 540, SizeToContent = SizeToContent.Height,
            ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        NativeTheme.Attach(dialog);
        var layout = new StackPanel { Margin = new Thickness(22, 17, 20, 13) };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        layout.Children.Add(status);
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        var copy = new Button { Content = L("CopySignInLink"), IsEnabled = false };
        var open = new Button { Content = L("OpenSignInBrowser"), IsEnabled = false };
        var restart = new Button { Content = L("RestartSignIn"), IsEnabled = false };
        var cancel = new Button { Content = L("Cancel"), IsCancel = true };
        foreach (var button in new[] { copy, open, restart, cancel }) actions.Children.Add(button);
        layout.Children.Add(actions);
        dialog.Content = layout;

        CancellationTokenSource? attempt = null;
        Task pending = Task.CompletedTask;
        Uri? link = null;
        bool closed = false;
        bool succeeded = false;

        async Task RunAttempt()
        {
            using var scope = CancellationTokenSource.CreateLinkedTokenSource(token);
            scope.CancelAfter(TimeSpan.FromMinutes(20));
            attempt = scope;
            link = null;
            copy.IsEnabled = open.IsEnabled = restart.IsEnabled = false;
            status.Text = L("BrowserSignInStarting");
            try
            {
                await using var login = await CodexBrowserLogin.OpenAsync(Store, Adapters, seatId, scope.Token);
                link = login.Url;
                if (closed) return;
                status.Text = L("BrowserSignInWaiting");
                copy.IsEnabled = open.IsEnabled = restart.IsEnabled = true;
                succeeded = await login.WaitAsync(scope.Token);
                if (succeeded && !closed) dialog.Close();
                else if (!closed) status.Text = L("BrowserSignInRetry");
            }
            catch (Exception e) when (e is Morphflex.Core.InputException or System.IO.IOException or OperationCanceledException or
                InvalidOperationException or System.ComponentModel.Win32Exception or System.Text.Json.JsonException)
            {
                if (!closed) status.Text = L("BrowserSignInRetry");
            }
            finally
            {
                attempt = null;
                link = null;
                copy.IsEnabled = open.IsEnabled = false;
                restart.IsEnabled = !closed;
            }
        }

        copy.Click += (_, _) =>
        {
            if (link is null) return;
            try { Clipboard.SetText(link.AbsoluteUri); status.Text = L("SignInLinkCopied"); }
            catch (System.Runtime.InteropServices.ExternalException) { status.Text = L("SignInActionFailed"); }
        };
        open.Click += (_, _) =>
        {
            if (link is null) return;
            try { Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
            catch (System.ComponentModel.Win32Exception) { status.Text = L("SignInActionFailed"); }
        };
        restart.Click += async (_, _) =>
        {
            copy.IsEnabled = open.IsEnabled = restart.IsEnabled = false;
            attempt?.Cancel();
            await pending;
            if (!closed) pending = RunAttempt();
        };
        dialog.Loaded += (_, _) => pending = RunAttempt();
        dialog.Closed += (_, _) => { closed = true; attempt?.Cancel(); };
        dialog.ShowDialog();
        await pending;
        return succeeded;
    }
}
