using Most.Benefits.Core;

namespace Most.Benefits;

internal sealed class ConfirmPage : ContentPage
{
    public ConfirmPage(BenefitsState state, BenefitProgram program, Departure departure, HomePage home)
    {
        Title = "Подтверждение";
        BackgroundColor = Ui.Paper;
        var body = Ui.Stack(16, Ui.Heading("Проверьте заявку"),
            Ui.Panel(Ui.Stack(12, Ui.Text(program.Category, 14, Ui.Forest, true),
                Ui.Text(program.Name, 21, Ui.Ink, true),
                Ui.Field("Заезд", departure.Dates), Ui.Field("Получатель", program.Participant),
                Ui.Field("Доплата участника", BenefitsState.Money(program.Fee)))),
            Ui.Text("После подтверждения место будет зарезервировано. Путёвку выдаёт предприятие отдельно.", 15, Ui.Muted));
        var reserve = Ui.Action("Подтвердить бронь", "confirm-booking", async () =>
        {
            try { state.Reserve(program, departure); }
            catch (InvalidOperationException ex)
            {
                await DisplayAlertAsync("Не удалось забронировать", ex.Message, "К заездам");
                await Navigation.PopAsync();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                await DisplayAlertAsync("Не удалось сохранить", ex.Message, "Закрыть");
                return;
            }
            await home.ShowBookingsAsync();
        });
        Content = Ui.WithFooter(Ui.Scroll(body), Ui.Footer(reserve));
    }
}
