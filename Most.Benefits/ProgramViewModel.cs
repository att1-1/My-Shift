using System.ComponentModel;
using Most.Benefits.Core;

namespace Most.Benefits;

internal sealed class ProgramViewModel(BenefitsState state, BenefitProgram program) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public BenefitProgram Program { get; } = program;
    public List<DepartureOption> Options { get; private set; } = [];
    public Departure? Selection { get; private set; }
    public bool CanContinue => Selection is not null;

    public void Refresh()
    {
        Options = Program.Departures.Select(d => state.Describe(Program, d)).ToList();
        Select(Selection);
    }

    public void Select(Departure? departure)
    {
        Selection = Options.Find(d => d.Departure == departure && d.CanReserve)?.Departure;
        PropertyChanged?.Invoke(this, new(nameof(CanContinue)));
    }
}
