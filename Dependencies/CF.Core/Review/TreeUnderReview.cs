using System;
using System.IO;
using CF.Core.Changes;
using CF.Core.Ports;

namespace CF.Core.Review;

/// <summary>
/// What the stages of a change set's review share: the repository, the change set, the folder that holds the private
/// copy of its tree, and the settings file the review was asked to use.
/// </summary>
internal sealed class TreeUnderReview
{
    /// <summary>
    /// The name of the settings file at the root of a tree.
    /// </summary>
    public static string DefaultSettingsFile { get; } = "commitfence.json";

    public TreeUnderReview(RepositoryLocation repository, ChangeSet changeSet, string folder, string givenSettingsPath)
    {
        Repository = repository;
        ChangeSet = changeSet;
        Folder = folder;
        GivenSettingsPath = givenSettingsPath;
    }

    public RepositoryLocation Repository { get; }

    public ChangeSet ChangeSet { get; }

    /// <summary>
    /// The folder that holds the tree under review: the private copy, or the working folder for a review without a build.
    /// </summary>
    public string Folder { get; }

    /// <summary>
    /// The settings file the review was told to use, or nothing when the tree's own is used.
    /// </summary>
    public string GivenSettingsPath { get; }

    /// <summary>
    /// The settings file of this review: the one given, or the file of the default name in the private copy,
    /// or in the working folder for a review without a build.
    /// </summary>
    public string SettingsPath()
    {
        return GivenSettingsPath == null ? Path.Combine(Folder, DefaultSettingsFile) : GivenSettingsPath;
    }

    /// <summary>
    /// Whether the change set adds or changes the settings file this review reads from the tree: then that file must be
    /// read strictly even when nothing else is to review, because a broken file would refuse every later review.
    /// </summary>
    public bool ChangesTheSettingsOfTheTree()
    {
        if(GivenSettingsPath != null)
            return false;

        foreach(var file in ChangeSet.Files)
        {
            // The settings file may be opened through a case-insensitive file system.
            if(file.Status != ChangeStatus.Deleted && string.Equals(file.Path, DefaultSettingsFile, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}