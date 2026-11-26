using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules.Page;

/// <summary>
/// The add button that ends the require clause. It is one more piece of the clause's flow, so it wraps with the requirements.
/// </summary>
internal sealed partial class AddRequirementItem : IFlowTail
{
    private readonly RulePageViewModel _page;

    public AddRequirementItem(RulePageViewModel page)
    {
        _page = page;
    }

    [RelayCommand]
    private void Add()
    {
        _page.AddRequirement();
    }
}
