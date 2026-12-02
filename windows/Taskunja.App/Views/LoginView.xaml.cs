using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Taskunja.App.Services;

namespace Taskunja.App.Views;

public sealed partial class LoginView : UserControl
{
    private readonly AppServices _app = AppServices.Instance;
    private readonly Action _onSignedIn;
    private string? _apiUrl;

    public LoginView(Action onSignedIn)
    {
        _onSignedIn = onSignedIn;
        InitializeComponent();
        Loaded += (_, _) => ServerBox.Focus(FocusState.Programmatic);
    }

    private void SetBusy(bool busy)
    {
        Busy.IsActive = busy;
        ConnectButton.IsEnabled = !busy;
        LoginButton.IsEnabled = !busy;
    }

    private void ShowError(Exception e)
    {
        ErrorBar.Message = AppServices.ErrorText(e);
        ErrorBar.IsOpen = true;
    }

    private async void Connect_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ServerBox.Text)) return;
        ErrorBar.IsOpen = false;
        SetBusy(true);
        try
        {
            var (url, info) = await _app.Auth.CheckServerAsync(ServerBox.Text);
            _apiUrl = url;
            ServerInfo.Title = L.F("server_found", string.IsNullOrEmpty(info.Version) ? "?" : info.Version);
            var providers = info.Auth?.OpenId is { Enabled: true, Providers: { Count: > 0 } p } ? string.Join(", ", p.Select(x => x.Name)) : null;
            ServerInfo.Message = providers is null ? info.Motd : L.F("oidc_hint", providers);
            ServerInfo.IsOpen = true;
            ConnectButton.Visibility = Visibility.Collapsed;
            LoginPanel.Visibility = Visibility.Visible;
            UserBox.Focus(FocusState.Programmatic);
        }
        catch (Exception ex) { ShowError(ex); }
        finally { SetBusy(false); }
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        if (_apiUrl is null) return;
        ErrorBar.IsOpen = false;
        SetBusy(true);
        try
        {
            if (TokenTab.IsSelected) await _app.Auth.LoginWithTokenAsync(_apiUrl, TokenBox.Password);
            else await _app.Auth.LoginWithPasswordAsync(_apiUrl, UserBox.Text, PasswordBox.Password, TotpBox.Text, CreateTokenBox.IsChecked == true);
            _onSignedIn();
        }
        catch (Exception ex) { ShowError(ex); }
        finally { SetBusy(false); }
    }

    private void ModeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        var token = sender.SelectedItem == TokenTab;
        PasswordPanel.Visibility = token ? Visibility.Collapsed : Visibility.Visible;
        TokenPanel.Visibility = token ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChangeServer_Click(object sender, RoutedEventArgs e)
    {
        _apiUrl = null;
        ServerInfo.IsOpen = false;
        LoginPanel.Visibility = Visibility.Collapsed;
        ConnectButton.Visibility = Visibility.Visible;
        ServerBox.Focus(FocusState.Programmatic);
    }

    private void ServerBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_apiUrl is not null) ChangeServer_Click(sender, new RoutedEventArgs());
    }

    private void ServerBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter) Connect_Click(sender, new RoutedEventArgs());
    }

    private void Credential_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter) Login_Click(sender, new RoutedEventArgs());
    }
}
