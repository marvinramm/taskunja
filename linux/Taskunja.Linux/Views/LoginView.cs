using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Taskunja.App.Controls;
using Taskunja.App.Services;

namespace Taskunja.App.Views;

public sealed class LoginView : UserControl
{
    private readonly AppServices _app = AppServices.Instance;
    private readonly Action _onSignedIn;
    private string? _apiUrl;

    internal readonly TextBox Server = new() { PlaceholderText = "tasks.example.com" };
    internal readonly TextBox User = new();
    internal readonly TextBox Password = new() { PasswordChar = '•' };
    internal readonly TextBox Totp = new() { MaxLength = 6 };
    internal readonly TextBox Token = new() { PasswordChar = '•' };
    internal readonly RadioButton TokenTab;
    private readonly CheckBox _createToken;
    private readonly Button _connect, _login;
    private readonly StackPanel _loginPanel, _passwordPanel, _tokenPanel;
    private readonly Border _serverInfo;
    private readonly TextBlock _serverTitle = Ui.Wrapped("", "strong"), _serverMessage = Ui.Wrapped(""), _error = Ui.Wrapped("", "error");
    private readonly ProgressBar _busy = new ProgressBar { IsIndeterminate = true, IsVisible = false }.Cls("thin");

    public LoginView(Action onSignedIn)
    {
        _onSignedIn = onSignedIn;
        _connect = Wide(Ui.Button(L.S("connect"), () => ConnectAsync().Fire(), "accent"));
        _login = Wide(Ui.Button(L.S("login"), () => LoginAsync().Fire(), "accent"));
        _serverInfo = new Border { IsVisible = false, Child = Ui.Col(2, _serverTitle, _serverMessage) }.Cls("card");
        _createToken = new CheckBox { IsChecked = true, Content = Ui.Col(0, Ui.Wrapped(L.S("create_api_token")), Ui.Wrapped(L.S("create_api_token_desc"), "caption")) };

        var passwordTab = new RadioButton { Content = L.S("login_password"), GroupName = "login", IsChecked = true };
        TokenTab = new RadioButton { Content = L.S("login_token"), GroupName = "login" };
        _passwordPanel = Ui.Col(12, Ui.Field(L.S("username"), User), Ui.Field(L.S("password"), Password), Ui.Field(L.S("totp_optional"), Totp), _createToken);
        _tokenPanel = Ui.Col(8, Ui.Field(L.S("api_token"), Token), Ui.Wrapped(L.S("api_token_hint"), "caption"));
        _tokenPanel.IsVisible = false;
        TokenTab.IsCheckedChanged += (_, _) =>
        {
            _tokenPanel.IsVisible = TokenTab.IsChecked == true;
            _passwordPanel.IsVisible = !_tokenPanel.IsVisible;
        };
        var change = Ui.Button(L.S("change_server"), ChangeServer, "link");
        change.HorizontalAlignment = HorizontalAlignment.Center;
        _loginPanel = Ui.Col(12, Ui.Row(16, passwordTab, TokenTab), _passwordPanel, _tokenPanel, _login, change);
        _loginPanel.IsVisible = false;

        var title = Ui.Text("Taskunja", "h1");
        var subtitle = Ui.Wrapped(L.S("win_about_desc"), "muted");
        var madeBy = Ui.Text(L.S("made_by"), "caption");
        title.HorizontalAlignment = madeBy.HorizontalAlignment = HorizontalAlignment.Center;
        subtitle.TextAlignment = TextAlignment.Center;
        madeBy.Margin = new Thickness(0, 16, 0, 0);
        _error.IsVisible = false;

        var panel = Ui.Col(14, new Image { Source = MainWindow.LoadLogo(), Width = 96, Height = 96 }, title, subtitle,
            Ui.Field(L.S("server_url"), Server), _serverInfo, _connect, _loginPanel, _busy, _error, madeBy);
        panel.MaxWidth = 420;
        panel.Margin = new Thickness(24, 32);
        panel.VerticalAlignment = VerticalAlignment.Center;
        Content = new ScrollViewer { Content = panel };

        Server.TextChanged += (_, _) => { if (_apiUrl is not null) ChangeServer(); };
        OnEnter(Server, () => { if (_apiUrl is null) ConnectAsync().Fire(); });
        foreach (var box in new[] { User, Password, Totp, Token }) OnEnter(box, () => LoginAsync().Fire());
        Loaded += (_, _) => Dispatcher.UIThread.Post(() => Server.Focus(NavigationMethod.Tab), DispatcherPriority.Background);
    }

    private static Button Wide(Button b)
    {
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        return b;
    }

    private static void OnEnter(TextBox box, Action action) => box.KeyDown += (_, e) =>
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        action();
    };

    private void SetBusy(bool busy)
    {
        _busy.IsVisible = busy;
        _connect.IsEnabled = _login.IsEnabled = !busy;
        if (busy) _error.IsVisible = false;
    }

    private void ShowError(Exception e)
    {
        // "Session expired" would be wrong here: the server refused these credentials.
        _error.Text = e is Core.Api.ApiException api ? api.Message : AppServices.ErrorText(e);
        _error.IsVisible = true;
    }

    internal async Task ConnectAsync()
    {
        if (string.IsNullOrWhiteSpace(Server.Text) || !_connect.IsEnabled) return;
        SetBusy(true);
        try
        {
            var (url, info) = await _app.Auth.CheckServerAsync(Server.Text);
            _apiUrl = url;
            _serverTitle.Text = L.F("server_found", string.IsNullOrEmpty(info.Version) ? "?" : info.Version);
            var providers = info.Auth?.OpenId is { Enabled: true, Providers: { Count: > 0 } p } ? string.Join(", ", p.Select(x => x.Name)) : null;
            _serverMessage.Text = providers is null ? info.Motd : L.F("oidc_hint", providers);
            _serverMessage.IsVisible = !string.IsNullOrEmpty(_serverMessage.Text);
            _serverInfo.IsVisible = _loginPanel.IsVisible = true;
            _connect.IsVisible = false;
            User.Focus();
        }
        catch (Exception ex) { ShowError(ex); }
        finally { SetBusy(false); }
    }

    internal async Task LoginAsync()
    {
        if (_apiUrl is null || !_login.IsEnabled) return;
        SetBusy(true);
        try
        {
            if (TokenTab.IsChecked == true) await _app.Auth.LoginWithTokenAsync(_apiUrl, Token.Text ?? "");
            else await _app.Auth.LoginWithPasswordAsync(_apiUrl, User.Text ?? "", Password.Text ?? "", Totp.Text, _createToken.IsChecked == true);
            _onSignedIn();
        }
        catch (Exception ex) { ShowError(ex); }
        finally { SetBusy(false); }
    }

    private void ChangeServer()
    {
        _apiUrl = null;
        _serverInfo.IsVisible = _loginPanel.IsVisible = false;
        _connect.IsVisible = true;
        Server.Focus();
    }
}
