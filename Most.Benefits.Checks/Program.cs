using Most.Benefits.Core;
using System.Text.Json;

var scenarios = new (string Name, Action<string> Run)[]
{
    ("Учебный каталог: лыжный выезд, полный санаторий и детский лагерь", path =>
    {
        var catalogFile = Path.Combine(AppContext.BaseDirectory, "programs.json");
        using var stream = File.OpenRead(catalogFile);
        var programs = JsonSerializer.Deserialize<List<BenefitProgram>>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Учебный каталог пуст.");
        var store = new BookingStore(programs, path);

        Equal(1, store.Remaining("ski", "ski-a"));
        var ski = store.Reserve("ski", "ski-a");
        Equal(0, store.Remaining("ski", "ski-a"));
        Throws<InvalidOperationException>(() => store.Reserve("ski", "ski-a"));
        Equal(12, store.Remaining("ski", "ski-b"));

        Equal(0, store.Remaining("sanatorium", "san-a"));
        Throws<InvalidOperationException>(() => store.Reserve("sanatorium", "san-a"));
        Equal(4, store.Remaining("sanatorium", "san-b"));
        var camp = store.Reserve("camp", "camp-a");
        Equal(2, store.Remaining("camp", "camp-a"));
        Equal("Алексей Соколов, сотрудник", programs.Single(p => p.Id == ski.ProgramId).Participant);
        Equal("Дарья Соколова, 11 лет", programs.Single(p => p.Id == camp.ProgramId).Participant);

        var reopened = new BookingStore(programs, path);
        Equal(2, reopened.Bookings.Count);
        Equal(ski, reopened.Bookings.Single(b => b.Id == ski.Id));
        Equal(camp, reopened.Bookings.Single(b => b.Id == camp.Id));
        reopened.Cancel(ski.Id);

        var afterCancellation = new BookingStore(programs, path);
        Equal(ski with { Cancelled = true }, afterCancellation.Bookings.Single(b => b.Id == ski.Id));
        Equal(camp, afterCancellation.Bookings.Single(b => !b.Cancelled));
        Equal(1, afterCancellation.Remaining("ski", "ski-a"));
        Equal(2, afterCancellation.Remaining("camp", "camp-a"));
    }),
    ("Последнее место и перезапуск", path =>
    {
        var store = Open(path);
        Equal(1, store.Remaining("spring", "first"));
        var booking = store.Reserve("spring", "first");
        Equal(new Booking(booking.Id, "spring", "first", false), booking);
        Equal(0, store.Remaining("spring", "first"));
        var reopened = Open(path);
        Equal(booking, reopened.Bookings.Single());
        Equal(0, reopened.Remaining("spring", "first"));
    }),
    ("Повтор при свободных местах", path =>
    {
        var store = Open(path);
        var booking = store.Reserve("spring", "second");
        Throws<InvalidOperationException>(() => store.Reserve("spring", "second"));
        Equal(booking, Open(path).Bookings.Single());
        Equal(1, store.Remaining("spring", "second"));
    }),
    ("Пустая квота", path =>
    {
        var store = Open(path);
        Throws<InvalidOperationException>(() => store.Reserve("spring", "full"));
        Equal(0, store.Remaining("spring", "full"));
        Equal(0, store.Bookings.Count);
    }),
    ("Другая дата тоже занимает лимит для себя", path =>
    {
        var store = Open(path);
        store.Reserve("spring", "first");
        Throws<InvalidOperationException>(() => store.Reserve("spring", "second"));
        Throws<InvalidOperationException>(() => store.Reserve("autumn", "first"));
        Equal(0, store.Remaining("spring", "first"));
        Equal(2, store.Remaining("spring", "second"));
        Equal(3, store.Remaining("autumn", "first"));
        Equal(1, Open(path).Bookings.Count);
    }),
    ("Для себя и для ребенка в обоих порядках, с перезапуском", path =>
    {
        foreach (bool childFirst in new[] { false, true })
        {
            string file = path + (childFirst ? ".child" : ".adult");
            var store = RealCatalog(file);
            if (childFirst) store.Reserve("camp", "camp-a");
            store.Reserve("ski", "ski-b");
            if (!childFirst) store.Reserve("camp", "camp-a");
            var again = RealCatalog(file);
            Equal(2, again.Bookings.Count);
            Throws<InvalidOperationException>(() => again.Reserve("ski", "ski-a"));
            Throws<InvalidOperationException>(() => again.Reserve("sanatorium", "san-b"));
            Throws<InvalidOperationException>(() => again.Reserve("camp", "camp-b"));
            Throws<InvalidOperationException>(() => again.Reserve("sport", "sport-a"));
            Equal(11, again.Remaining("ski", "ski-b"));
            Equal(2, again.Remaining("camp", "camp-a"));
            Equal(4, again.Remaining("sanatorium", "san-b"));
            Equal(6, again.Remaining("sport", "sport-a"));
            Equal(2, RealCatalog(file).Bookings.Count);
        }
    }),
    ("Отмена освобождает только один лимит, можно поменять обе программы", path =>
    {
        var s = RealCatalog(path);
        var kid = s.Reserve("camp", "camp-b");
        var adult = s.Reserve("ski", "ski-a");
        s.Cancel(adult.Id);
        s = RealCatalog(path);
        Equal(1, s.Remaining("ski", "ski-a"));
        Equal(7, s.Remaining("camp", "camp-b"));
        Throws<InvalidOperationException>(() => s.Reserve("sport", "sport-a"));
        var newAdult = s.Reserve("sanatorium", "san-b");
        s.Cancel(kid.Id);
        s = RealCatalog(path);
        Equal(8, s.Remaining("camp", "camp-b"));
        Equal(3, s.Remaining("sanatorium", "san-b"));
        Throws<InvalidOperationException>(() => s.Reserve("ski", "ski-b"));
        var newKid = s.Reserve("sport", "sport-a");
        var final = RealCatalog(path);
        Equal(4, final.Bookings.Count);
        Equal(2, final.Bookings.Count(b => b.Cancelled));
        Equal(true, final.Bookings.Contains(newAdult) && final.Bookings.Contains(newKid));
        Equal(5, final.Remaining("sport", "sport-a"));
    }),
    ("Одновременно пробуют занять две разные поездки для одного получателя", path =>
    {
        var first = RealCatalog(path);
        var second = RealCatalog(path);
        var successes = 0;
        void TryBook(BookingStore s, string id, string date)
        {
            try { s.Reserve(id, date); Interlocked.Increment(ref successes); }
            catch (InvalidOperationException) { }
        }
        Parallel.Invoke(() => TryBook(first, "ski", "ski-a"), () => TryBook(second, "sanatorium", "san-b"));
        Equal(1, successes);
        Equal(1, RealCatalog(path).Bookings.Count);
    }),
    ("Отмена, история и повторная запись", path =>
    {
        var store = Open(path);
        var first = store.Reserve("spring", "first");
        store.Cancel(first.Id);
        var reopened = Open(path);
        Equal(first with { Cancelled = true }, reopened.Bookings.Single());
        Equal(1, reopened.Remaining("spring", "first"));
        Throws<InvalidOperationException>(() => reopened.Cancel(first.Id));
        Equal(1, reopened.Remaining("spring", "first"));
        var replacement = reopened.Reserve("spring", "first");
        var final = Open(path);
        Equal(2, final.Bookings.Count);
        Equal(first with { Cancelled = true }, final.Bookings.Single(b => b.Id == first.Id));
        Equal(replacement, final.Bookings.Single(b => !b.Cancelled));
        Equal(0, final.Remaining("spring", "first"));
    }),
    ("Неизвестная программа, заезд или запись", path =>
    {
        var store = Open(path);
        Throws<InvalidOperationException>(() => store.Reserve("stale", "first"));
        Throws<InvalidOperationException>(() => store.Remaining("spring", "missing"));
        Throws<InvalidOperationException>(() => store.Reserve("spring", "missing"));
        Throws<InvalidOperationException>(() => store.Cancel("missing"));
        Equal(0, store.Bookings.Count);
    }),
    ("Ошибка первого сохранения и повтор операции", path =>
    {
        var store = Open(Path.Combine(path, "records.json"));
        File.WriteAllText(path, "занято");
        Throws<IOException>(() => store.Reserve("spring", "first"));
        Equal(0, store.Bookings.Count);
        Equal(1, store.Remaining("spring", "first"));
        Equal("занято", File.ReadAllText(path));
        File.Delete(path);
        var added = store.Reserve("spring", "first");
        Equal(added, Open(Path.Combine(path, "records.json")).Bookings.Single());
    }),
    ("Недоступное хранилище и повтор операции", path =>
    {
        var store = Open(path);
        Directory.CreateDirectory(path);
        Throws<IOException>(() => store.Reserve("spring", "first"));
        Equal(0, store.Bookings.Count);
        Equal(1, store.Remaining("spring", "first"));
        Directory.Delete(path);
        var booking = store.Reserve("spring", "first");
        var backup = path + ".saved";
        File.Move(path, backup);
        Directory.CreateDirectory(path);
        Throws<IOException>(() => store.Cancel(booking.Id));
        Equal(booking, store.Bookings.Single());
        Equal(0, store.Remaining("spring", "first"));
        Directory.Delete(path);
        File.Move(backup, path);
        Equal(booking, Open(path).Bookings.Single());
        store.Cancel(booking.Id);
        Equal(true, Open(path).Bookings.Single().Cancelled);
    }),
    ("Повреждённый файл сохраняется", path =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{");
        Throws<IOException>(() => Open(path));
        Equal("{", File.ReadAllText(path));
    }),
    ("Два одновременных запроса на последнее место", path =>
    {
        var stores = new[] { Open(path), Open(path) };
        var successes = 0;
        var refusals = 0;
        Parallel.ForEach(stores, store =>
        {
            try
            {
                store.Reserve("spring", "first");
                Interlocked.Increment(ref successes);
            }
            catch (InvalidOperationException)
            {
                Interlocked.Increment(ref refusals);
            }
        });
        Equal(1, successes);
        Equal(1, refusals);
        Equal(1, Open(path).Bookings.Count);
    })
};

