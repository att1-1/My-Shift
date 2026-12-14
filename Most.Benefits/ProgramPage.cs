using Most.Benefits.Core;

namespace Most.Benefits;

internal sealed class ProgramPage : ContentPage
{
    private readonly BenefitsState state;
    private readonly HomePage home;
    private readonly ProgramViewModel model;

    public ProgramPage(BenefitsState state, BenefitProgram program, HomePage home)
    {
        this.state = state;
        this.home = home;
        model = new ProgramViewModel(state, program);
        BindingContext = model;
        Title = "Условия программы";
        BackgroundColor = Ui.Paper;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        model.Refresh();
        var program = model.Program;
        bool taken = state.HasBooking(program.Recipient);
        string label = !taken ? "Выберите заезд" : program.Recipient == Recipient.Child
            ? "У ребенка уже есть бронь" : "У вас уже есть бронь";
        var dates = Ui.Stack(4, Ui.Text(label, 19, Ui.Ink, true));
        foreach (var option in model.Options)
        {
            string caption = option.Booked ? "Уже забронировано" : option.Availability;
            var radio = new RadioButton
            {
                AutomationId = $"date-{option.Departure.Id}",
                Content = $"{option.Departure.Dates} · {caption}",
                GroupName = "departures", IsEnabled = option.CanReserve,
                TextColor = option.CanReserve ? Ui.Ink : Ui.Muted, FontSize = 15,
                MinimumHeightRequest = 52, IsChecked = model.Selection == option.Departure
            };
            radio.CheckedChanged += (_, args) =>
            {
                if (args.Value) model.Select(option.Departure);
            };
            var count = Ui.Text($"Свободно {option.Remaining} из {option.Departure.Capacity}", 13, Ui.Muted);
            count.Margin = new Thickness(32, -4, 0, 6);
            dates.Add(Ui.Stack(0, radio, count));
        }
        var body = Ui.Stack(15,
            Ui.Stack(4, Ui.Text(program.Category, 14, Ui.Forest, true), Ui.Heading(program.Name),
                Ui.Text(program.Location, 15, Ui.Muted)),
            Ui.Text(program.Description, 16),
            Ui.Panel(Ui.Stack(12, Ui.Field("Кому доступно", program.Audience),
                Ui.Field("Что входит", program.Included),
                Ui.Field("Доплата участника", BenefitsState.Money(program.Fee)))),
            Ui.Panel(dates));
        if (taken)
        {
            Content = Ui.WithFooter(Ui.Scroll(body),
                Ui.Footer(Ui.Action("Мои заявки", "show-bookings", home.ShowBookingsAsync)));
            return;
        }
        var next = Ui.Action("Перейти к подтверждению", "continue-booking", ContinueAsync);
        next.SetBinding(IsEnabledProperty, static (ProgramViewModel vm) => vm.CanContinue);
        var stateGroup = new VisualStateGroup { Name = "CommonStates" };
        stateGroup.States.Add(new VisualState { Name = "Normal" });
        stateGroup.States.Add(new VisualState
        {
            Name = "Disabled", Setters = { new Setter { Property = BackgroundColorProperty, Value = Ui.Line },
                new Setter { Property = Button.TextColorProperty, Value = Ui.Muted } }
        });
        VisualStateManager.SetVisualStateGroups(next, [stateGroup]);
        Content = Ui.WithFooter(Ui.Scroll(body), Ui.Footer(next));
    }

    private Task ContinueAsync() => model.Selection is Departure chosen
        ? Navigation.PushAsync(new ConfirmPage(state, model.Program, chosen, home))
        : Task.CompletedTask;
}
