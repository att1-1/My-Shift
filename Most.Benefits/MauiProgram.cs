namespace Most.Benefits;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseMauiApp<App>().Build();
}

public sealed class App : Application
{
    public App() => UserAppTheme = AppTheme.Light;

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var home = new HomePage();
        return new Window(new NavigationPage(home)
        {
            BarBackgroundColor = Ui.Forest,
            BarTextColor = Colors.White
        });
    }
}
