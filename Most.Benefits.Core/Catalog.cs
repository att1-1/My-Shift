namespace Most.Benefits.Core;

public sealed record BenefitProgram(
    string Id,
    string Name,
    string Category,
    string Location,
    string Audience,
    string Description,
    string Included,
    string Participant,
    int Fee,
    List<Departure> Departures);

public sealed record Departure(string Id, string Dates, int Capacity, int Available);

public sealed record Booking(string Id, string ProgramId, string DepartureId, bool Cancelled);
