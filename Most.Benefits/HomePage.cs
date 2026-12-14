using Most.Benefits.Core;

namespace Most.Benefits;

internal sealed class HomePage : ContentPage
{
    private BenefitsState? state;
    private bool loading;
    private bool showingBookings;

    public HomePage()
    {
        Title = "Моя Смена";
        BackgroundColor = Ui.Paper;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (state is null) await LoadAsync();
        else Render();
    }

    private async Task LoadAsync()
    {
        if (loading) return;
        loading = true;
        Content = new ActivityIndicator { IsRunning = true, Color = Ui.Forest };
        try
        {
            state = await BenefitsState.LoadAsync();
            Render();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Content = Ui.Scroll(Ui.Stack(14, Ui.Heading("Не удалось открыть каталог"),
                Ui.Text(ex.Message), Ui.Action("Попробовать снова", "retry-catalog", LoadAsync)));
        }
        finally { loading = false; }
    }

    private void Render()
    {
        var body = showingBookings ? Bookings() : Catalog();
        var tabs = new Grid
        {
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 6
        };
        tabs.Add(Tab("Программы", false), 0, 0);
        tabs.Add(Tab("Мои заявки", true), 1, 0);
        Content = Ui.WithFooter(Ui.Scroll(body), Ui.Footer(tabs));
    }

    private Button Tab(string caption, bool bookings)
    {
        var button = Ui.Action(caption, bookings ? "tab-bookings" : "tab-programs", () =>
        {
            showingBookings = bookings;
            Render();
            return Task.CompletedTask;
        }, true);
        button.BackgroundColor = bookings == showingBookings ? Ui.Sage : Colors.White;
        return button;
    }

    private View Catalog()
    {
        var body = Ui.Stack(12, Ui.Stack(4, Ui.Text("ООО «ЗМК Мост» · Учебный каталог", 13, Ui.Muted),
            Ui.Heading("Программы"), Ui.Text("Демопрофиль · Алексей Соколов", 14, Ui.Muted)));
        foreach (var program in state!.Programs)
        {
            var image = new Image
            {
                Source = $"{program.Id}.png", Aspect = Aspect.AspectFill,
                HeightRequest = 84, VerticalOptions = LayoutOptions.Start
            };
            var summary = Ui.Stack(4, Ui.Text(program.Category, 13, Ui.Forest, true),
                Ui.Text(program.Name, 20, Ui.Ink, true),
                Ui.Text($"Доплата · {BenefitsState.Money(program.Fee)}", 14, Ui.Muted));
            var row = new Grid
            {
                ColumnDefinitions = [new(new GridLength(83)), new(GridLength.Star)],
                ColumnSpacing = 12, MinimumHeightRequest = 80
            };
            row.Add(image);
            row.Add(summary, 1, 0);
            body.Add(Ui.Panel(Ui.Stack(8, row,
                Ui.Action("Открыть программу", $"open-{program.Id}", () =>
                    Navigation.PushAsync(new ProgramPage(state, program, this)), true))));
        }
        return body;
    }

    private View Bookings()
    {
        var list = Ui.Stack(14, Ui.Heading("Мои заявки"));
        var bookings = state!.Reservations().ToList();
        if (bookings.Count == 0)
        {
            list.Add(Ui.Panel(Ui.Stack(8, Ui.Text("Пока нет заявок", 21, Ui.Ink, true),
                Ui.Text("Выберите программу и заезд, чтобы забронировать место.", 15, Ui.Muted),
                Ui.Action("Выбрать программу", "browse-programs", () =>
                {
                    showingBookings = false;
                    Render();
                    return Task.CompletedTask;
                }, true))));
            return list;
        }
        foreach (var item in bookings)
        {
            bool cancelled = item.Booking.Cancelled;
            var card = Ui.Stack(7, Ui.Text(cancelled ? "Отменена" : "Место забронировано", 14,
                    cancelled ? Ui.Muted : Ui.Forest, true),
                Ui.Text(item.ProgramName, 20, Ui.Ink, true), Ui.Text(item.Dates, 16));
            if (item.Program is { } program)
            {
                card.Add(Ui.Field("Получатель", program.Participant));
                card.Add(Ui.Field("Доплата", BenefitsState.Money(program.Fee)));
            }
            if (!cancelled)
                card.Add(Ui.Action("Отменить бронь", $"cancel-{item.Booking.Id}", () => Cancel(item), true));
            list.Add(Ui.Panel(card));
        }
        return list;
    }

    private async Task Cancel(BookingItem item)
    {
        bool confirmed = await DisplayAlertAsync("Отменить бронь?", $"{item.ProgramName}\n{item.Dates}",
            "Отменить бронь", "Сохранить бронь");
        if (!confirmed) return;
        try { state!.Cancel(item.Booking); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            await DisplayAlertAsync("Не удалось отменить бронь", ex.Message, "Закрыть");
        }
        Render();
    }

    public async Task ShowBookingsAsync()
    {
        showingBookings = true;
        await Navigation.PopToRootAsync();
        Render();
    }

    protected override bool OnBackButtonPressed()
    {
        if (!showingBookings) return base.OnBackButtonPressed();
        showingBookings = false;
        Render();
        return true;
    }
}
