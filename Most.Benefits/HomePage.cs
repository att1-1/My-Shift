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
        var body = Ui.Stack(12,
            Ui.Stack(3, Ui.Heading("Программы"),
                Ui.Text("Можно выбрать одну поездку для себя и одну для ребенка.", 15, Ui.Muted)));
        foreach (var recipient in new[] { Recipient.Employee, Recipient.Child })
        {
            bool taken = state!.HasBooking(recipient);
            var heading = new Grid
            {
                ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
                ColumnSpacing = 8, Margin = new Thickness(0, 5, 0, 0)
            };
            heading.Add(Ui.Text(recipient == Recipient.Child ? "Для ребенка" : "Для себя", 20, Ui.Ink, true));
            var status = Ui.Text(taken ? "Бронь оформлена" : "Можно выбрать", 14,
                taken ? Ui.Muted : Ui.Forest, true);
            status.VerticalOptions = LayoutOptions.Center;
            heading.Add(status, 1, 0);
            body.Add(heading);
            foreach (var program in state.Programs.Where(p => p.Recipient == recipient))
                body.Add(ProgramCard(program, taken));
        }
        return body;
    }

    private View ProgramCard(BenefitProgram program, bool taken)
    {
        var image = new Image
        {
            Source = program.Id == "sport" ? "ski.png" : $"{program.Id}.png",
            Aspect = Aspect.AspectFill, HeightRequest = 64, WidthRequest = 64,
            VerticalOptions = LayoutOptions.Center
        };
        var summary = Ui.Stack(4,
            Ui.Text(program.Name, 18, Ui.Ink, true),
            Ui.Text($"Доплата · {BenefitsState.Money(program.Fee)}", 14, Ui.Muted));
        summary.VerticalOptions = LayoutOptions.Center;
        var open = Ui.Action(taken ? "Закрыто" : "Выбрать", $"open-{program.Id}",
            () => OpenProgramAsync(program), true);
        open.VerticalOptions = LayoutOptions.Center;
        open.FontSize = 14;
        if (taken)
        {
            open.BackgroundColor = Ui.Paper;
            open.TextColor = Ui.Muted;
        }
        SemanticProperties.SetHint(open, taken ? "Узнать, почему запись закрыта" : program.Name);
        var row = new Grid
        {
            ColumnDefinitions = [new(new GridLength(64)), new(GridLength.Star), new(GridLength.Auto)],
            ColumnSpacing = 12
        };
        row.Add(image);
        row.Add(summary, 1, 0);
        row.Add(open, 2, 0);
        var card = Ui.Panel(row);
        card.Padding = new Thickness(12, 10);
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await OpenProgramAsync(program);
        card.GestureRecognizers.Add(tap);
        return card;
    }

    private bool opening;
    private async Task OpenProgramAsync(BenefitProgram program)
    {
        if (opening || state is null || Navigation.NavigationStack.LastOrDefault() != this) return;
        opening = true;
        try
        {
            if (state.HasBooking(program.Recipient))
            {
                bool child = program.Recipient == Recipient.Child;
                var title = child ? "У ребенка уже есть бронь" : "У вас уже есть бронь";
                var message = child
                    ? "Для ребенка можно выбрать одну поездку. Чтобы выбрать другую, отмените текущую бронь в разделе «Мои заявки». На вашу поездку это не повлияет."
                    : "Для себя можно выбрать одну поездку. Чтобы выбрать другую, отмените текущую бронь в разделе «Мои заявки». На бронь ребенка это не повлияет.";
                var action = await ExplainLimitAsync(title, message);
                if (action is null) return;
                if (action == LimitAction.Bookings)
                {
                    showingBookings = true;
                    Render();
                    return;
                }
            }
            await Navigation.PushAsync(new ProgramPage(state, program, this));
        }
        finally { opening = false; }
    }

    private enum LimitAction { Bookings, Conditions }

    // DisplayAlert treats a tap outside the dialog and the second button alike.
    // Back and outside taps should leave the employee in the catalog.
    private static Task<LimitAction?> ExplainLimitAsync(string title, string message)
    {
        if (Platform.CurrentActivity is not { } activity)
            return Task.FromResult<LimitAction?>(null);

        var choice = new TaskCompletionSource<LimitAction?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var builder = new AndroidX.AppCompat.App.AlertDialog.Builder(activity);
        builder.SetTitle(title);
        builder.SetMessage(message);
        builder.SetPositiveButton("Мои заявки", (_, _) => choice.TrySetResult(LimitAction.Bookings));
        builder.SetNegativeButton("Условия поездки", (_, _) => choice.TrySetResult(LimitAction.Conditions));
        var dialog = builder.Create();
        dialog.DismissEvent += (_, _) => choice.TrySetResult(null);
        dialog.Show();
        return choice.Task;
    }

    private View Bookings()
    {
        var list = Ui.Stack(14, Ui.Heading("Мои заявки"));
        var bookings = state!.Reservations().OrderBy(item => item.Booking.Cancelled)
            .ThenBy(item => item.Booking.Cancelled ? null : item.Program?.Recipient).ToList();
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