if (OperatingSystem.IsWindows())
{
    // Windows allows a reader to prevent atomic replacement while still allowing other readers.
    scenarios = [.. scenarios, ("Блокировка файла при сохранении отмены", path =>
    {
        var store = Open(path);
        var added = store.Reserve("spring", "first");
        var original = File.ReadAllText(path);
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Throws<IOException>(() => store.Cancel(added.Id));
            Equal(original, File.ReadAllText(path));
            Equal(added, store.Bookings.Single());
            Equal(0, store.Remaining("spring", "first"));
            Equal(0, Directory.GetFiles(Path.GetDirectoryName(path)!, "*.tmp").Length);
        }
        store.Cancel(added.Id);
        Equal(true, Open(path).Bookings.Single().Cancelled);
    })];
}

var failures = 0;
var directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, $"checks-{Guid.NewGuid():N}"));
try
{
    foreach (var (name, run) in scenarios)
    {
        var scenarioDirectory = Directory.CreateDirectory(Path.Combine(directory.FullName, Guid.NewGuid().ToString("N")));
        try
        {
            run(Path.Combine(scenarioDirectory.FullName, "bookings.json"));
            Console.WriteLine($"OK  {name}");
        }
        catch (Exception e)
        {
            failures++;
            Console.Error.WriteLine($"ОШИБКА  {name}\n{e}");
        }
    }
}
finally
{
    directory.Delete(recursive: true);
}
return failures == 0 ? 0 : 1;

static BookingStore RealCatalog(string path)
{
    using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "programs.json"));
    var programs = JsonSerializer.Deserialize<List<BenefitProgram>>(stream, JsonSerializerOptions.Web)!;
    return new BookingStore(programs, path);
}

static BookingStore Open(string path)
{
    BenefitProgram[] catalog =
    [
        new("spring", "Весна", "", "", "", "", "", Recipient.Employee, "", 0,
            [new("first", "", 8, 1), new("second", "", 4, 2), new("full", "", 12, 0)]),
        new("autumn", "Осень", "", "", "", "", "", Recipient.Employee, "", 0,
            [new("first", "", 4, 3)])
    ];
    return new BookingStore(catalog, path);
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"Ожидалось «{expected}», получено «{actual}».");
}

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"Ожидалось исключение {typeof(T).Name}.");
}
