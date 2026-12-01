using System;
using System.Threading;
using System.Threading.Tasks;
using CF.Core.Fixes;
using CF.Core.Rules;
using CF.Core.Services;

namespace CF.App.Review;

/// <summary>Prepares one file-wide fix at a time, reusing the answer for findings with the same inputs.</summary>
internal sealed class ReviewFixQueue
{
    private readonly IFixService _service;
    private readonly SemaphoreSlim _oneAtATime = new SemaphoreSlim(1);

    public ReviewFixQueue(IFixService service)
    {
        _service = service;
    }

    public bool CanFix(RuleDefinition rule)
    {
        return _service.CanFix(rule);
    }

    public async Task<FixAnswer> PrepareAsync(FixRequest request, Func<bool> fileChanged)
    {
        await _oneAtATime.WaitAsync();
        try
        {
            if(fileChanged())
                return new FixAnswer();

            var suggestion = new FixSuggestion(_service, request);

            return await Task.Run(suggestion.Suggest);
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    public Task<FixApplied> ApplyAsync(Fix fix)
    {
        var application = new FixApplication(_service, fix);

        return Task.Run(application.Apply);
    }
}