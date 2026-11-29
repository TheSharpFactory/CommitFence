using CF.Core.Fixes;
using CF.Core.Services;

namespace CF.App.Review;

/// <summary>The work of preparing a fix preview off the window's thread.</summary>
internal sealed class FixSuggestion
{
    private readonly IFixService _service;
    private readonly FixRequest _request;

    public FixSuggestion(IFixService service, FixRequest request)
    {
        _service = service;
        _request = request;
    }

    public FixAnswer Suggest()
    {
        return _service.SuggestFix(_request);
    }
}