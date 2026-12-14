using System.Text.Json;
using System.Text.Json.Serialization;

namespace Most.Benefits.Core;

public sealed class BookingStore
{
    // Each update reads the last committed file while holding this process-wide lock.
    private static readonly object Gate = new();
    private readonly Dictionary<(string ProgramId, string DepartureId), int> initialPlaces;
    private readonly Dictionary<string, Recipient> recipients;
    private readonly string filePath;
    private IReadOnlyList<Booking> bookings;

    public BookingStore(IReadOnlyList<BenefitProgram> programs, string filePath)
    {
        this.filePath = Path.GetFullPath(filePath);
        recipients = programs.ToDictionary(p => p.Id, p => p.Recipient);
        initialPlaces = new();
        foreach (var program in programs)
            foreach (var departure in program.Departures)
                initialPlaces.Add((program.Id, departure.Id), departure.Available);

        lock (Gate)
            bookings = ReadBookings().AsReadOnly();
    }

    public IReadOnlyList<Booking> Bookings
    {
        get { lock (Gate) return bookings; }
    }

    public int Remaining(string programId, string departureId)
    {
        lock (Gate)
        {
            var available = InitialPlaces(programId, departureId);
            return Math.Max(0, available - bookings.Count(b => IsActiveFor(b, programId, departureId)));
        }
    }

    // Older files only contain the program and departure IDs. The catalog
    // supplies the recipient for existing bookings as well as new ones.
    private bool IsActiveFor(Booking booking, Recipient recipient) =>
        !booking.Cancelled && recipients.TryGetValue(booking.ProgramId, out var owner) && owner == recipient;

    public bool HasActiveBooking(Recipient recipient)
    {
        lock (Gate) return bookings.Any(b => IsActiveFor(b, recipient));
    }

    public Booking Reserve(string programId, string departureId)
    {
        lock (Gate)
        {
            var available = InitialPlaces(programId, departureId);
            var current = ReadBookings();
            bookings = current.AsReadOnly();
            if (current.Any(b => IsActiveFor(b, programId, departureId)))
                throw new InvalidOperationException("Вы уже записаны на этот заезд.");
            var recipient = recipients[programId];
            if (current.Any(b => IsActiveFor(b, recipient)))
                throw new InvalidOperationException(recipient == Recipient.Child
                    ? "У ребенка уже есть бронь. Отмените ее в разделе «Мои заявки», чтобы выбрать другую поездку."
                    : "У вас уже есть бронь для себя. Отмените ее в разделе «Мои заявки», чтобы выбрать другую поездку.");
            if (available <= 0)
                throw new InvalidOperationException("На этот заезд больше нет свободных мест.");

            var added = new Booking(Guid.NewGuid().ToString("N"), programId, departureId, false);
            Save([.. current, added]);
            return added;
        }
    }

    public void Cancel(string bookingId)
    {
        lock (Gate)
        {
            var current = ReadBookings();
            bookings = current.AsReadOnly();
            var index = current.FindIndex(b => b.Id == bookingId);
            if (index < 0)
                throw new InvalidOperationException("Запись не найдена.");
            if (current[index].Cancelled)
                throw new InvalidOperationException("Эта запись уже отменена.");

            var updated = new List<Booking>(current);
            updated[index] = current[index] with { Cancelled = true };
            Save(updated);
        }
    }

    private int InitialPlaces(string programId, string departureId) =>
        initialPlaces.TryGetValue((programId, departureId), out var places)
            ? places
            : throw new InvalidOperationException("Этот заезд отсутствует в каталоге.");

    private static bool IsActiveFor(Booking booking, string programId, string departureId) =>
        !booking.Cancelled && booking.ProgramId == programId && booking.DepartureId == departureId;

    private List<Booking> ReadBookings()
    {
        try
        {
            using var file = File.OpenRead(filePath);
            var records = JsonSerializer.Deserialize(file, BookingsJson.Default.ListBooking);
            if (records is null || records.Any(b => b is null || string.IsNullOrWhiteSpace(b.Id) ||
                    string.IsNullOrWhiteSpace(b.ProgramId) || string.IsNullOrWhiteSpace(b.DepartureId)) ||
                records.DistinctBy(b => b.Id).Count() != records.Count)
                throw new JsonException();
            return records;
        }
        catch (FileNotFoundException) { return []; }
        catch (DirectoryNotFoundException) { return []; }
        catch (JsonException e)
        {
            throw new IOException("Файл записей повреждён. Не удалось прочитать историю.", e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException("Не удалось открыть файл записей. Попробуйте ещё раз.", e);
        }
    }

    private void Save(List<Booking> updated)
    {
        var folder = Path.GetDirectoryName(filePath)!;
        var temporary = Path.Combine(folder, $".{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(folder);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, updated, BookingsJson.Default.ListBooking);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, filePath, overwrite: true);
            bookings = updated.AsReadOnly();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new IOException("Не удалось сохранить запись. Проверьте свободное место и попробуйте ещё раз.", e);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(List<Booking>))]
internal partial class BookingsJson : JsonSerializerContext;
