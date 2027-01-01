using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Windows;

public partial class Home : Window
{
    static readonly Version current=new(typeof(Home).Assembly.GetName().Version!.ToString(3));
    internal Home()
    {
        InitializeComponent();
        Build.Text=current.ToString();
    }

    internal void Refresh(bool paused,StartupShortcut startup)
    {
        Status.Text=paused?"Исправления на паузе":"Исправления включены";
        Card.Background=paused?System.Windows.Media.Brushes.Gainsboro:System.Windows.Media.Brushes.PeachPuff;
        PauseButton.Content=paused?"Возобновить":"Приостановить";
        PauseButton.ToolTip=Preferences.Current.Keys[0];
        Learn.IsChecked=Feedback.Local.Enabled;
        try { Launch.IsChecked=startup.Enabled; }
        catch(Exception ex) { Launch.IsChecked=false; Launch.ToolTip=ex.Message; }
    }

    internal static Version Latest(string json)
    {
        using var data=JsonDocument.Parse(json);
        if(!data.RootElement.TryGetProperty("tag_name",out var tag) ||
            !Version.TryParse(tag.GetString()?.TrimStart('v'),out var version)) throw new JsonException();
        return version;
    }

    async void CheckUpdates(object sender,RoutedEventArgs e)
    {
        Updates.IsEnabled=false;
        Updates.Content="Проверяю…";
        try
        {
            using var client=new HttpClient { Timeout=TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TypeShift/"+current);
            var latest=Latest(await client.GetStringAsync("https://api.github.com/repos/sofutoandowettox/TypeShift/releases/latest"));
            if(!IsVisible) return;
            if(latest<=current) MessageBox.Show(this,"Установлена актуальная версия "+current,"TypeShift");
            else if(MessageBox.Show(this,$"Доступна версия {latest}. Открыть страницу загрузки на GitHub?","TypeShift",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo("https://github.com/sofutoandowettox/TypeShift/releases/latest"){UseShellExecute=true});
        }
        catch(Exception ex) when(ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            if(IsVisible) MessageBox.Show(this,"Не удалось проверить обновление или открыть GitHub. Попробуйте позже.","TypeShift");
        }
        finally { Updates.Content="Обновления"; Updates.IsEnabled=true; }
    }
}
