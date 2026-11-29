using System;
using CF.Core.Changes;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>The inputs and start time of one locked repository review.</summary>
internal sealed class TreeReviewRequest
{
    public TreeReviewRequest(RepositoryLocation repository, ReviewScope scope, string settingsPath, DateTimeOffset started)
    {
        Repository = repository;
        Scope = scope;
        SettingsPath = settingsPath;
        Started = started;
    }

    public RepositoryLocation Repository { get; }

    public ReviewScope Scope { get; }

    public string SettingsPath { get; }

    public DateTimeOffset Started { get; }
}