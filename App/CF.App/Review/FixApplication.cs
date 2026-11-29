using CF.Core.Fixes;
using CF.Core.Services;

namespace CF.App.Review;

/// <summary>The work of applying a prepared fix off the window's thread.</summary>
internal sealed class FixApplication
{
    private readonly IFixService _service;
    private readonly Fix _fix;

    public FixApplication(IFixService service, Fix fix)
    {
        _service = service;
        _fix = fix;
    }

    public FixApplied Apply()
    {
        return _service.ApplyFix(_fix);
    }
}