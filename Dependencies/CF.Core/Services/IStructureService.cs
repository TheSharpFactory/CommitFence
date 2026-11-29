namespace CF.Core.Services;

/// <summary>Reads and edits the structure rules of a settings file.</summary>
public interface IStructureService
{
    /// <summary>Reads the modules, their directions and the last review that judged them.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <returns>The current modules, directions and last completed judgment.</returns>
    StructureReport Show(string folder);

    /// <summary>Adds a module with no parts.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="name">The name of the new module.</param>
    /// <returns>The saved structure change.</returns>
    StructureChange AddModule(string folder, string name);

    /// <summary>Renames a module and updates its directions.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="name">The current name of the module.</param>
    /// <param name="newName">The new name of the module.</param>
    /// <returns>The saved structure change.</returns>
    StructureChange RenameModule(string folder, string name, string newName);

    /// <summary>Removes a module and all its directions.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="name">The name of the module to remove.</param>
    /// <returns>The saved structure change.</returns>
    StructureChange RemoveModule(string folder, string name);

    /// <summary>Adds a part, written as kind:pattern.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="name">The name of the module to edit.</param>
    /// <param name="part">The selector to add, as kind:pattern.</param>
    /// <returns>The saved structure change.</returns>
    StructureChange AddPart(string folder, string name, string part);

    /// <summary>Removes a part, written as kind:pattern.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="name">The name of the module to edit.</param>
    /// <param name="part">The selector to remove, as kind:pattern.</param>
    /// <returns>The saved structure change.</returns>
    StructureChange RemovePart(string folder, string name, string part);

    /// <summary>Changes whether the first module may use the second.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="from">The module that uses the other module.</param>
    /// <param name="to">The module being used.</param>
    /// <param name="allowed">Whether the use should be allowed.</param>
    /// <returns>The saved structure change.</returns>
    StructureChange SetDirection(string folder, string from, string to, bool allowed);

    /// <summary>Restores the settings from before a change if the file still contains that change.</summary>
    /// <param name="folder">The folder containing the settings.</param>
    /// <param name="change">The change whose prior settings should be restored.</param>
    void Undo(string folder, StructureChange change);
}