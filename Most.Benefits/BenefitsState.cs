using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Most.Benefits.Core;

namespace Most.Benefits;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<BenefitProgram>))]
internal partial class CatalogJson : JsonSerializerContext { }

internal sealed class BenefitsState(IReadOnlyList<BenefitProgram> programs, BookingStore store)
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    public IReadOnlyList<BenefitProgram> Programs { get; } = programs;

    public static async Task<BenefitsState> LoadAsync()
    {
        using var stream = await FileSystem.OpenAppPackageFileAsync("programs.json");
        var programs = await JsonSerializer.DeserializeAsync(stream, CatalogJson.Default.ListBenefitProgram)
            ?? throw new InvalidDataException("Каталог программ пуст.");
        var path = Path.Combine(FileSystem.AppDataDirectory, "bookings.json");
        return new BenefitsState(programs, new BookingStore(programs, path));
    }

    public static string Money(int rubles) => $"{rubles.ToString("N0", Russian)} ₽";

    public bool HasBooking(Recipient recipient) => store.HasActiveBooking(recipient);

    public DepartureOption Describe(BenefitProgram program, Departure departure)
    {
        var booked = store.Bookings.Any(b => !b.Cancelled && b.ProgramId == program.Id && b.DepartureId == departure.Id);
        return new DepartureOption(departure, store.Remaining(program.Id, departure.Id), booked,
            HasBooking(program.Recipient));
    }

    public IEnumerable<BookingItem> Reservations()
    {
        foreach (var booking in store.Bookings.Reverse())
        {
            var program = Programs.FirstOrDefault(p => p.Id == booking.ProgramId);
            var departure = program?.Departures.FirstOrDefault(d => d.Id == booking.DepartureId);
            yield return new BookingItem(booking, program, departure);
        }
    }

    public void Reserve(BenefitProgram program, Departure departure) => store.Reserve(program.Id, departure.Id);
    public void Cancel(Booking booking) => store.Cancel(booking.Id);
}

internal sealed record BookingItem(Booking Booking, BenefitProgram? Program, Departure? Departure)
{
    public string ProgramName => Program?.Name ?? "Архивная программа";
    public string Dates => Departure?.Dates ?? "Заезд снят с публикации";
}

internal sealed record DepartureOption(Departure Departure, int Remaining, bool Booked, bool LimitReached)
{
    public bool CanReserve => Remaining > 0 && !Booked && !LimitReached;
    public string Availability => Remaining switch
    {
        0 => "Мест нет",
        1 => "Последнее место",
        _ => $"Свободных мест: {Remaining}"
    };
}
